using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Audio;
using Otaku_Millionaire_Hot_Seat.Game;
using Otaku_Millionaire_Hot_Seat.Show;
using Otaku_Millionaire_Hot_Seat.UI;

namespace Otaku_Millionaire_Hot_Seat
{
    internal static class Program
    {
        private const string ProductName = "Otaku Millionaire Hot Seat";
        private const string SingleInstanceName = "Local\\GoldenBeltOtaku.OtakuMillionaireHotSeat.Running";
        private const long LargestLogFile = 512 * 1024;
        private const string LogName = "Problems.log";
        private const string OldLogName = "Problems.old.log";

        /// <summary>No more kinds of problem than this are remembered as written to the log.</summary>
        private const int MostLoggedProblems = 1000;

        private static readonly HashSet<string> ReportedProblems = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> LoggedProblems = new HashSet<string>(StringComparer.Ordinal);
        private static bool _showingProblem;

        /// <summary>
        /// The main entry point for the application.
        /// <para>Question files (or a folder that holds them) given on the command line are put on the import
        /// page, so the fifteen files can be dropped onto the program's icon.</para>
        /// <para>Starting the program with "--soundcheck &lt;report file&gt;" (or "/soundcheck") writes a report
        /// on the built-in sounds instead of opening the game. The exit code is 0 when every sound is there,
        /// 1 when sounds are missing or a file in the Sounds folder cannot be used, and 2 when no report
        /// could be written.</para>
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            // Nothing can be put next to a copy that was installed as an MSIX package: its
            // replacement sounds are looked for among the program's own files instead.
            if (AppPackage.IsInstalledAsPackage)
            {
                SoundBank.InstalledAsPackage = true;
                SoundBank.PackageDataFolder = DataFolder;
            }

            if (args.Length >= 1 && IsSwitch(args[0], "soundcheck"))
            {
                return args.Length >= 2 ? SoundCheck.Run(args[1]) : SoundCheck.NoReportWritten;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Two copies running at once would play two sets of music over each other in front of an
            // audience, so a second start only brings the running copy to the front. The running copy is
            // the one that HOLDS the lock: that the lock's name exists proves nothing, because a second
            // copy that is still showing its "already running" message keeps the name alive after the
            // first copy has been closed.
            Mutex running;
            bool locked = true;
            try
            {
                running = new Mutex(false, SingleInstanceName);
            }
            catch (UnauthorizedAccessException)
            {
                // The lock exists and may not be opened: a copy is running with other rights.
                running = null;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // Something else on this computer goes by the lock's name. The program runs without it.
                running = null;
                locked = false;
            }

            using (running)
            {
                bool first;
                try
                {
                    first = running != null ? running.WaitOne(0, false) : !locked;
                }
                catch (AbandonedMutexException)
                {
                    // The copy that held the lock ended without giving it back: it is ours now.
                    first = true;
                }

                if (!first)
                {
                    // Question files that were dropped on the program's icon go to the copy that is running.
                    string[] handed = QuestionFilesFrom(args);
                    int delivered;
                    IntPtr window = HandToRunningCopy(handed, out delivered);
                    string about = handed.Length == 0
                        ? string.Empty
                        : delivered == HostForm.FilesTaken
                            ? "\r\n\r\nThe question files were handed to it."
                            : delivered == HostForm.FilesRefusedDuringAShow
                                ? "\r\n\r\nA show is in progress there, so the question files were not imported."
                                : delivered == HostForm.FilesRefusedAfterAShow
                                    ? "\r\n\r\nThe result of the last show is still on screen there, so the question files"
                                      + " were not imported. Choose File > New Game... there first."
                                    : "\r\n\r\nThe question files were not imported. Drag them onto its window instead.";

                    // Files that were not imported although no show is running there: the host is told
                    // why, before the window of the running copy comes to the front and covers the
                    // message. During a show nothing is said as long as that window can be brought to
                    // the front: the host sees the show, and a message would only disturb it.
                    bool said = false;
                    if (window != IntPtr.Zero && handed.Length > 0
                        && delivered != HostForm.FilesTaken && delivered != HostForm.FilesRefusedDuringAShow)
                    {
                        MessageBox.Show(
                            ProductName + " is already running." + about,
                            ProductName,
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                        said = true;
                    }

                    if (!BringToFront(window) && !said)
                    {
                        MessageBox.Show(
                            ProductName + " is already running. Look for its window on the taskbar." + about,
                            ProductName,
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }

                    return 0;
                }

                // A show in front of an audience must not end because one screen update failed: note the
                // problem, tell the host once, and keep the program running.
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += OnThreadException;
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                // A fault in measuring or drawing a text does not stop the text: it goes to the log only.
                GlyphRuns.ProblemFound = WriteToLog;

                // Nor does a sound that is missing or cannot be played, or a show that cannot be written
                // down, stop the show: these go to the log as well.
                AudioPlayer.ProblemFound = WriteToLog;
                ShowStore.ProblemFound = WriteToLog;

                var audio = new AudioPlayer();
                try
                {
                    var host = new HostForm(audio);
                    host.KeepShowsIn(DataFolder);
                    string[] files = QuestionFilesFrom(args);
                    if (files.Length > 0)
                    {
                        host.ImportAtStart(files);
                    }

                    // A show that was cut short by a crash or a power cut can be carried on. It is
                    // offered as well when question files were handed over: a host who always starts
                    // the program that way must not lose the show without having been asked.
                    host.OfferInterruptedShowAtStart();

                    Application.Run(host);
                }
                finally
                {
                    audio.Stop();
                    if (running != null)
                    {
                        running.ReleaseMutex();
                    }
                }
            }

            return 0;
        }

        private static bool IsSwitch(string argument, string name)
        {
            return string.Equals(argument, "--" + name, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(argument, "/" + name, StringComparison.OrdinalIgnoreCase)
                   || string.Equals(argument, "-" + name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The files and folders named on the command line, as full paths. A folder stands for the text
        /// files directly inside it; the import page lists them, the same way as for a folder that is
        /// dragged onto it. Anything that does not exist is ignored.
        /// </summary>
        private static string[] QuestionFilesFrom(string[] args)
        {
            var files = new List<string>();
            foreach (string argument in args)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(argument))
                    {
                        continue;
                    }

                    // Asked the way the import page asks, so that a path of 260 characters and more is
                    // found on a computer where Windows has long paths switched off (the usual setting).
                    string full = Path.GetFullPath(argument);
                    string access = QuestionFile.ForFileAccess(full);
                    if (Directory.Exists(access) || File.Exists(access))
                    {
                        files.Add(full);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                           || ex is ArgumentException || ex is NotSupportedException)
                {
                    // An unusable argument is simply not a question file.
                }
            }

            return files.ToArray();
        }

        /// <summary>
        /// Finds the host's window of the copy that is running and hands it the question files this copy
        /// was started with. The window is the one that answers the program's own greeting: the first
        /// window of the other process may just as well be the Player Screen. Returns the window, or
        /// zero when it was not found.
        /// </summary>
        private static IntPtr HandToRunningCopy(string[] files, out int delivered)
        {
            delivered = 0;
            try
            {
                uint hello = RegisterWindowMessage(HostForm.HelloMessageName);
                var others = new HashSet<uint>();
                using (Process me = Process.GetCurrentProcess())
                {
                    foreach (Process other in Process.GetProcessesByName(me.ProcessName))
                    {
                        using (other)
                        {
                            if (other.Id != me.Id)
                            {
                                others.Add((uint)other.Id);
                            }
                        }
                    }
                }

                if (hello == 0 || others.Count == 0)
                {
                    return IntPtr.Zero;
                }

                // The other copy may still be opening its window: look for it for a few seconds.
                IntPtr window = IntPtr.Zero;
                for (int attempt = 0; attempt < 15 && window == IntPtr.Zero; attempt++)
                {
                    if (attempt > 0)
                    {
                        Thread.Sleep(200);
                    }

                    window = FindHostWindow(others, hello);
                }

                if (window == IntPtr.Zero)
                {
                    return IntPtr.Zero;
                }

                uint owner;
                GetWindowThreadProcessId(window, out owner);
                AllowSetForegroundWindow(owner);
                if (files != null && files.Length > 0)
                {
                    delivered = SendFiles(window, files);
                }

                return window;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception
                                       || ex is NotSupportedException)
            {
                // Fall through: the caller tells the host in words instead.
            }

            return IntPtr.Zero;
        }

        /// <summary>
        /// Brings the host's window of the running copy to the front (restoring it when it is
        /// minimised). When the vote entry, a question or a message waits in front of that window,
        /// the one that waits is made the active window: the host's window takes no keys then, and
        /// the host would type into nothing. Returns false when it could not be brought to the front.
        /// </summary>
        private static bool BringToFront(IntPtr window)
        {
            if (window == IntPtr.Zero)
            {
                return false;
            }

            if (IsIconic(window))
            {
                ShowWindow(window, ShowRestore);
            }

            IntPtr front = window;
            if (!IsWindowEnabled(window))
            {
                IntPtr waiting = GetWindow(window, EnabledPopup);
                if (waiting != IntPtr.Zero && waiting != window && IsWindowVisible(waiting) && IsWindowEnabled(waiting))
                {
                    front = waiting;
                }
            }

            return SetForegroundWindow(front);
        }

        private static IntPtr FindHostWindow(HashSet<uint> processes, uint hello)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindowsCallback look = (window, unused) =>
            {
                uint owner;
                GetWindowThreadProcessId(window, out owner);
                if (!processes.Contains(owner))
                {
                    return true;
                }

                IntPtr answer;
                if (SendMessageTimeout(window, hello, IntPtr.Zero, IntPtr.Zero, AbortIfHung, 500, out answer) != IntPtr.Zero
                    && answer == HostForm.HelloAnswer)
                {
                    found = window;
                    return false;
                }

                return true;
            };
            EnumWindows(look, IntPtr.Zero);
            GC.KeepAlive(look);
            return found;
        }

        /// <summary>
        /// Sends the paths, one to a line, to the host's window of the running copy. Returns its answer
        /// (<see cref="HostForm.FilesTaken"/> or <see cref="HostForm.FilesRefusedDuringAShow"/>), or 0
        /// when it did not answer.
        /// </summary>
        private static int SendFiles(IntPtr window, string[] files)
        {
            string text = string.Join("\n", files);
            IntPtr characters = Marshal.StringToHGlobalUni(text);
            IntPtr block = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(HostForm.CopyDataBlock)));
            try
            {
                var data = new HostForm.CopyDataBlock
                {
                    Mark = HostForm.HelloAnswer,
                    Size = (text.Length + 1) * 2,
                    Data = characters
                };
                Marshal.StructureToPtr(data, block, false);
                IntPtr answer;
                return SendMessageTimeout(window, CopyData, IntPtr.Zero, block, AbortIfHung, 5000, out answer) != IntPtr.Zero
                    ? answer.ToInt32()
                    : 0;
            }
            finally
            {
                Marshal.FreeHGlobal(block);
                Marshal.FreeHGlobal(characters);
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Report(e.Exception);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            WriteToLog(e.ExceptionObject as Exception);
        }

        /// <summary>
        /// Writes the problem to the log and tells the host about it once. The same problem can come back
        /// thirty times a second (every screen update), so it is written to the log only the first time
        /// in a run, shown only the first time, and never shown while another message is already open.
        /// </summary>
        private static void Report(Exception problem)
        {
            WriteToLog(problem);
            string signature = SignatureOf(problem);
            if (_showingProblem || !ReportedProblems.Add(signature))
            {
                return;
            }

            _showingProblem = true;
            try
            {
                string details = problem != null ? problem.Message : "Unknown error.";
                string text = "Something went wrong, but the game is still running and you can carry on."
                              + "\r\n\r\n" + details
                              + "\r\n\r\nThis message is shown only once. Details are kept in:\r\n" + LogPath;
                HostForm owner = Application.OpenForms.OfType<HostForm>().FirstOrDefault();
                if (owner != null && !owner.IsDisposed && owner.Visible)
                {
                    MessageBox.Show(owner, text, ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);

                    // The key or the click that closed the message, made twice, must not press a
                    // button of the page behind it.
                    if (!owner.IsDisposed)
                    {
                        owner.HoldBackPresses();
                    }
                }
                else
                {
                    MessageBox.Show(text, ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception)
            {
                // Telling the host must never be the thing that stops the show.
            }
            finally
            {
                _showingProblem = false;
            }
        }

        /// <summary>The folder the program keeps its own files in: the log, the show in progress, the results.</summary>
        private static string DataFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    ProductName);
            }
        }

        private static string LogPath
        {
            get { return Path.Combine(DataFolder, LogName); }
        }

        /// <summary>
        /// What makes two problems the same problem: the kind, the message and the place it came from.
        /// </summary>
        internal static string SignatureOf(Exception problem)
        {
            return problem == null
                ? "unknown"
                : problem.GetType().FullName + "|" + problem.Message + "|" + FirstLine(problem.StackTrace);
        }

        /// <summary>
        /// Writes the problem to the log, the first time it comes in this run: the same problem can come
        /// back thirty times a second, and would fill the log with copies of itself.
        /// </summary>
        private static void WriteToLog(Exception problem)
        {
            try
            {
                // A problem may come from another thread than the one that draws the screens.
                lock (LoggedProblems)
                {
                    string signature = SignatureOf(problem);
                    if (LoggedProblems.Contains(signature))
                    {
                        return;
                    }

                    string path = LogPath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    MakeRoomInLog(path, LargestLogFile);
                    File.AppendAllText(
                        path,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  version " + Application.ProductVersion
                        + Environment.NewLine + (problem == null ? "Unknown error." : problem.ToString())
                        + Environment.NewLine + Environment.NewLine,
                        new UTF8Encoding(false));

                    // Remembered only once it is in the log, so that a problem that could not be written
                    // is tried again the next time it comes. Past the largest number nothing more is
                    // remembered: such a problem is written each time, and the size limit keeps the log small.
                    if (LoggedProblems.Count < MostLoggedProblems)
                    {
                        LoggedProblems.Add(signature);
                    }
                }
            }
            catch (Exception)
            {
                // No log is better than a second failure.
            }
        }

        /// <summary>
        /// When the log has grown past <paramref name="largest"/> bytes it is kept under the name
        /// "Problems.old.log" in the same folder (in place of an older one with that name), and a new log
        /// is started. A log that cannot be renamed is deleted instead, as the size limit comes first.
        /// </summary>
        internal static void MakeRoomInLog(string path, long largest)
        {
            var existing = new FileInfo(path);
            if (!existing.Exists || existing.Length <= largest)
            {
                return;
            }

            try
            {
                string old = Path.Combine(Path.GetDirectoryName(path), OldLogName);
                File.Delete(old);
                File.Move(path, old);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                File.Delete(path);
            }
        }

        private static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            int end = text.IndexOf('\n');
            return (end < 0 ? text : text.Substring(0, end)).Trim();
        }

        private const int ShowRestore = 9;
        private const uint EnabledPopup = 6;

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint which);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowEnabled(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetForegroundWindow(IntPtr window);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsIconic(IntPtr window);

        private const uint CopyData = 0x004A;
        private const uint AbortIfHung = 0x0002;

        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint milliseconds, out IntPtr result);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AllowSetForegroundWindow(uint process);
    }
}
