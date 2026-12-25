using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Audio;
using Otaku_Millionaire_Hot_Seat.Game;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The host's window. From top to bottom it has a menu, the page for the part of the show the host is in
    /// (welcome, opening, money tree, question, winnings) and a bar that says what happens next and who is
    /// in the Hot Seat, waiting and out. It owns the show, the timer that drives it and the Player Screen.
    /// </summary>
    public sealed class HostForm : Form
    {
        private const string ProgramName = "Otaku Millionaire Hot Seat";
        private const string WelcomeTitle = "Welcome";
        private const string WelcomeHint = "Welcome. Import the fifteen question files, then click Start The Show.";
        private const string WelcomeNote =
            "The Player Screen menu opens the window for the players and the audience. It shows the logo until the show starts.";

        private const string CloseQuestion = "A show is in progress. Close the program anyway?";
        private const string NewGameQuestion = "A show is in progress. Stop it and go back to the Welcome page?";
        private const string UndoQuestion = "Undo the last step?";
        private const string UnreadableShow =
            "A show was interrupted, but the file it was saved in cannot be read, so the show cannot be resumed.";
        private const string SetAsideNote =
            "It still holds the questions with their answers. It is removed when the next show is started.";

        /// <summary>The show is moved on this often, in milliseconds.</summary>
        private const int TickMilliseconds = 30;

        /// <summary>After this many ticks of the show's timer the displays are looked at again (see <see cref="WatchShowWindows"/>).</summary>
        private const int WatchEveryTicks = 16;

        /// <summary>Size of the menu and bar texts in points.</summary>
        private const float SmallPoints = 9f;

        // Smallest size of the window, in pixels at 96 dots per inch.
        private const int SmallestWidth = 800;
        private const int SmallestHeight = 520;

        // The longest sentences the bar is given during a show: the one about the Second Chance, and the
        // longest one with names in it (ShowController.TimeUpHint, with each player's name). Room for
        // them is set aside when a show starts, so that the bar does not change its height (and the page
        // above it its size) in the middle of the show.
        private const string LongHintSample =
            "Click Second Chance if the player takes it: Question 15 for \u00A52,000,000 instead of \u00A51,000,000, with no "
            + "lifelines. Otherwise go on: the player keeps the normal prize and the lifelines.";

        /// <summary>No more than this many different problems of one show are handed to the program's handler.</summary>
        private const int MostProblemsReported = 20;

        /// <summary>Whether the Player Screen was on screen when it last reported a change (see <see cref="OnPlayerScreenChanged"/>).</summary>
        private bool _playerScreenWasOnScreen;

        private readonly IAudioPlayer _audio;
        private readonly MenuStrip _menu;
        private readonly Panel _pages;
        private readonly InfoBar _bar;
        private readonly WelcomePage _welcome;
        private readonly OpeningPage _opening;
        private readonly LevelPage _level;
        private readonly QuestionPage _question;
        private readonly WinningsPage _winnings;
        private readonly HostPage[] _allPages;
        private readonly PlayerScreenForm _playerScreen;
        private readonly Timer _timer;
        private readonly PlayerView _logoView = new PlayerView();
        private readonly List<Exception> _problems = new List<Exception>();
        private readonly HashSet<string> _reportedProblems = new HashSet<string>(StringComparer.Ordinal);
        private readonly PageClickGuard _clickGuard;

        /// <summary>The control of the page the host has put the keyboard on (null: it belongs to the main button).</summary>
        private Control _chosenByHost;

        private ToolStripMenuItem _showPlayerScreenItem;
        private ToolStripMenuItem _fullScreenItem;
        private ToolStripMenuItem _nextDisplayItem;
        private ToolStripMenuItem _muteItem;
        private ToolStripMenuItem _resumeItem;
        private ToolStripMenuItem _undoItem;

        /// <summary>Where the show in progress and the results are kept; null keeps nothing (see <see cref="KeepShowsIn"/>).</summary>
        private ShowStore _store;

        /// <summary>True once the results of the show that is running have been written down.</summary>
        private bool _resultsWritten;

        /// <summary>True when the host has agreed to end the show by closing the program.</summary>
        private bool _showEndedByClosing;

        /// <summary>True when an interrupted show is to be offered as soon as the window is open.</summary>
        private bool _offerShowAtStart;

        private ShowController _controller;
        private HostPage _current;
        private Font _menuFont;
        private Font _barFont;
        private Font _barBoldFont;
        private int _fontDpi;
        private bool _rendering;
        private bool _renderAgain;
        private bool _drawPageNow;
        private bool _drawingHeld;
        private bool _shown;
        private bool _disposed;
        private List<string> _filesToImport;
        private string _title;
        private string _lineUp = string.Empty;
        private string _lineUpHotSeat;
        private string _lineUpWaiting;
        private string _lineUpOut;
        private AboutForm _about;
        private HelpDialog _help;

        /// <summary>What the Welcome page's bar says about the sounds (see <see cref="CheckSounds"/>); empty when all is well.</summary>
        private string _soundsNotice = string.Empty;

        /// <summary>
        /// The display this window belongs on while a show runs (the name Windows has for it), and its
        /// place there at normal size: where it is sent back to when it strays onto the display the
        /// full-screen Player Screen has to itself (see <see cref="WatchDisplays"/>). Null before a show.
        /// </summary>
        private string _homeDisplay;
        private Rectangle _homeBounds;

        /// <summary>True while the host is dragging this window or its border with the mouse.</summary>
        private bool _beingMoved;

        /// <summary>True once the host has answered No to "Resume it?" in this run: a new show may then replace the saved one unasked.</summary>
        private bool _resumeDeclined;

        /// <summary>Counts the ticks of the show's timer up to the next look at the displays.</summary>
        private int _ticksSinceWatch;

        /// <summary>Creates the host's window. It starts on the Welcome page, with no show running.</summary>
        /// <param name="audio">Where the sounds of the show are played; null plays nothing.</param>
        public HostForm(IAudioPlayer audio)
        {
            _audio = audio ?? new SilentAudioPlayer();

            AutoScaleMode = AutoScaleMode.None;
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
            StartPosition = FormStartPosition.Manual;

            _welcome = new WelcomePage();
            _opening = new OpeningPage();
            _level = new LevelPage();
            _question = new QuestionPage();
            _winnings = new WinningsPage();
            _allPages = new HostPage[] { _welcome, _opening, _level, _question, _winnings };

            _pages = new Panel { Dock = DockStyle.Fill, BackColor = Palette.Surface, Margin = Padding.Empty };
            foreach (HostPage page in _allPages)
            {
                page.Dock = DockStyle.Fill;
                page.Visible = ReferenceEquals(page, _welcome);
                _pages.Controls.Add(page);
            }

            _current = _welcome;
            _bar = new InfoBar { Dock = DockStyle.Bottom };
            _menu = BuildMenu();

            // Docked controls take their places from the last one added to the first: menu, bar, then the page.
            Controls.Add(_pages);
            Controls.Add(_bar);
            Controls.Add(_menu);
            MainMenuStrip = _menu;

            _welcome.StartRequested += OnStartRequested;
            _winnings.EndGameRequested += OnEndGameRequested;

            _playerScreen = new PlayerScreenForm();
            _playerScreen.HostWindow = this;
            _playerScreen.HoldsDisplay = PlayerScreenHoldsDisplay;
            _playerScreen.VisibleChanged += OnPlayerScreenChanged;
            _playerScreen.FullScreenChanged += OnPlayerScreenChanged;
            _playerScreen.Resize += OnPlayerScreenChanged;
            _playerScreen.CoveredByChanged += OnPlayerScreenChanged;

            _timer = new Timer { Interval = TickMilliseconds };
            _timer.Tick += OnTick;

            _clickGuard = new PageClickGuard(_pages);
            Application.AddMessageFilter(_clickGuard);
            foreach (HostPage page in _allPages)
            {
                page.StepDone += OnPageStepDone;
            }

            ApplyDpi();
            CheckSounds();
            RenderShow();
            ApplyStartBounds();
            ApplyMinimumSize();
        }

        /// <summary>
        /// Puts question files on the Welcome page as if the host had picked them there. Meant for files
        /// that are handed to the program when it is started: they are read as soon as the window is open.
        /// Does nothing once a show is running.
        /// </summary>
        /// <param name="paths">Full paths of the question files.</param>
        public void ImportAtStart(IEnumerable<string> paths)
        {
            if (paths == null)
            {
                return;
            }

            var files = new List<string>();
            foreach (string path in paths)
            {
                if (!string.IsNullOrWhiteSpace(path))
                {
                    files.Add(path);
                }
            }

            if (files.Count == 0)
            {
                return;
            }

            if (_shown)
            {
                ImportNow(files);
            }
            else
            {
                if (_filesToImport == null)
                {
                    _filesToImport = new List<string>();
                }

                _filesToImport.AddRange(files);
            }
        }

        /// <summary>The show that is running, or null before a game and after "New Game".</summary>
        internal ShowController Controller
        {
            get { return _controller; }
        }

        /// <summary>The window for the players and the audience. It exists from the start; it may be hidden.</summary>
        internal PlayerScreenForm PlayerScreen
        {
            get { return _playerScreen; }
        }

        /// <summary>The page that is on screen now.</summary>
        internal HostPage CurrentPage
        {
            get { return _current; }
        }

        /// <summary>
        /// Answers the window's yes-or-no questions ("A show is in progress. Close the program anyway?")
        /// in place of the message box. For programs that drive the window without a person, such as the
        /// preview program; null (the default) asks the host.
        /// </summary>
        internal Func<string, bool> AnswerQuestion { get; set; }

        /// <summary>
        /// Takes the window's messages ("... the show cannot be resumed.") in place of the message box.
        /// For programs that drive the window without a person; null (the default) tells the host.
        /// </summary>
        internal Action<string> TellHost { get; set; }

        /// <summary>
        /// Has the show written to this folder after every step, so that it can be resumed when the
        /// program was closed in the middle of it, and the result of every finished show added to the
        /// results file there. Until this is called nothing is written (the preview program never calls it).
        /// </summary>
        internal void KeepShowsIn(string folder)
        {
            _store = string.IsNullOrWhiteSpace(folder) ? null : new ShowStore(folder);
        }

        /// <summary>
        /// Asks the host, as soon as the window is open, whether a show that was interrupted is to be
        /// resumed. Does nothing when no show was interrupted.
        /// </summary>
        internal void OfferInterruptedShowAtStart()
        {
            if (_shown)
            {
                OfferInterruptedShow();
            }
            else
            {
                _offerShowAtStart = true;
            }
        }

        /// <summary>
        /// Starts a show with these questions and names: the Welcome page's "Start The Show" does this.
        /// Returns false, and says why in the bar, when the questions cannot make a game.
        /// </summary>
        /// <param name="questions">The fifteen questions in the order they are asked.</param>
        /// <param name="contestantNames">Up to six names in line order; blank entries get "Player 1" to "Player 6".</param>
        internal bool StartGame(IList<Question> questions, IList<string> contestantNames)
        {
            ShowController controller;
            try
            {
                controller = new ShowController(questions, contestantNames, _audio);
            }
            catch (ArgumentException)
            {
                _bar.SetTexts(
                    "The show cannot start yet: it needs all fifteen questions.",
                    "Check the list of question files, then click Start The Show again.");
                return false;
            }

            // A show that was interrupted earlier and not resumed gives way to the new one - when the
            // host has heard of it in this run of the program, or agrees now.
            if (_store != null)
            {
                if (!MayDiscardSavedShow())
                {
                    _bar.SetTexts(
                        "The new show was not started: the interrupted show is still saved.",
                        "File > Resume Interrupted Show... carries it on. To start a new show instead, click Start The Show again and answer Yes.");
                    return false;
                }

                _store.Delete();
            }

            StartGame(controller);
            return true;
        }

        /// <summary>
        /// A new show is about to take the place of one that was interrupted and is still saved. The
        /// host is asked first ("No" under Enter), unless the question whether to resume it was already
        /// answered No in this run of the program. True when the new show may start. A saved show that
        /// cannot be read, or that cannot be looked at now, holds nothing up.
        /// </summary>
        private bool MayDiscardSavedShow()
        {
            ShowStore store = _store;
            if (store == null || _resumeDeclined)
            {
                return true;
            }

            SavedShow saved;
            try
            {
                if (store.Read(out saved) != SavedShowFound.Readable || saved == null)
                {
                    return true;
                }
            }
            catch (Exception problem)
            {
                ShowStore.Report(problem);
                return true;
            }

            return Ask(HostNotices.DiscardSavedShowQuestion(saved.Where, saved.SavedAt.ToString("g")));
        }

        /// <summary>
        /// Runs a show that already exists (the preview program hands over one with a clock it can set).
        /// A show that was running before is dropped.
        /// </summary>
        internal void StartGame(ShowController controller)
        {
            if (controller == null)
            {
                throw new ArgumentNullException("controller");
            }

            DropController();
            _reportedProblems.Clear();
            _resultsWritten = false;
            _resumeDeclined = false;
            _controller = controller;
            foreach (HostPage page in _allPages)
            {
                page.Controller = controller;
            }

            controller.Changed += OnShowChanged;
            controller.StepTaken += OnShowStepTaken;
            KeepShow(controller);
            _timer.Start();

            // Where this window is now is where it belongs for the show: the Player Screen takes
            // another display, when there is one, and keeps it to itself.
            NoteHome();
            PlacePlayerScreenForShow();

            // The bar takes its height for the show, and the page above it its size, right after the
            // page is shown: the page is drawn when that is done, not before (the logo would be scaled
            // for a size that is dropped at once, and again later).
            _drawingHeld = true;
            try
            {
                WatchShowWindows();
                RenderShow();
                ReserveBarRoom(controller);
            }
            finally
            {
                _drawingHeld = false;
            }

            DrawNewPage();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            // Only now is it known how the display the window opens on is scaled.
            if (DeviceDpi != _fontDpi)
            {
                ApplyDpi();
                if (!_shown)
                {
                    ApplyStartBounds();
                }

                ApplyMinimumSize();
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            // The bar hears of its new width before the parts of the window are placed, so that it has
            // the height it needs at that width when the page above it is given the rest.
            if (_bar != null)
            {
                _bar.FitWidth(ClientSize.Width);
            }

            base.OnLayout(levent);
        }

        protected override void OnShown(EventArgs e)
        {
            _shown = true;
            base.OnShown(e);
            if (_filesToImport != null)
            {
                List<string> files = _filesToImport;
                _filesToImport = null;
                ImportNow(files);
            }

            if (_offerShowAtStart)
            {
                // Asked when the window has been drawn, so that the question stands in front of it.
                _offerShowAtStart = false;
                BeginInvoke(new Action(OfferInterruptedShow));
            }
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            // On the way to a display with a smaller scaling the window is made smaller. The smallest
            // size it may have is smaller there as well, and must be so before the window is resized:
            // the old limit would hold it at a size that may not fit on that display.
            if (e.DeviceDpiNew < e.DeviceDpiOld)
            {
                ApplyMinimumSize();
            }

            base.OnDpiChanged(e);
            ApplyDpi();
            ApplyMinimumSize();
            RefreshPageFonts();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel || !ShowInProgress)
            {
                return;
            }

            if (e.CloseReason == CloseReason.TaskManagerClosing || e.CloseReason == CloseReason.ApplicationExitCall)
            {
                return;
            }

            if (!Ask(CloseQuestion))
            {
                e.Cancel = true;
            }
            else
            {
                _showEndedByClosing = true;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _timer.Stop();
            StopSound();
            if (_showEndedByClosing && _store != null)
            {
                // The host ended the show: it is not offered again at the next start.
                _store.Delete();
            }

            DropController();
            CloseHelpers();
            if (!_playerScreen.IsDisposed)
            {
                _playerScreen.ClosingAllowed = true;
                _playerScreen.Close();
            }

            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                Application.RemoveMessageFilter(_clickGuard);
                _timer.Stop();
                _timer.Tick -= OnTick;
                _timer.Dispose();
                DropController();
                CloseHelpers();
                _playerScreen.VisibleChanged -= OnPlayerScreenChanged;
                _playerScreen.FullScreenChanged -= OnPlayerScreenChanged;
                _playerScreen.Resize -= OnPlayerScreenChanged;
                _playerScreen.CoveredByChanged -= OnPlayerScreenChanged;
                _playerScreen.HoldsDisplay = null;
                if (!_playerScreen.IsDisposed)
                {
                    _playerScreen.ClosingAllowed = true;
                    _playerScreen.Dispose();
                }
            }

            base.Dispose(disposing);

            if (disposing)
            {
                // After the controls that used them are gone.
                DisposeFont(ref _menuFont);
                DisposeFont(ref _barFont);
                DisposeFont(ref _barBoldFont);
            }
        }

        // ================================================================== the show

        /// <summary>True while a game is being played: it exists and has not reached the winnings.</summary>
        private bool ShowInProgress
        {
            get { return _controller != null && _controller.Phase != ShowPhase.Winnings; }
        }

        private void OnStartRequested(object sender, EventArgs e)
        {
            StartGame(_welcome.GetQuestions(), _welcome.GetContestantNames());
        }

        private void OnEndGameRequested(object sender, EventArgs e)
        {
            Close();
        }

        private void OnTick(object sender, EventArgs e)
        {
            ShowController controller = _controller;
            if (controller != null)
            {
                controller.Tick();
            }

            // About twice a second: where the windows are and what the bar says of it (a display can
            // come or go, and a window can be moved, without this window being told).
            if (++_ticksSinceWatch >= WatchEveryTicks)
            {
                WatchShowWindows();
            }
        }

        /// <summary>
        /// The host has answered a question of the page or closed the vote entry. The key that did it,
        /// pressed twice, must not press a button of the page behind as well: presses are held back for a
        /// moment, as after a change of page.
        /// </summary>
        private void OnPageStepDone(object sender, EventArgs e)
        {
            _clickGuard.Start();
        }

        private void OnShowChanged(object sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _controller))
            {
                RenderShow();
            }
        }

        private void OnShowStepTaken(object sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _controller))
            {
                KeepShow(_controller);
            }
        }

        /// <summary>
        /// Writes the show down as it stands after a step, so that it can be resumed. Once the winnings
        /// are shown the result is added to the results file instead, and the file of the show in
        /// progress is taken away. Nothing that goes wrong here reaches the show: it goes to the log.
        /// </summary>
        private void KeepShow(ShowController controller)
        {
            ShowStore store = _store;
            if (store == null || controller == null)
            {
                return;
            }

            try
            {
                if (controller.Phase != ShowPhase.Winnings)
                {
                    store.Save(controller.Capture());
                }
                else if (!_resultsWritten)
                {
                    _resultsWritten = true;
                    store.AppendResults(controller.ResultsRecord(DateTime.Now));
                    store.Delete();
                }
            }
            catch (Exception problem)
            {
                ShowStore.Report(problem);
            }
        }

        /// <summary>
        /// Looks for a show that was interrupted and asks whether it is to be resumed. "Yes" brings both
        /// screens up where the show stood, with the clock stopped. "No" leaves the file where it is: the
        /// File menu offers the show again until a new show is started. A file that cannot be read is
        /// spoken of once and set aside.
        /// </summary>
        private void OfferInterruptedShow()
        {
            ShowStore store = _store;
            if (store == null || _disposed || ShowInProgress)
            {
                return;
            }

            try
            {
                SavedShow saved;
                SavedShowFound found = store.Read(out saved);
                if (found == SavedShowFound.None)
                {
                    return;
                }

                if (found == SavedShowFound.Unreadable)
                {
                    Tell(UnreadableShow + "\r\n\r\nThe file was set aside as:\r\n" + store.UnreadablePath
                         + "\r\n\r\n" + SetAsideNote);
                    return;
                }

                string question = "A show was interrupted " + saved.Where + " ("
                                  + saved.SavedAt.ToString("g") + "). Resume it?";
                if (!Ask(question, true))
                {
                    // The host knows of the saved show and does not want it now: a new show may
                    // take its place without another question.
                    _resumeDeclined = true;
                    return;
                }

                if (_disposed || ShowInProgress)
                {
                    return;
                }

                ShowController controller = ShowController.Resume(saved, _audio);
                if (controller == null)
                {
                    Tell(UnreadableShow);
                    return;
                }

                StopSound();
                StartGame(controller);
            }
            catch (Exception problem)
            {
                // The program starts without the old show rather than not at all.
                ShowStore.Report(problem);
            }
        }

        /// <summary>
        /// Brings both screens up to date. A change that arrives while this is at work (a page that moves
        /// the show on from inside its own update) is not handled in the middle of it but right after.
        /// </summary>
        private void RenderShow()
        {
            if (_rendering)
            {
                _renderAgain = true;
                return;
            }

            _rendering = true;
            try
            {
                int rounds = 0;
                do
                {
                    _renderAgain = false;
                    RenderOnce();
                    rounds++;
                }
                while (_renderAgain && rounds < 10);
            }
            finally
            {
                _rendering = false;
            }

            DrawNewPage();
            ReportProblems();
        }

        /// <summary>
        /// Draws a page that has just come up at once (see <see cref="DrawNow"/>) - unless the caller
        /// has more to arrange first (the bar's height for a show, and with it the size of the page) and
        /// asks again when that is done.
        /// </summary>
        private void DrawNewPage()
        {
            if (_drawPageNow && !_drawingHeld)
            {
                _drawPageNow = false;
                DrawNow();
            }
        }

        /// <summary>
        /// Draws both windows at once, where Windows would wait until nothing else is left to do. The
        /// first drawing of a page can take long - the logo is scaled to the size of the Player Screen -
        /// and a press the host makes meanwhile (nothing has happened yet, so the button is pressed
        /// again) would be dealt with before that drawing and count as made long after the step. Drawn
        /// here, the new page is on screen before the step is over, and the guard against a second press
        /// counts from then (<see cref="PageClickGuard.Start"/>).
        /// </summary>
        private void DrawNow()
        {
            try
            {
                if (IsHandleCreated && Visible)
                {
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, DrawNowWithChildren);
                }

                if (!_playerScreen.IsDisposed && _playerScreen.IsHandleCreated && _playerScreen.Visible)
                {
                    RedrawWindow(_playerScreen.Handle, IntPtr.Zero, IntPtr.Zero, DrawNowWithChildren);
                }
            }
            catch (Exception problem)
            {
                _problems.Add(problem);
            }
        }

        private void RenderOnce()
        {
            ShowController controller = _controller;
            if (controller == null)
            {
                ShowPage(_welcome);
                RenderPlayerScreen(_logoView);
                SetTitle(WelcomeTitle);
                _bar.SetTexts(WelcomeHint, WelcomeNote);
                UpdateNotice();
                return;
            }

            HostView host = controller.Host;
            PlayerView player = controller.Player;
            HostPage page = PageFor(host.Phase);
            ShowPage(page);
            try
            {
                page.Render(host, player);
            }
            catch (Exception problem)
            {
                // One page that cannot update must not stop the Player Screen or the bar from updating.
                _problems.Add(problem);
            }

            RenderPlayerScreen(player);
            SetTitle(host.Title);
            _bar.SetTexts(host.Hint, LineUp(host));
            SettleKeyboard();
        }

        // ================================================================== the keyboard

        /// <summary>
        /// Keeps the keyboard where the host expects it while a show runs: on the button of the next step
        /// (<see cref="HostPage.KeyboardHome"/>), so that the show can be run with the Enter key or the
        /// space bar. Windows takes the keyboard away from a button that is greyed out or hidden - the
        /// main button is, while a sound plays - and either leaves it nowhere, so that no key does
        /// anything until the host clicks, or hands it to the next button of the page ("Correct Votes...",
        /// "Second Chance"), which the next press of Enter would then press. Here it is put back as soon
        /// as the main button can be pressed again, and kept off the other buttons until then.
        /// <para>
        /// A button the host has gone to on purpose (with the Tab key, an arrow key or a click) keeps the
        /// keyboard for as long as it has it.
        /// </para>
        /// </summary>
        private void SettleKeyboard()
        {
            HostPage page = _current;
            Control home = _controller == null || page == null ? null : page.KeyboardHome;
            if (home == null || !IsHandleCreated || GetActiveWindow() != Handle)
            {
                // No show, or the host is working in another window (a message, the vote entry, another program).
                return;
            }

            foreach (ToolStripItem item in _menu.Items)
            {
                if (item.Pressed)
                {
                    // A menu is open: the keys belong to it.
                    return;
                }
            }

            IntPtr focus = GetFocus();
            Control holder = focus == IntPtr.Zero ? null : FromChildHandle(focus);
            if (focus != IntPtr.Zero && holder == null)
            {
                return;
            }

            bool onThePages = holder == null || ReferenceEquals(holder, this) || ReferenceEquals(holder, _pages) || _pages.Contains(holder);
            if (!onThePages)
            {
                // In the menu.
                return;
            }

            bool canBePressed = holder != null && !(holder is ContainerControl) && !(holder is Panel) && holder.Enabled && holder.Visible;
            if (_clickGuard.HostMovedKeyboard)
            {
                _clickGuard.HostMovedKeyboard = false;
                _chosenByHost = canBePressed && !ReferenceEquals(holder, home) ? holder : null;
            }
            else if (!ReferenceEquals(holder, _chosenByHost))
            {
                _chosenByHost = null;
            }

            if (_chosenByHost != null)
            {
                return;
            }

            if (home.Visible && home.Enabled)
            {
                if (!ReferenceEquals(holder, home))
                {
                    home.Focus();
                }
            }
            else if (holder != null && !ReferenceEquals(holder, this))
            {
                // Windows moved the keyboard on to another button, or left it on one that is greyed out
                // or hidden by now: the window itself holds it until the main button is back.
                ActiveControl = null;
            }
        }

        /// <summary>The window is in front again: Windows has just chosen a control for the keyboard by its own rules.</summary>
        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            SettleKeyboard();
            if (_controller == null && !_disposed)
            {
                // The host may have been in the Sounds folder meanwhile.
                CheckSounds();
                UpdateNotice();
            }
        }

        /// <summary>The host has taken hold of the window or its border with the mouse.</summary>
        protected override void OnResizeBegin(EventArgs e)
        {
            _beingMoved = true;
            base.OnResizeBegin(e);
        }

        /// <summary>The host has let go of the window: it is where the host wants it, or it has strayed (see <see cref="WatchDisplays"/>).</summary>
        protected override void OnResizeEnd(EventArgs e)
        {
            _beingMoved = false;
            base.OnResizeEnd(e);
            if (_controller != null)
            {
                WatchShowWindows();
            }
            else if (!_disposed)
            {
                // Before the show the bar says which display the Player Screen will take: that
                // depends on where this window has just been put.
                UpdateNotice();
            }
        }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // F11 is the menu's key for the Player Screen's full screen. A key that is held down repeats,
            // and every repeat would switch the audience's screen over again: a held F11 counts once.
            if (keyData == Keys.F11 && (msg.LParam.ToInt64() & KeyHeldDown) != 0)
            {
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Set in a key message when the key was down already: the key is repeating.</summary>
        private const long KeyHeldDown = 0x40000000;

        /// <summary>The window of this program that is active now (zero when another program is in front).</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        /// <summary>The window that has the keyboard, when it belongs to this program.</summary>
        [DllImport("user32.dll")]
        private static extern IntPtr GetFocus();

        private HostPage PageFor(ShowPhase phase)
        {
            switch (phase)
            {
                case ShowPhase.Opening:
                    return _opening;
                case ShowPhase.LevelIntro:
                    return _level;
                case ShowPhase.Question:
                    return _question;
                default:
                    return _winnings;
            }
        }

        private void ShowPage(HostPage page)
        {
            if (ReferenceEquals(page, _current))
            {
                return;
            }

            if (ReferenceEquals(page, _welcome))
            {
                // The displays may have changed while another page was shown (a projector plugged
                // in during the show): which texts are very long for the host's pages is found
                // again before the list comes back.
                _welcome.DisplaysChanged();
            }

            HostPage previous = _current;
            _current = page;
            _pages.SuspendLayout();
            page.Visible = true;
            page.BringToFront();
            if (previous != null)
            {
                previous.Visible = false;
            }

            _pages.ResumeLayout(true);

            // The click that brought the new page may be the first half of a double click.
            _clickGuard.Start();
            _drawPageNow = true;

            // On a new page the keyboard starts where the page wants it.
            _chosenByHost = null;
            _clickGuard.HostMovedKeyboard = false;
        }

        private void RenderPlayerScreen(PlayerView view)
        {
            if (_playerScreen.IsDisposed)
            {
                return;
            }

            try
            {
                _playerScreen.Render(view);
            }
            catch (Exception problem)
            {
                _problems.Add(problem);
            }
        }

        /// <summary>
        /// Hands problems met while updating the screens to the program's own handler, which notes them and
        /// tells the host once. It is done after the update, so that the screens are complete first. A
        /// screen that fails every time it is updated would fail many times a second, so each kind of
        /// problem is handed over once in a show.
        /// </summary>
        private void ReportProblems()
        {
            if (_problems.Count == 0)
            {
                return;
            }

            Exception[] problems = _problems.ToArray();
            _problems.Clear();
            foreach (Exception problem in problems)
            {
                string kind = problem.GetType().FullName + "|" + problem.Message + "|"
                              + (problem.TargetSite != null ? problem.TargetSite.Name : string.Empty);
                if (_reportedProblems.Count < MostProblemsReported && _reportedProblems.Add(kind))
                {
                    Application.OnThreadException(problem);
                }
            }
        }

        private void SetTitle(string pageTitle)
        {
            string title = string.IsNullOrEmpty(pageTitle) ? ProgramName : pageTitle + " - " + ProgramName;
            if (!string.Equals(title, _title, StringComparison.Ordinal))
            {
                _title = title;
                Text = title;
            }
        }

        /// <summary>"In the Hot Seat: Akira   Waiting: Bao, Chiyo   Out: Daisuke (Question 3)"; empty parts are left out.</summary>
        private string LineUp(HostView host)
        {
            string hotSeat = host.HotSeat ?? string.Empty;
            string waiting = host.Waiting ?? string.Empty;
            string gone = host.Out ?? string.Empty;
            if (!string.Equals(hotSeat, _lineUpHotSeat, StringComparison.Ordinal)
                || !string.Equals(waiting, _lineUpWaiting, StringComparison.Ordinal)
                || !string.Equals(gone, _lineUpOut, StringComparison.Ordinal))
            {
                _lineUpHotSeat = hotSeat;
                _lineUpWaiting = waiting;
                _lineUpOut = gone;
                _lineUp = JoinLineUp(hotSeat, waiting, gone);
            }

            return _lineUp;
        }

        private const string HotSeatLabel = "In the Hot Seat: ";
        private const string WaitingLabel = "Waiting: ";
        private const string OutLabel = "Out: ";
        private const string LineUpGap = "   ";

        private static string JoinLineUp(string hotSeat, string waiting, string gone)
        {
            var text = new StringBuilder();
            AppendPart(text, HotSeatLabel, hotSeat);
            AppendPart(text, WaitingLabel, waiting);
            AppendPart(text, OutLabel, gone);
            return text.ToString();
        }

        private static void AppendPart(StringBuilder text, string label, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (text.Length > 0)
            {
                text.Append(LineUpGap);
            }

            text.Append(label).Append(value.Trim());
        }

        /// <summary>
        /// The longest line-ups a show with these players can bring. A line-up is as long as its names,
        /// its headings and the notes behind the players who are out, whoever stands where; it is
        /// longest when everybody is out, or everybody but the player in the Hot Seat, or but one who
        /// waits. The bar works out from these how many lines a line-up can take at most (see
        /// InfoBar.MostLinesOfALineUp).
        /// </summary>
        private static string[] LongestLineUps(IEnumerable<Contestant> players)
        {
            var names = new List<string>();
            var noted = new List<string>();
            foreach (Contestant player in players)
            {
                string name = (player.Name ?? string.Empty).Trim();
                names.Add(name);

                // The widest note: two digits (the digits of the window's font are all of one width).
                noted.Add(name + " (Question 00)");
            }

            if (names.Count == 0)
            {
                return new string[0];
            }

            string first = names[0];
            string second = names.Count > 1 ? names[1] : string.Empty;
            string all = string.Join(", ", noted);
            string allButOne = string.Join(", ", noted.GetRange(1, noted.Count - 1));
            string allButTwo = noted.Count > 2 ? string.Join(", ", noted.GetRange(2, noted.Count - 2)) : string.Empty;
            return new[]
            {
                JoinLineUp(first, string.Empty, allButOne),
                JoinLineUp(first, second, allButTwo),
                JoinLineUp(string.Empty, first, allButOne),
                JoinLineUp(string.Empty, string.Empty, all)
            };
        }

        /// <summary>
        /// Sets room aside in the bar for the longest texts this show can bring: the longest hint with
        /// a name in it, for each player's name (the clock can run out on any of them, and a short
        /// name of wide letters can need more room than a long one of narrow letters), a line-up in
        /// which everybody but one player is out, and as many lines as any line-up of these players
        /// can take (which of them takes most cannot be told from one example).
        /// </summary>
        private void ReserveBarRoom(ShowController controller)
        {
            HostView start = controller.Host;
            string hotSeat = start.HotSeat ?? string.Empty;
            var hints = new List<string>();
            var others = new StringBuilder();
            bool first = true;
            foreach (Contestant player in controller.Engine.Contestants)
            {
                string name = player.Name ?? string.Empty;
                hints.Add(ShowController.TimeUpHint(name));

                // The hint for a clock that waits after "Undo Last Step" or in a resumed show, with the
                // short note that stands in front of it then. (In front of one of the longest hints
                // the note can, in a narrow window, take the bar one line higher until the next step.)
                hints.Add(ShowController.HeldClockHint(name));
                if (first)
                {
                    // The first of the line sits in the Hot Seat when the show starts.
                    first = false;
                    continue;
                }

                if (others.Length > 0)
                {
                    others.Append(", ");
                }

                others.Append(name).Append(" (Question 15)");
            }

            _bar.Reserve(
                LongHintSample,
                hints,
                JoinLineUp(hotSeat, string.Empty, others.ToString()),
                LongestLineUps(controller.Engine.Contestants));
        }

        private void DropController()
        {
            ShowController controller = _controller;
            if (controller == null)
            {
                return;
            }

            controller.Changed -= OnShowChanged;
            controller.StepTaken -= OnShowStepTaken;
            _controller = null;
            _homeDisplay = null;
            _homeBounds = Rectangle.Empty;
            foreach (HostPage page in _allPages)
            {
                page.Controller = null;
            }
        }

        private void ImportNow(List<string> files)
        {
            if (_controller != null)
            {
                return;
            }

            try
            {
                _welcome.ImportFiles(files);
            }
            catch (Exception problem)
            {
                // Files that cannot be put on the list must not keep the program from starting.
                Application.OnThreadException(problem);
            }
        }

        // ================================================================== the menu

        private MenuStrip BuildMenu()
        {
            var menu = new MenuStrip();

            var file = new ToolStripMenuItem("File");
            _resumeItem = MenuItem("Resume Interrupted Show...", OnResumeClick);
            _undoItem = MenuItem("Undo Last Step...", OnUndoClick);
            file.DropDownItems.Add(MenuItem("New Game...", OnNewGameClick));
            file.DropDownItems.Add(_resumeItem);
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(_undoItem);
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add(MenuItem("Exit", OnExitClick));
            file.DropDownOpening += OnFileMenuOpening;
            UpdateFileMenu();

            var player = new ToolStripMenuItem("Player Screen");
            _showPlayerScreenItem = MenuItem("Show Player Screen", OnShowPlayerScreenClick);
            _fullScreenItem = MenuItem("Full Screen", OnFullScreenClick);
            _fullScreenItem.ShortcutKeys = Keys.F11;
            _nextDisplayItem = MenuItem("Move To Next Display", OnNextDisplayClick);
            player.DropDownItems.Add(_showPlayerScreenItem);
            player.DropDownItems.Add(_fullScreenItem);
            player.DropDownItems.Add(_nextDisplayItem);
            player.DropDownOpening += OnPlayerMenuOpening;

            var sound = new ToolStripMenuItem("Sound");
            _muteItem = MenuItem("Mute", OnMuteClick);
            sound.DropDownItems.Add(_muteItem);
            sound.DropDownItems.Add(MenuItem("Stop Sound", OnStopSoundClick));
            sound.DropDownOpening += OnSoundMenuOpening;

            var help = new ToolStripMenuItem("Help");
            help.DropDownItems.Add(MenuItem("How To Run The Show", OnHowToClick));
            help.DropDownItems.Add(MenuItem("About", OnAboutClick));

            menu.Items.Add(file);
            menu.Items.Add(player);
            menu.Items.Add(sound);
            menu.Items.Add(help);
            foreach (ToolStripMenuItem top in new[] { file, player, sound, help })
            {
                top.DropDown.Closed += OnMenuClosed;
            }

            return menu;
        }

        /// <summary>
        /// A menu has closed because one of its items was chosen. The menu lay over the page, and the
        /// keyboard goes back to the page's main button: the click or the Enter key that chose the
        /// item, made twice, must not press what is there. (F11 opens no menu and holds nothing back.)
        /// </summary>
        private void OnMenuClosed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)
            {
                HoldBackPresses();
            }
        }

        private static ToolStripMenuItem MenuItem(string text, EventHandler click)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += click;
            return item;
        }

        private void OnFileMenuOpening(object sender, EventArgs e)
        {
            UpdateFileMenu();
        }

        /// <summary>
        /// "Undo Last Step" can be chosen while a show runs that has a step to take back - not before
        /// the show, and not once the winnings are shown. "Resume Interrupted Show" can be chosen while
        /// no show runs and the file of an interrupted one is there.
        /// </summary>
        private void UpdateFileMenu()
        {
            ShowController controller = _controller;
            _undoItem.Enabled = controller != null && controller.CanUndo;
            _resumeItem.Enabled = !ShowInProgress && _store != null && _store.HasShow;
        }

        private void OnResumeClick(object sender, EventArgs e)
        {
            OfferInterruptedShow();
        }

        private void OnUndoClick(object sender, EventArgs e)
        {
            ShowController controller = _controller;
            if (controller == null || !controller.CanUndo)
            {
                return;
            }

            string question = UndoQuestion + "\r\n\r\nThe show goes back to just before "
                              + controller.UndoDescription + ". Every sound is stopped.";
            if (!Ask(question) || !ReferenceEquals(controller, _controller))
            {
                return;
            }

            try
            {
                controller.Undo();
            }
            catch (Exception problem)
            {
                _problems.Add(problem);
                ReportProblems();
            }
        }

        private void OnNewGameClick(object sender, EventArgs e)
        {
            bool running = ShowInProgress;
            if (running && !Ask(NewGameQuestion))
            {
                return;
            }

            if (running && _store != null)
            {
                // The host ended the show: it is not offered again at the next start.
                _store.Delete();
            }

            _timer.Stop();
            StopSound();
            DropController();
            _reportedProblems.Clear();
            CheckSounds();
            _drawingHeld = true;
            try
            {
                RenderShow();
                _bar.Reserve(null, null, null, null);
            }
            finally
            {
                _drawingHeld = false;
            }

            DrawNewPage();
        }

        private void OnExitClick(object sender, EventArgs e)
        {
            Close();
        }

        private void OnPlayerMenuOpening(object sender, EventArgs e)
        {
            UpdatePlayerMenu();
        }

        private void OnPlayerScreenChanged(object sender, EventArgs e)
        {
            // The Player Screen has just left the screen: closed with its cross, put aside in the
            // taskbar, hidden from the menu. Where it stood in front of this window, the second half
            // of a double click that was meant for it would press what lies behind it.
            bool onScreen = PlayerScreenOnScreen;
            if (_playerScreenWasOnScreen && !onScreen)
            {
                HoldBackPresses();
            }

            _playerScreenWasOnScreen = onScreen;
            UpdatePlayerMenu();
            if (_controller != null && !_disposed)
            {
                WatchShowWindows();
            }
        }

        private void UpdatePlayerMenu()
        {
            if (_disposed || _playerScreen.IsDisposed)
            {
                return;
            }

            _showPlayerScreenItem.Checked = PlayerScreenOnScreen;
            _fullScreenItem.Checked = PlayerScreenOnScreen && _playerScreen.FullScreen;
            _nextDisplayItem.Enabled = Screen.AllScreens.Length > 1;
        }

        private void OnShowPlayerScreenClick(object sender, EventArgs e)
        {
            if (_playerScreen.IsDisposed)
            {
                return;
            }

            if (PlayerScreenOnScreen)
            {
                _playerScreen.Hide();
            }
            else
            {
                ShowPlayerScreen();
                BringPlayerScreenForward();
            }

            UpdatePlayerMenu();
        }

        private void OnFullScreenClick(object sender, EventArgs e)
        {
            if (_playerScreen.IsDisposed)
            {
                return;
            }

            if (!PlayerScreenOnScreen)
            {
                ShowPlayerScreen();
                _playerScreen.FullScreen = true;
                BringPlayerScreenForward();
            }
            else
            {
                _playerScreen.FullScreen = !_playerScreen.FullScreen;
            }

            UpdatePlayerMenu();
        }

        private void OnNextDisplayClick(object sender, EventArgs e)
        {
            if (_playerScreen.IsDisposed)
            {
                return;
            }

            bool wasAway = !PlayerScreenOnScreen;
            ShowPlayerScreen();
            _playerScreen.MoveToNextDisplay();
            if (wasAway)
            {
                BringPlayerScreenForward();
            }

            UpdatePlayerMenu();
            if (_controller != null)
            {
                WatchShowWindows();
            }
        }

        private void OnSoundMenuOpening(object sender, EventArgs e)
        {
            _muteItem.Checked = _audio.Muted;
        }

        private void OnMuteClick(object sender, EventArgs e)
        {
            bool muted = !_audio.Muted;
            _audio.Muted = muted;
            ShowController controller = _controller;
            if (controller != null && controller.Audio != null && !ReferenceEquals(controller.Audio, _audio))
            {
                controller.Audio.Muted = muted;
            }

            _muteItem.Checked = muted;
        }

        private void OnStopSoundClick(object sender, EventArgs e)
        {
            StopSound();
        }

        private void StopSound()
        {
            _audio.Stop();
            ShowController controller = _controller;
            if (controller != null && controller.Audio != null && !ReferenceEquals(controller.Audio, _audio))
            {
                controller.Audio.Stop();
            }
        }

        private void OnHowToClick(object sender, EventArgs e)
        {
            if (_help == null || _help.IsDisposed)
            {
                _help = new HelpDialog();
                _help.FormClosed += OnHelperClosed;
                _help.Show(this);
            }
            else
            {
                _help.Activate();
            }
        }

        private void OnAboutClick(object sender, EventArgs e)
        {
            if (_about == null || _about.IsDisposed)
            {
                _about = new AboutForm();
                _about.FormClosed += OnHelperClosed;
                _about.Show(this);
            }
            else
            {
                _about.Activate();
            }
        }

        /// <summary>About or the help has been closed (see <see cref="HoldBackPresses"/>).</summary>
        private void OnHelperClosed(object sender, FormClosedEventArgs e)
        {
            HoldBackPresses();
        }

        private void CloseHelpers()
        {
            if (_about != null)
            {
                _about.Dispose();
                _about = null;
            }

            if (_help != null)
            {
                _help.Dispose();
                _help = null;
            }
        }

        private bool Ask(string question)
        {
            return Ask(question, false);
        }

        /// <param name="question">The question, to be answered with Yes or No.</param>
        /// <param name="yesFirst">True when "Yes" is the button under Enter and Space; otherwise "No" is.</param>
        private bool Ask(string question, bool yesFirst)
        {
            Func<string, bool> answer = AnswerQuestion;
            bool yes = answer != null
                ? answer(question)
                : MessageBox.Show(
                      this,
                      question,
                      ProgramName,
                      MessageBoxButtons.YesNo,
                      MessageBoxIcon.Question,
                      yesFirst ? MessageBoxDefaultButton.Button1 : MessageBoxDefaultButton.Button2) == DialogResult.Yes;

            // After "No" the show is still there, with its main button under the keyboard: the key
            // or the click that answered, made twice, must not go on to the page behind the question.
            HoldBackPresses();
            return yes;
        }

        private void Tell(string message)
        {
            Action<string> tell = TellHost;
            if (tell != null)
            {
                tell(message);
            }
            else
            {
                MessageBox.Show(this, message, ProgramName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            HoldBackPresses();
        }

        /// <summary>
        /// A window that stood in front of this one - a question, a message, About, the help - has
        /// just been closed. Presses on the page are held back for a moment, as after a change of
        /// page: the second half of a double press was meant for the window that is gone.
        /// </summary>
        internal void HoldBackPresses()
        {
            if (!_disposed)
            {
                _clickGuard.Start();
            }
        }

        // ================================================================== the Player Screen

        /// <summary>True while the Player Screen can be seen: shown and not put aside in the taskbar.</summary>
        private bool PlayerScreenOnScreen
        {
            get
            {
                return !_playerScreen.IsDisposed
                       && _playerScreen.Visible
                       && _playerScreen.WindowState != FormWindowState.Minimized;
            }
        }

        /// <summary>
        /// The host asked for the Player Screen from the menu: puts it in front of this program's other
        /// windows, without making it the active window. A Player Screen that was hidden keeps its old place
        /// behind the host's window otherwise, and on a single display most of it would stay out of sight.
        /// </summary>
        private void BringPlayerScreenForward()
        {
            if (!PlayerScreenOnScreen || !_playerScreen.IsHandleCreated)
            {
                return;
            }

            SetWindowPos(_playerScreen.Handle, IntPtr.Zero, 0, 0, 0, 0, KeepPlaceSizeAndFocus);
        }

        /// <summary>
        /// Puts the Player Screen directly behind this window, without making either the active window.
        /// "Show Player Screen" in the menu brings it in front again.
        /// </summary>
        private void PutPlayerScreenBehind()
        {
            if (!PlayerScreenOnScreen || !_playerScreen.IsHandleCreated || !IsHandleCreated)
            {
                return;
            }

            SetWindowPos(_playerScreen.Handle, Handle, 0, 0, 0, 0, KeepPlaceSizeAndFocus);
        }

        /// <summary>Shows the Player Screen with what it should show right now.</summary>
        private void ShowPlayerScreen()
        {
            if (_playerScreen.IsDisposed)
            {
                return;
            }

            ShowController controller = _controller;
            RenderPlayerScreen(controller != null ? controller.Player : _logoView);
            if (!_playerScreen.Visible)
            {
                _playerScreen.Show();
            }

            if (_playerScreen.WindowState == FormWindowState.Minimized)
            {
                // Out of the taskbar again, without making it the active window where Windows allows that.
                if (_playerScreen.IsHandleCreated)
                {
                    ShowWindow(_playerScreen.Handle, ShowWithoutMakingActive);
                }

                if (_playerScreen.WindowState == FormWindowState.Minimized)
                {
                    _playerScreen.WindowState = FormWindowState.Normal;
                }
            }
        }

        /// <summary>
        /// A show starts: with a second display the Player Screen goes there, full screen (the first display
        /// that is not the one this window is on); with one display it opens as a normal window behind this
        /// one.
        /// </summary>
        private void PlacePlayerScreenForShow()
        {
            if (_playerScreen.IsDisposed)
            {
                return;
            }

            Screen own = CurrentScreen();
            Screen[] screens = Screen.AllScreens;
            Screen target = null;
            foreach (Screen screen in screens)
            {
                if (!screen.Equals(own))
                {
                    target = screen;
                    break;
                }
            }

            if (target == null)
            {
                // One display: a Player Screen that opens now would lie on the right half of this window,
                // on the very buttons the host is about to press. It opens behind this window instead.
                bool opensNow = !PlayerScreenOnScreen;
                ShowPlayerScreen();
                if (opensNow)
                {
                    PutPlayerScreenBehind();
                }

                return;
            }

            bool wasVisible = _playerScreen.Visible;
            if (!wasVisible)
            {
                Rectangle area = target.WorkingArea;
                Size size = _playerScreen.Size;
                _playerScreen.StartPosition = FormStartPosition.Manual;
                _playerScreen.Location = new Point(
                    area.Left + Math.Max(0, (area.Width - size.Width) / 2),
                    area.Top + Math.Max(0, (area.Height - size.Height) / 2));
            }

            ShowPlayerScreen();

            // A Player Screen the host already put on another display stays where it is.
            if (!wasVisible || Screen.FromControl(_playerScreen).Equals(own))
            {
                for (int i = 0; i < screens.Length && !Screen.FromControl(_playerScreen).Equals(target); i++)
                {
                    _playerScreen.MoveToNextDisplay();
                }
            }

            if (!Screen.FromControl(_playerScreen).Equals(own))
            {
                _playerScreen.FullScreen = true;
            }
        }

        // ================================================================== the displays during a show

        /// <summary>
        /// Looks where the two windows are and brings the lasting line of the bar up to date. Nothing
        /// that goes wrong here reaches the show: it goes to the log.
        /// </summary>
        private void WatchShowWindows()
        {
            _ticksSinceWatch = 0;
            try
            {
                WatchDisplays();
                UpdateNotice();
            }
            catch (Exception problem)
            {
                ShowStore.Report(problem);
            }
        }

        /// <summary>
        /// The lasting line of the bar. Before a show: what is wrong with the sounds, if anything.
        /// During a show: where the Player Screen is - with one display, that it lies behind this
        /// window and that this window is all the room would see.
        /// </summary>
        private void UpdateNotice()
        {
            if (_disposed)
            {
                return;
            }

            if (_controller == null)
            {
                // What is wrong with the sounds comes first; otherwise, with two or more displays,
                // which of them the Player Screen will take.
                if (!string.IsNullOrEmpty(_soundsNotice))
                {
                    _bar.SetNotice(_soundsNotice, true);
                }
                else
                {
                    _bar.SetNotice(StartDisplayNotice(), false);
                }

                return;
            }

            Screen[] screens = Screen.AllScreens;
            bool onScreen = PlayerScreenOnScreen;
            bool fullScreen = onScreen && _playerScreen.FullScreen;
            int number = 0;
            bool shares = false;
            string coveredBy = null;
            if (screens.Length > 1 && onScreen)
            {
                Screen players = Screen.FromControl(_playerScreen);
                number = HostNotices.DisplayNumber(players.DeviceName, Array.IndexOf(screens, players));
                shares = players.Equals(DisplayOfThisWindow());
                Form cover = _playerScreen.CoveredBy;
                if (cover != null && !cover.IsDisposed)
                {
                    coveredBy = cover.Text ?? string.Empty;
                }
            }

            string line = HostNotices.DisplayLine(true, screens.Length, onScreen, number, fullScreen, shares, coveredBy);
            bool asItShouldBe = screens.Length > 1 && fullScreen && !shares && coveredBy == null;
            _bar.SetNotice(line, !asItShouldBe);
        }

        /// <summary>
        /// The line of the Welcome page's bar that says, with two or more displays, where the Player
        /// Screen will open when the show starts (the display <see cref="PlacePlayerScreenForShow"/>
        /// chooses). An empty string with one display, and when anything goes wrong here.
        /// </summary>
        private string StartDisplayNotice()
        {
            try
            {
                Screen[] screens = Screen.AllScreens;
                if (screens.Length <= 1 || _playerScreen.IsDisposed)
                {
                    return string.Empty;
                }

                Screen own = DisplayOfThisWindow();
                Screen target = null;
                if (_playerScreen.Visible && !Screen.FromControl(_playerScreen).Equals(own))
                {
                    // A Player Screen the host already put on another display stays where it is.
                    target = Screen.FromControl(_playerScreen);
                }
                else
                {
                    foreach (Screen screen in screens)
                    {
                        if (!screen.Equals(own))
                        {
                            target = screen;
                            break;
                        }
                    }
                }

                if (target == null)
                {
                    return string.Empty;
                }

                return HostNotices.StartDisplayLine(
                    screens.Length,
                    HostNotices.DisplayNumber(target.DeviceName, Array.IndexOf(screens, target)),
                    HostNotices.DisplayNumber(own.DeviceName, Array.IndexOf(screens, own)));
            }
            catch (Exception problem)
            {
                ShowStore.Report(problem);
                return string.Empty;
            }
        }

        /// <summary>
        /// Finds out, without loading or playing anything, whether the sounds the show calls for are
        /// there and whether files in the Sounds folder cannot be played, and keeps what the Welcome
        /// page's bar is to say about it.
        /// </summary>
        private void CheckSounds()
        {
            var player = _audio as AudioPlayer;
            if (player == null)
            {
                // No sound was asked for (a preview program): nothing to say.
                _soundsNotice = string.Empty;
                return;
            }

            try
            {
                int calledFor = SoundNames.All.Count();
                int missing = player.MissingShowSounds().Count;
                List<string> unused = player.RejectedReplacements().Select(file => file.FileName).ToList();
                _soundsNotice = HostNotices.SoundsNotice(missing, calledFor, unused);
            }
            catch (Exception problem)
            {
                // The program starts and the show runs whatever is the matter with the sounds.
                _soundsNotice = string.Empty;
                ShowStore.Report(problem);
            }
        }

        /// <summary>The display this window is on; for a window put aside in the taskbar, the display it comes back to.</summary>
        private Screen DisplayOfThisWindow()
        {
            if (!IsHandleCreated)
            {
                return Screen.FromRectangle(Bounds);
            }

            return WindowState == FormWindowState.Minimized
                ? Screen.FromRectangle(RestoreBounds)
                : Screen.FromControl(this);
        }

        /// <summary>Notes the display this window is on, and its place there, as where it belongs during the show.</summary>
        private void NoteHome()
        {
            if (WindowState == FormWindowState.Minimized)
            {
                return;
            }

            _homeDisplay = DisplayOfThisWindow().DeviceName;
            _homeBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        }

        private static Screen DisplayNamed(Screen[] screens, string name)
        {
            foreach (Screen screen in screens)
            {
                if (name != null && string.Equals(screen.DeviceName, name, StringComparison.OrdinalIgnoreCase))
                {
                    return screen;
                }
            }

            return null;
        }

        /// <summary>
        /// Asked by the Player Screen: true while a show is on the screens and the Player Screen is on
        /// a display other than the one this window belongs on. It then stays in front of this window
        /// on its display, and takes no clicks.
        /// </summary>
        private bool PlayerScreenHoldsDisplay()
        {
            if (_controller == null || _disposed || _playerScreen.IsDisposed || _homeDisplay == null)
            {
                return false;
            }

            Screen[] screens = Screen.AllScreens;
            return screens.Length > 1
                   && DisplayNamed(screens, _homeDisplay) != null
                   && !string.Equals(Screen.FromControl(_playerScreen).DeviceName, _homeDisplay, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// During a show the full-screen Player Screen keeps the display it has to itself, in front of
        /// this window: what the audience sees must not be covered because this window was dropped
        /// there. This window is then put back on the display it belongs on - where it stood there,
        /// when that is known - so that the host always has it in reach. While it shares no display
        /// with the Player Screen, where it stands is noted as where it belongs.
        /// <para>
        /// Nothing is moved while the host is still dragging the window; when there is only one
        /// display; or when it is the Player Screen that has come onto this window's display (the
        /// menu's "Move To Next Display", a projector that was unplugged): the Player Screen gives way
        /// then, as it always did, and this window stays in front.
        /// </para>
        /// </summary>
        private void WatchDisplays()
        {
            if (_controller == null || _disposed || _playerScreen.IsDisposed || !IsHandleCreated
                || WindowState == FormWindowState.Minimized)
            {
                return;
            }

            Screen[] screens = Screen.AllScreens;
            Screen players = screens.Length > 1 && PlayerScreenOnScreen && _playerScreen.FullScreen
                ? Screen.FromControl(_playerScreen)
                : null;
            if (players == null || !PlayerScreenForm.SharesDisplay(Bounds, players.Bounds))
            {
                if (!_beingMoved)
                {
                    NoteHome();
                }

                return;
            }

            Screen home = DisplayNamed(screens, _homeDisplay);
            if (home == null)
            {
                // The display this window belonged on is gone (a cable was pulled): it belongs on
                // the one Windows put it on, unless that is the Player Screen's - then on the main
                // display, or on any other.
                home = Screen.FromControl(this);
                if (home.Equals(players))
                {
                    home = Screen.PrimaryScreen != null && !Screen.PrimaryScreen.Equals(players)
                        ? Screen.PrimaryScreen
                        : screens.First(screen => !screen.Equals(players));
                }

                _homeDisplay = home.DeviceName;
                _homeBounds = Rectangle.Empty;
            }

            if (home.Equals(players) || _beingMoved)
            {
                return;
            }

            bool maximized = WindowState == FormWindowState.Maximized;
            Rectangle now = maximized ? RestoreBounds : Bounds;
            Rectangle area = home.WorkingArea;
            Rectangle target = !_homeBounds.IsEmpty
                               && Screen.FromRectangle(_homeBounds).Equals(home)
                               && !PlayerScreenForm.SharesDisplay(_homeBounds, players.Bounds)
                ? _homeBounds
                : PlayerScreenForm.MapBounds(now, Screen.FromRectangle(now).WorkingArea, area, MinimumSize);
            if (PlayerScreenForm.SharesDisplay(target, players.Bounds))
            {
                // Wholly on its own display, then.
                int width = Math.Min(target.Width, area.Width);
                int height = Math.Min(target.Height, area.Height);
                target = new Rectangle(
                    Math.Max(area.Left, Math.Min(target.Left, area.Right - width)),
                    Math.Max(area.Top, Math.Min(target.Top, area.Bottom - height)),
                    width,
                    height);
            }

            if (maximized)
            {
                WindowState = FormWindowState.Normal;
            }

            if (Bounds != target)
            {
                Bounds = target;
            }

            if (maximized)
            {
                WindowState = FormWindowState.Maximized;
            }

            // The window is where it was before: the click that let go of it there, made twice, must
            // not press what now lies under the pointer.
            HoldBackPresses();
        }

        // ================================================================== size and scaling

        /// <summary>Makes the menu and bar fonts for the display the window is on: 9 point at any scaling.</summary>
        private void ApplyDpi()
        {
            int dpi = DeviceDpi;
            if (dpi <= 0)
            {
                dpi = 96;
            }

            if (dpi == _fontDpi && _menuFont != null)
            {
                return;
            }

            Font oldMenu = _menuFont;
            Font oldBar = _barFont;
            Font oldBold = _barBoldFont;
            float pixels = SmallPoints * dpi / 72f;
            _menuFont = new Font(MenuFontName(), pixels, FontStyle.Regular, GraphicsUnit.Pixel);
            _barFont = new Font(DesignSurface.FontName, pixels, FontStyle.Regular, GraphicsUnit.Pixel);
            _barBoldFont = new Font(DesignSurface.FontName, pixels, FontStyle.Bold, GraphicsUnit.Pixel);
            _fontDpi = dpi;

            _menu.Font = _menuFont;
            _bar.SetFonts(_barFont, _barBoldFont, dpi / 96f);
            DisposeFont(ref oldMenu);
            DisposeFont(ref oldBar);
            DisposeFont(ref oldBold);
        }

        /// <summary>The font Windows uses for menus (the original's menus used it too).</summary>
        private static string MenuFontName()
        {
            try
            {
                using (Font system = SystemFonts.MenuFont)
                {
                    if (system != null)
                    {
                        return system.Name;
                    }
                }
            }
            catch (ArgumentException)
            {
                // Windows could not say; the usual menu font is used.
            }

            return "Segoe UI";
        }

        private static void DisposeFont(ref Font font)
        {
            if (font != null)
            {
                font.Dispose();
                font = null;
            }
        }

        /// <summary>
        /// The size the window opens with: the page at its original 1264 x 681 (times the display's
        /// scaling) plus the menu and the bar, made smaller in proportion when the display has no room for
        /// that, in the middle of the main display.
        /// </summary>
        private void ApplyStartBounds()
        {
            // On the main display, wherever the mouse pointer happens to be: the host finds the window
            // on the same display at every start, and the Player Screen takes the other one.
            Screen screen = IsHandleCreated ? Screen.FromControl(this) : Screen.PrimaryScreen ?? Screen.FromPoint(Cursor.Position);
            Rectangle area = screen.WorkingArea;
            float scale = DeviceDpi / 96f;
            Size frame = new Size(Width - ClientSize.Width, Height - ClientSize.Height);
            int roomWidth = Math.Max(200, area.Width - frame.Width);
            int roomHeight = Math.Max(200, area.Height - frame.Height);

            double pageWidth = DesignSurface.DesignWidth * scale;
            double pageHeight = DesignSurface.DesignHeight * scale;
            if (pageWidth > roomWidth)
            {
                pageHeight *= roomWidth / pageWidth;
                pageWidth = roomWidth;
            }

            int width = (int)Math.Round(pageWidth);
            int height = (int)Math.Round(pageHeight);
            for (int round = 0; round < 3; round++)
            {
                // The bar may need more lines when it is narrower, so ask it at the width in question.
                width = (int)Math.Round(pageWidth);
                ClientSize = new Size(width, ClientSize.Height);
                PerformLayout();
                int extras = _menu.Height + _bar.Height;
                double roomForPage = roomHeight - extras;
                height = (int)Math.Round(Math.Min(pageHeight, Math.Max(roomForPage, 100))) + extras;
                if (pageHeight <= roomForPage || roomForPage < 100)
                {
                    break;
                }

                pageWidth *= roomForPage / pageHeight;
                pageHeight = roomForPage;
            }

            ClientSize = new Size(width, height);
            Location = new Point(
                area.Left + Math.Max(0, (area.Width - Width) / 2),
                area.Top + Math.Max(0, (area.Height - Height) / 2));
        }

        private void ApplyMinimumSize()
        {
            Rectangle area = CurrentScreen().WorkingArea;
            float scale = DeviceDpi / 96f;
            MinimumSize = new Size(
                Math.Min((int)Math.Round(SmallestWidth * scale), Math.Max(200, area.Width)),
                Math.Min((int)Math.Round(SmallestHeight * scale), Math.Max(200, area.Height)));
        }

        /// <summary>The display the window is on (before it has opened: the display it will open on).</summary>
        private Screen CurrentScreen()
        {
            return IsHandleCreated ? Screen.FromControl(this) : Screen.FromRectangle(Bounds);
        }

        /// <summary>
        /// After the window moved to a display with another scaling, Windows Forms has resized the fonts of
        /// the controls on the pages by itself. The pages work out their own fonts from their size, and do
        /// so again only when that size changes; so each page is made a little smaller and put back.
        /// </summary>
        private void RefreshPageFonts()
        {
            foreach (HostPage page in _allPages)
            {
                Size size = page.Size;
                if (size.Width > 32 && size.Height > 32)
                {
                    page.Size = new Size(size.Width - 16, size.Height - 16);
                    page.Size = size;
                }
            }

            _pages.PerformLayout();
        }

        // ================================================================== a second start of the program

        /// <summary>
        /// Name of the window message by which a second copy of the program finds this window among the
        /// windows of the copy that is running (the Player Screen does not answer it).
        /// </summary>
        internal const string HelloMessageName = "GoldenBeltOtaku.OtakuMillionaireHotSeat.Hello";

        /// <summary>What this window answers to that message; it also marks the files a second copy hands over.</summary>
        internal static readonly IntPtr HelloAnswer = new IntPtr(0x4F4D4853);

        /// <summary>Answer to files that are handed over: they are being put on the Welcome page.</summary>
        internal const int FilesTaken = 1;

        /// <summary>Answer to files that are handed over: a show is running, so they were not looked at.</summary>
        internal const int FilesRefusedDuringAShow = 2;

        /// <summary>Answer to handed-over files: a show has ended and its result is still on screen.</summary>
        internal const int FilesRefusedAfterAShow = 3;

        /// <summary>The block that travels with the "copy data" message (COPYDATASTRUCT).</summary>
        [StructLayout(LayoutKind.Sequential)]
        internal struct CopyDataBlock
        {
            public IntPtr Mark;
            public int Size;
            public IntPtr Data;
        }

        private const int CopyDataMessage = 0x004A;
        private const int DisplayChangeMessage = 0x007E;
        private const int SystemCommandMessage = 0x0112;
        private const int MostHandedOverBytes = 1024 * 1024;
        private static readonly int HelloMessage = (int)RegisterWindowMessage(HelloMessageName);

        protected override void WndProc(ref Message m)
        {
            if (HelloMessage != 0 && m.Msg == HelloMessage)
            {
                m.Result = HelloAnswer;
                return;
            }

            if (m.Msg == CopyDataMessage && m.LParam != IntPtr.Zero)
            {
                var block = (CopyDataBlock)Marshal.PtrToStructure(m.LParam, typeof(CopyDataBlock));
                if (block.Mark == HelloAnswer)
                {
                    m.Result = new IntPtr(TakeHandedOverFiles(block));
                    return;
                }
            }

            base.WndProc(ref m);
            UnknownMenuKeys.Answer(ref m);
            if (m.Msg == DisplayChangeMessage && ReferenceEquals(_current, _welcome) && !IsDisposed && !Disposing)
            {
                _welcome.DisplaysChanged();
            }

            if (m.Msg == SystemCommandMessage && LeavesTheWindowOpen(m.WParam) && !IsDisposed && !Disposing)
            {
                // A command of the window's own menu (Alt+Space) has just been carried out. Chosen
                // there with the Enter key, a second Enter goes to the page's main button, as after
                // an item of the menu bar (see OnMenuClosed).
                HoldBackPresses();
            }
        }

        /// <summary>
        /// True for the commands of the window's own menu that leave the window open: Restore, Move,
        /// Size, Minimize and Maximize. Not for a window that is dragged or sized with the mouse:
        /// that is no press which could have been made twice.
        /// </summary>
        private static bool LeavesTheWindowOpen(IntPtr command)
        {
            const int Size = 0xF000;
            const int Move = 0xF010;
            const int Minimize = 0xF020;
            const int Maximize = 0xF030;
            const int Restore = 0xF120;
            int code = (int)(command.ToInt64() & 0xFFFF);
            switch (code & 0xFFF0)
            {
                case Size:
                case Move:
                    // The last four bits say where the mouse took hold of the window.
                    return (code & 0x000F) == 0;
                case Minimize:
                case Maximize:
                case Restore:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// A click on this window while the vote entry or a question is open in front of it is answered
        /// without the Windows warning tone (see <see cref="BlockedClicks"/>).
        /// </summary>
        protected override void DefWndProc(ref Message m)
        {
            if (!BlockedClicks.Handle(ref m))
            {
                base.DefWndProc(ref m);
            }
        }

        /// <summary>
        /// Question files that were given to a second start of the program (dropped on its icon while this
        /// copy was open). They are put on the Welcome page, unless a show is running or its result is
        /// still on screen. Returns <see cref="FilesTaken"/>, <see cref="FilesRefusedDuringAShow"/>,
        /// <see cref="FilesRefusedAfterAShow"/> or 0 when nothing usable came.
        /// </summary>
        private int TakeHandedOverFiles(CopyDataBlock block)
        {
            if (block.Data == IntPtr.Zero || block.Size < 2 || block.Size > MostHandedOverBytes)
            {
                return 0;
            }

            string text = Marshal.PtrToStringUni(block.Data, block.Size / 2);
            string[] paths = text.Split(new[] { '\n', '\0' }, StringSplitOptions.RemoveEmptyEntries);
            if (paths.Length == 0 || !IsHandleCreated)
            {
                return 0;
            }

            if (_controller != null)
            {
                // Also when the show is over: the Player Screen still shows what was won, and must not
                // change because somebody dropped files on the program's icon.
                return ShowInProgress ? FilesRefusedDuringAShow : FilesRefusedAfterAShow;
            }

            // The other copy waits for the answer to its message: the files are read after it has gone.
            BeginInvoke(new Action(() => ImportAtStart(paths)));
            return FilesTaken;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint RegisterWindowMessage(string name);

        // ================================================================== Windows

        /// <summary>For <see cref="SetWindowPos"/>: keep the window's place and size, and do not make it the active window.</summary>
        private const uint KeepPlaceSizeAndFocus = 0x0001 | 0x0002 | 0x0010;

        /// <summary>For <see cref="ShowWindow"/>: show the window at its normal size without making it the active window.</summary>
        private const int ShowWithoutMakingActive = 4;

        /// <summary>Changes a window's place in the order of the windows on the desktop (insertAfter zero: in front).</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        /// <summary>Shows, hides, minimizes or restores a window.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr window, int command);

        /// <summary>For <see cref="RedrawWindow"/>: draw now what is waiting to be drawn, in the window and in the controls on it.</summary>
        private const uint DrawNowWithChildren = 0x0100 | 0x0080;

        /// <summary>Draws a window, or the part of it that is waiting to be drawn.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RedrawWindow(IntPtr window, IntPtr rectangle, IntPtr region, uint flags);

        // ================================================================== clicks right after a change of page

        /// <summary>
        /// Holds back presses on the pages for a moment after the page has changed: of the left mouse
        /// button, and of the Enter key and the space bar, which press the button that has the focus. The
        /// press that changes the page may be the first half of a double click (or of two quick taps on
        /// Enter), and its second half would land on whatever the new page has in that place: "Enter
        /// Host" after "Start The Show", or "End Game", which closes the program, after "Show Winnings".
        /// (Each page already ignores a second press on its own button; this is the same care for the
        /// step from one page to the next.)
        /// <para>
        /// What counts is when the press was MADE, not when the window gets round to it. The first
        /// drawing of the logo keeps the window busy for half a second; a second click made in that time
        /// waits in the queue, and by the time it is handled the guard's time would be over. So the time
        /// Windows stamped on the press is compared, and the guard's time runs from the moment the
        /// window is free again after the change and what it brought up has been drawn: a host who
        /// sees nothing happen and clicks once more has not pressed the button of a page or a
        /// window that was not on screen yet.
        /// </para>
        /// <para>
        /// A key that is held down repeats itself about thirty times a second. For buttons only the
        /// first press of such a row counts, at any time: holding Enter a little too long must not
        /// carry the show two steps on. The same goes for an open menu: Enter held on the title of a
        /// menu opens it and must not choose its first item as well - "New Game...", which does not
        /// ask once the show is over and would take the winnings off the screen.
        /// </para>
        /// <para>
        /// The same care is taken of what such a second press can do outside the pages. On a button
        /// of another window of the program it is held back too (Enter twice on "About" would open
        /// the window and close it at once), and so is Enter in a field or a text of such a window,
        /// where it presses the window's default button - unless the host has pressed another key
        /// since. And it must not close a window: the boxes in the title
        /// bar of a window and Alt+F4 are held back for the same moment - the Player Screen, closed
        /// with a double click on its cross while it lay over this window, would take this window
        /// and the list of files with it - and Alt+F4, held down, closes one window.
        /// </para>
        /// </summary>
        private sealed class PageClickGuard : IMessageFilter
        {
            private const int LeftButtonDown = 0x0201;
            private const int LeftButtonUp = 0x0202;
            private const int LeftButtonDoubleClick = 0x0203;
            private const int TitleBarButtonDown = 0x00A1;
            private const int TitleBarDoubleClick = 0x00A3;
            private const int MinimizeBox = 8;
            private const int MaximizeBox = 9;
            private const int CloseBox = 20;
            private const int KeyDown = 0x0100;
            private const int KeyUp = 0x0101;
            private const int KeyDownWithAlt = 0x0104;
            private const int F4Key = 0x73;
            private const int EnterKey = 0x0D;
            private const int SpaceKey = 0x20;
            private const int TabKey = 0x09;
            private const int FirstArrowKey = 0x25;
            private const int LastArrowKey = 0x28;
            private const long KeyWasDownBefore = 0x40000000;

            private readonly Control _area;
            private readonly Stopwatch _sinceChange = new Stopwatch();
            private int _milliseconds;
            private int _changedAt;
            private bool _otherKeyPressed;

            public PageClickGuard(Control area)
            {
                _area = area;
            }

            /// <summary>
            /// The page has just changed (or a question of the page has just been answered): presses made
            /// from now on are held back for as long as a double click may take.
            /// </summary>
            public void Start()
            {
                _milliseconds = HostPage.SecondPressGuardMilliseconds;
                _changedAt = Environment.TickCount;
                _sinceChange.Restart();
                _otherKeyPressed = false;

                // The change is not finished here: what follows this call can take long (the first
                // drawing of the logo). The time runs from the moment the window is free again and
                // everything is drawn (see Settled). This note is handled before any press that is
                // made from now on.
                if (_area.IsHandleCreated)
                {
                    try
                    {
                        _area.BeginInvoke(new Action(Settled));
                    }
                    catch (InvalidOperationException)
                    {
                        // The window is going away.
                    }
                }
            }

            /// <summary>
            /// The window has finished the change that started the guard. What the change brought up -
            /// About, the help, the vote entry, the Player Screen - may still be waiting to be drawn:
            /// Windows sends for that last of all, after this note, and About scales the logo while it
            /// is drawn, which takes a good part of the guard's time. A window that is not drawn yet
            /// cannot be seen, so it is drawn here and the time runs from then.
            /// </summary>
            private void Settled()
            {
                if (_sinceChange.IsRunning)
                {
                    DrawOpenWindows();
                    _changedAt = Environment.TickCount;
                }
            }

            /// <summary>Draws at once what is waiting to be drawn in the windows of the program.</summary>
            private static void DrawOpenWindows()
            {
                foreach (Form window in new System.Collections.ArrayList(Application.OpenForms))
                {
                    if (window.IsHandleCreated)
                    {
                        RedrawWindow(window.Handle, IntPtr.Zero, IntPtr.Zero, DrawNowWithChildren);
                    }
                }
            }

            /// <summary>
            /// True after a key or a click with which the host may have put the keyboard on another control
            /// of the window (the Tab key, an arrow key, a click). The window sets it back.
            /// </summary>
            public bool HostMovedKeyboard { get; set; }

            /// <summary>
            /// True while presses are held back, for the press that has just been taken from the
            /// queue: it was made too soon after the change.
            /// </summary>
            private bool HoldsBackThisPress()
            {
                if (!_sinceChange.IsRunning)
                {
                    return false;
                }

                if (_sinceChange.ElapsedMilliseconds >= Presses.LongestWaitMilliseconds)
                {
                    _sinceChange.Reset();
                    return false;
                }

                // (Where it was made long enough after the change, the guard stays: a press made
                // earlier may still be waiting behind this one.)
                return Presses.Between(_changedAt, Presses.TimeOfThisMessage()) < _milliseconds;
            }

            /// <summary>True for a press that comes too soon, or that a held key repeats.</summary>
            public bool PreFilterMessage(ref Message m)
            {
                bool mouse = m.Msg == LeftButtonDown || m.Msg == LeftButtonDoubleClick;
                if (mouse || m.Msg == KeyDown)
                {
                    // The pages ask for the moment a press was made: this one - or, for a key that
                    // is held down and repeats, the moment it first went down.
                    Presses.WentDown(mouse, !mouse && (m.LParam.ToInt64() & KeyWasDownBefore) != 0);
                }
                else if (m.Msg == LeftButtonUp || m.Msg == KeyUp)
                {
                    // A button is pressed when the mouse button or the space bar comes up again; the
                    // press was made when it went down.
                    Presses.CameUp(m.Msg == LeftButtonUp);
                }

                if (m.Msg == TitleBarButtonDown || m.Msg == TitleBarDoubleClick)
                {
                    // The cross of a window of this program, or one of the boxes beside it.
                    long box = m.WParam.ToInt64();
                    return (box == CloseBox || box == MinimizeBox || box == MaximizeBox)
                           && Control.FromHandle(m.HWnd) is Form
                           && HoldsBackThisPress();
                }

                if (m.Msg == KeyDownWithAlt)
                {
                    // Alt+F4 in a window of this program. Held down, it repeats: only its first
                    // press closes a window.
                    return m.WParam.ToInt64() == F4Key
                           && Control.FromChildHandle(m.HWnd) != null
                           && ((m.LParam.ToInt64() & KeyWasDownBefore) != 0 || HoldsBackThisPress());
                }

                if (!mouse && m.Msg != KeyDown)
                {
                    return false;
                }

                long code = mouse ? 0 : m.WParam.ToInt64();
                if (mouse || code == TabKey || (code >= FirstArrowKey && code <= LastArrowKey))
                {
                    Control where = Control.FromChildHandle(m.HWnd);
                    Form window = _area.FindForm();
                    if (where != null && window != null && (ReferenceEquals(where, window) || window.Contains(where)))
                    {
                        HostMovedKeyboard = true;
                    }
                }

                bool key = !mouse && (code == EnterKey || code == SpaceKey);
                if (!mouse && !key)
                {
                    _otherKeyPressed = true;
                    return false;
                }

                // In a window other than the one the pages are in, the Enter key presses the window's
                // default button (OK in the vote entry, Close in the help) whatever control has the
                // keyboard.
                Control target = Control.FromChildHandle(m.HWnd);
                bool elsewhere = InAnotherWindow(target);
                bool pressesButton = target is ButtonBase || (elsewhere && code == EnterKey);
                if (key && (m.LParam.ToInt64() & KeyWasDownBefore) != 0 && (pressesButton || target is ToolStrip))
                {
                    // A key that is held down presses a button once, in whatever window of the
                    // program the button is, and chooses one thing in a menu.
                    return true;
                }

                if (key && elsewhere && _otherKeyPressed)
                {
                    // The host has typed something in that window already: this is no second half of
                    // the press that opened it.
                    return false;
                }

                if (target == null || !HoldsBackThisPress())
                {
                    return false;
                }

                // On the pages every click is a press, and so are Enter and the space bar on a button
                // (typing in a box of the page - the players' names - is no press of a button). In
                // the other windows of the program only what presses a button is held back.
                bool onThePages = ReferenceEquals(target, _area) || _area.Contains(target);
                return pressesButton || (mouse && onThePages);
            }

            /// <summary>
            /// True for a control in a window of the program other than the one the pages are in. (An
            /// open menu is no window in this sense: Enter chooses the marked item there.)
            /// </summary>
            private bool InAnotherWindow(Control target)
            {
                Form window = target == null ? null : target.FindForm();
                return window != null && !ReferenceEquals(window, _area.FindForm());
            }
        }

        // ================================================================== the bar at the bottom

        /// <summary>
        /// The bar at the bottom of the window: what happens next (bold) and, under it, who is in the Hot
        /// Seat, waiting and out. Long texts wrap; the bar is as tall as the longest texts it has been told
        /// to expect, so that it keeps its height while a show runs.
        /// </summary>
        private sealed class InfoBar : Control
        {
            private const int MostHintLines = 4;
            private const int MostLineUpLines = 3;
            private const int MostNoticeLines = 3;

            private const TextFormatFlags Flags =
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix
                | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl;

            private string _hint = string.Empty;
            private string _lineUp = string.Empty;
            private string _notice = string.Empty;
            private bool _noticeIsWarning;
            private int _noticeLines;
            private string _hintSample;
            private IList<string> _otherHintSamples;
            private string _lineUpSample;

            // The longest line-ups of the show (see Reserve) and, measured once for each font: the
            // width of the longest on one line, the width of their widest word and of the widest
            // gap between two words.
            private IList<string> _longestLineUps;
            private int _longestWidth = -1;
            private int _widestWord;
            private int _widestGap;
            private Font _regular;
            private Font _bold;
            private int _sideGap = 8;
            private int _topGap = 4;
            private int _bottomGap = 5;
            private int _regularLine = 15;
            private int _boldLine = 15;
            private int _hintLines = 1;
            private int _lineUpLines = 1;
            private int _arrangedWidth = -1;
            private bool _arranging;

            public InfoBar()
            {
                SetStyle(
                    ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                    true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
                BackColor = Palette.Surface;
                ForeColor = Palette.Text;
            }

            /// <summary>Gives the bar its fonts (they stay the window's) and the scaling of the display.</summary>
            public void SetFonts(Font regular, Font bold, float scale)
            {
                _regular = regular;
                _bold = bold;
                _sideGap = (int)Math.Round(8 * scale);
                _topGap = (int)Math.Round(4 * scale);
                _bottomGap = (int)Math.Round(5 * scale);
                _regularLine = LineHeight(regular);
                _boldLine = LineHeight(bold);
                _longestWidth = -1;
                Arrange(true, ClientSize.Width);
            }

            /// <summary>The two texts of the bar. Nothing happens when they are the ones already shown.</summary>
            public void SetTexts(string hint, string lineUp)
            {
                hint = hint ?? string.Empty;
                lineUp = lineUp ?? string.Empty;
                if (string.Equals(hint, _hint, StringComparison.Ordinal)
                    && string.Equals(lineUp, _lineUp, StringComparison.Ordinal))
                {
                    return;
                }

                _hint = hint;
                _lineUp = lineUp;
                Arrange(false, ClientSize.Width);
                Invalidate();
            }

            /// <summary>
            /// The lasting line at the foot of the bar, which stays whatever the two texts above it
            /// say: where the Player Screen is, or what is wrong with the sounds. An empty text takes
            /// the line away. A warning stands on yellow.
            /// </summary>
            public void SetNotice(string notice, bool warning)
            {
                notice = notice ?? string.Empty;
                if (string.Equals(notice, _notice, StringComparison.Ordinal) && warning == _noticeIsWarning)
                {
                    return;
                }

                _notice = notice;
                _noticeIsWarning = warning;
                Arrange(false, ClientSize.Width);
                Invalidate();
            }

            /// <summary>The height of the lasting line with the gaps above and below it; 0 when there is none.</summary>
            private int NoticeHeight
            {
                get { return _noticeLines == 0 ? 0 : _noticeLines * _regularLine + 2 * NoticeGap; }
            }

            private int NoticeGap
            {
                get { return Math.Max(1, _topGap / 2); }
            }

            /// <summary>
            /// Makes the bar tall enough for texts as long as these (possible hints and a line-up),
            /// whatever it shows at the moment, and for every line-up that is no longer than the longest
            /// of <paramref name="longestLineUps"/> and made of their words. Null: only as tall as what
            /// it shows.
            /// </summary>
            public void Reserve(string hintSample, IList<string> otherHintSamples, string lineUpSample, IList<string> longestLineUps)
            {
                _hintSample = hintSample;
                _otherHintSamples = otherHintSamples;
                _lineUpSample = lineUpSample;
                _longestLineUps = longestLineUps;
                _longestWidth = -1;
                Arrange(true, ClientSize.Width);
            }

            /// <summary>
            /// The most lines a line-up of this show can take at a width. Which line-up takes most
            /// cannot be told from one example: names stay whole, so a shorter line-up in another
            /// order can leave more room unused at the ends of its lines. But every line except the
            /// last is filled to within the widest word (and the widest run of blanks before a word)
            /// of the width, which bounds the number of lines of any text that is no longer than the
            /// longest one: a line-up of width T takes no more than T / (width - word - blanks) + 1
            /// lines.
            /// </summary>
            private int MostLinesOfALineUp(int width)
            {
                if (_longestLineUps == null || _longestLineUps.Count == 0)
                {
                    return 1;
                }

                if (_longestWidth < 0)
                {
                    var unlimited = new Size(int.MaxValue, int.MaxValue);
                    var measured = new Dictionary<string, int>(StringComparer.Ordinal);
                    int longest = 0;
                    int widest = 0;
                    int blanks = LineUpGap.Length;
                    for (int i = 0; i < _longestLineUps.Count; i++)
                    {
                        string lineUp = _longestLineUps[i] ?? string.Empty;
                        string[] words = lineUp.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        for (int w = 0; w < words.Length; w++)
                        {
                            // With a comma behind it: that is how the last word of a name stands in
                            // the list of those who wait. (No comma is taken off first: a name may
                            // end in one, and then stands there with two.)
                            string word = words[w] + ",";
                            int wordWidth;
                            if (!measured.TryGetValue(word, out wordWidth))
                            {
                                wordWidth = TextRenderer.MeasureText(word, _regular, unlimited, Flags).Width;
                                measured.Add(word, wordWidth);
                            }

                            widest = Math.Max(widest, wordWidth);
                        }

                        // The longest run of blanks: the gap between the parts, or more inside a name.
                        int run = 0;
                        for (int c = 0; c < lineUp.Length; c++)
                        {
                            run = lineUp[c] == ' ' ? run + 1 : 0;
                            blanks = Math.Max(blanks, run);
                        }

                        // A pixel for every word: Windows rounds the width of each run of letters.
                        longest = Math.Max(
                            longest,
                            lineUp.Length == 0 ? 0 : TextRenderer.MeasureText(lineUp, _regular, unlimited, Flags).Width + words.Length);
                    }

                    _longestWidth = longest;
                    _widestWord = widest;
                    _widestGap = Math.Max(
                        0,
                        TextRenderer.MeasureText("x" + new string(' ', blanks) + "x", _regular, unlimited, Flags).Width
                        - TextRenderer.MeasureText("xx", _regular, unlimited, Flags).Width) + 1;
                }

                if (_longestWidth <= width)
                {
                    return 1;
                }

                int filled = Math.Max(1, width - _widestWord - _widestGap);
                return _longestWidth / filled + 1;
            }

            /// <summary>
            /// The window is about to give the bar this width: makes the bar as tall as its texts need at
            /// that width. The window calls it before it places its parts, because a bar that changed its
            /// own height while being placed would be left in the wrong place.
            /// </summary>
            public void FitWidth(int width)
            {
                if (width > 0 && width != _arrangedWidth)
                {
                    Arrange(true, width);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Size size = ClientSize;
                e.Graphics.DrawLine(SystemPens.ControlDark, 0, 0, size.Width, 0);
                if (_regular == null || _bold == null)
                {
                    return;
                }

                int width = Math.Max(1, size.Width - 2 * _sideGap);
                int top = 1 + _topGap;
                int notice = NoticeHeight;
                int bottom = Math.Max(top, size.Height - _bottomGap - notice);
                if (notice > 0)
                {
                    Swatch warning = Palette.Of(ClockColor.Yellow);
                    var band = new Rectangle(0, size.Height - notice, size.Width, notice);
                    if (_noticeIsWarning)
                    {
                        using (var brush = new SolidBrush(warning.Back))
                        {
                            e.Graphics.FillRectangle(brush, band);
                        }
                    }

                    TextRenderer.DrawText(
                        e.Graphics,
                        _notice,
                        _regular,
                        new Rectangle(_sideGap, band.Top + NoticeGap, width, _noticeLines * _regularLine),
                        _noticeIsWarning ? warning.Fore : ForeColor,
                        Flags | TextFormatFlags.EndEllipsis);
                }
                if (_hint.Length > 0)
                {
                    int height = Math.Min(LinesFor(_hint, _bold, _boldLine, width), _hintLines) * _boldLine;
                    height = Math.Min(height, bottom - top);
                    TextRenderer.DrawText(
                        e.Graphics,
                        _hint,
                        _bold,
                        new Rectangle(_sideGap, top, width, height),
                        ForeColor,
                        Flags | TextFormatFlags.EndEllipsis);
                    top += height;
                }

                if (_lineUp.Length > 0 && bottom > top)
                {
                    int height = Math.Min(LinesFor(_lineUp, _regular, _regularLine, width), _lineUpLines) * _regularLine;
                    height = Math.Min(height, bottom - top);
                    TextRenderer.DrawText(
                        e.Graphics,
                        _lineUp,
                        _regular,
                        new Rectangle(_sideGap, top, width, height),
                        ForeColor,
                        Flags | TextFormatFlags.EndEllipsis);
                }
            }

            /// <summary>
            /// Works out how many lines the bar holds and gives it that height. With <paramref name="afresh"/>
            /// the count starts again from what is needed now; otherwise the bar only ever grows.
            /// </summary>
            private void Arrange(bool afresh, int clientWidth)
            {
                if (_arranging || _regular == null || _bold == null)
                {
                    return;
                }

                _arranging = true;
                try
                {
                    int width = Math.Max(1, clientWidth - 2 * _sideGap);
                    int hintLines = Math.Max(
                        LinesFor(_hint, _bold, _boldLine, width),
                        LinesFor(_hintSample, _bold, _boldLine, width));
                    for (int i = 0; _otherHintSamples != null && i < _otherHintSamples.Count; i++)
                    {
                        hintLines = Math.Max(hintLines, LinesFor(_otherHintSamples[i], _bold, _boldLine, width));
                    }
                    int lineUpLines = Math.Max(
                        LinesFor(_lineUp, _regular, _regularLine, width),
                        LinesFor(_lineUpSample, _regular, _regularLine, width));
                    lineUpLines = Math.Max(lineUpLines, Math.Min(MostLineUpLines, MostLinesOfALineUp(width)));
                    if (!afresh)
                    {
                        hintLines = Math.Max(hintLines, _hintLines);
                        lineUpLines = Math.Max(lineUpLines, _lineUpLines);
                    }

                    _hintLines = Math.Min(hintLines, MostHintLines);
                    _lineUpLines = Math.Min(lineUpLines, MostLineUpLines);

                    // The lasting line takes the room its text needs now: it changes seldom.
                    _noticeLines = _notice.Length == 0
                        ? 0
                        : Math.Min(LinesFor(_notice, _regular, _regularLine, width), MostNoticeLines);
                    _arrangedWidth = clientWidth;
                    int height = 1 + _topGap + _hintLines * _boldLine + _lineUpLines * _regularLine + _bottomGap + NoticeHeight;
                    if (Height != height)
                    {
                        Height = height;
                    }
                }
                finally
                {
                    _arranging = false;
                }

                Invalidate();
            }

            private static int LineHeight(Font font)
            {
                return Math.Max(1, TextRenderer.MeasureText("Xg", font, new Size(int.MaxValue, int.MaxValue), Flags).Height);
            }

            /// <summary>Number of lines a text takes at a width; an empty text counts as one line.</summary>
            private static int LinesFor(string text, Font font, int lineHeight, int width)
            {
                if (string.IsNullOrEmpty(text))
                {
                    return 1;
                }

                int height = TextRenderer.MeasureText(text, font, new Size(width, int.MaxValue), Flags).Height;
                return Math.Max(1, (height + lineHeight / 2) / lineHeight);
            }
        }

        // ================================================================== "How To Run The Show"

        /// <summary>A plain window with the steps of a show and the layout of a question file.</summary>
        private sealed class HelpDialog : Form
        {
            /// <summary>Where replacement sounds go, as the help text says it. A copy that was installed
            /// as an MSIX package has no folder "next to the program" that can be written to.</summary>
            private static string SoundsFolderInWords()
            {
                string folder = SoundBank.InstalledAsPackage ? SoundBank.DefaultOverrideFolder() : null;
                return folder == null
                    ? "a folder called Sounds next to the program"
                    : "the folder " + folder + " (make the folder if it is not there)";
            }

            private static readonly string Steps =
                "BEFORE THE SHOW\r\n"
                + "\r\n"
                + "1. Write fifteen question files, one for each question. \"Question files\" below says what goes in them.\r\n"
                + "2. On the Welcome page click Import Question Files... and choose the fifteen files. Start The Show can be clicked when every question has a usable file. If the last line of the bar at the bottom is yellow there, something is wrong with the sounds: it says what.\r\n"
                + "3. Type the six players' names in line order. Player 1 starts in the Hot Seat. The game always has six players: a seat whose name is left empty is played as \"Player 1\" to \"Player 6\".\r\n"
                + "4. Connect the projector or TV as a second display and set Windows to extend the desktop, not to duplicate it. The Player Screen then opens there, full screen, when the show starts. The Player Screen menu shows or hides it, switches full screen (F11) and moves it to the next display.\r\n"
                + "5. Keep Windows' own sounds out of the loudspeakers: in Settings > System > Sound > More sound settings, on the Sounds tab, choose the sound scheme \"No Sounds\", and turn on Do not disturb under Settings > System > Notifications. In Windows 10: Settings > System > Sound > Sound Control Panel for the sound scheme, and Settings > System > Focus assist.\r\n"
                + "6. Click Start The Show. The program asks first when a question file could not be read again (the copy imported earlier is then used) or when two questions are the same question. Yes starts the show; No leaves the page as it is.\r\n"
                + "\r\n"
                + "KEEP THIS WINDOW TO YOURSELF\r\n"
                + "\r\n"
                + "As soon as an answer is locked in, this window shows whether it is right, before the answer is revealed. The players and the audience must not see it: do not duplicate (mirror) the displays and do not share this window in a video call. The room is shown the Player Screen only.\r\n"
                + "During a show the last line of the bar at the bottom says where the Player Screen is. With one display it warns, in yellow, that the Player Screen is behind this window and that this window is all the room would see.\r\n"
                + "With two or more displays the full-screen Player Screen keeps its display during a show: this window, dropped there, is put back on its own display; a click on the Player Screen does nothing, and neither a double click nor Esc takes it out of full screen. F11 and Player Screen, Full Screen still do. To swap the displays, choose Player Screen, Move To Next Display first, then drag this window.\r\n"
                + "This window opens on the display Windows calls the main display. If that is the projector or the TV, the room would see this window: drag it to your own display before you click Start The Show. With two or more displays the last line of the bar on the Welcome page says which display the Player Screen will take and which one this window is on.\r\n"
                + "\r\n"
                + "DURING THE SHOW\r\n"
                + "\r\n"
                + "The large button always carries out the next step, and its caption says what that step is. The bar at the bottom of the window explains the step and shows who is in the Hot Seat, who is waiting and who is out.\r\n"
                + "\r\n"
                + "1. Opening: Enter Host, Introduce Contestants, First Player In, Show Level 1 Money Tree.\r\n"
                + "2. Before each level the money tree page takes you through the money tree, the topics, the lifelines and the rules of the level. Then it starts the level.\r\n"
                + "3. For each question: Show Question, then Show Choices. The clock starts with the choices.\r\n"
                + "4. When the player gives a final answer, click that choice. When the player asks for a lifeline, click that lifeline. An answer or a lifeline that was called before the clock ran out can still be clicked after it has: until you reveal the time-out or use the Pass, and on Question 10 a lifeline only until the break. After such an Ask a Friend, Double Dip or Ask the Audience the clock restarts at 15 seconds.\r\n"
                + "5. As soon as an answer is locked in, your page says whether it is right and, if it is wrong, marks the correct choice (except for a wrong first Double Dip answer: the player still has a second one). Reveal Answer shows it to the players. The correct answer is not shown to you before an answer is locked in.\r\n"
                + "6. A player who gives a wrong answer is out, and the next player in line takes the Hot Seat. A player whose time runs out is out too, unless they can still pass: then they must use the Pass.\r\n"
                + "7. Ask the Audience: when the audience has shown hands, click Enter Audience Votes and type the number of hands for each choice. If nobody raised a hand, leave the four boxes at 0 and click OK; the window then asks whether that is right, and another click on OK confirms it.\r\n"
                + "8. There are three breaks: after Question 5, at Question 10 before its answer is revealed, and after Question 14.\r\n"
                + "9. Before Question 15, when at least two players are still in the game, the Level 4 money tree page offers Second Chance: Question 15 for \u00A51,000,000 (\u00A52,000,000 if the million is still on the money tree) instead of the normal amount, with no lifelines. Click Second Chance only when the player takes it.\r\n"
                + "10. At the end of the game the Winnings page shows the prize. End Game closes the program.\r\n"
                + "\r\n"
                + "KEYBOARD\r\n"
                + "\r\n"
                + "Enter or the space bar presses the large button; the keyboard stays on it during the show. A double click, or a key that is held down, counts once. End Game takes a click, or the Tab key and then Enter.\r\n"
                + "\r\n"
                + "LIFELINES\r\n"
                + "\r\n"
                + "Pass: every player has one, Questions 1 to 10. The question goes to the next player in line, who must answer it and gets its full time. A player whose time runs out must use the Pass if they can. It cannot be used by a player who was handed the question, after another lifeline on the same question, or when only one player is left.\r\n"
                + "Ask a Friend and Double Dip: once in the game, from Question 6.\r\n"
                + "Trust the Computer: once in the game, Questions 6 to 14. A click on it asks \"Use Trust the Computer?\" first, because the answer the computer locks in cannot be changed. The clock runs on while the question is open.\r\n"
                + "Ask the Audience: once in the game, from Question 11.\r\n"
                + "Ask a Friend, Double Dip and Ask the Audience stop the clock. It restarts at the next 15 second mark above the time that was left.\r\n"
                + "No lifeline may follow Ask a Friend, Double Dip or Trust the Computer on the same question. After Ask the Audience, Ask a Friend and Double Dip may still be used.\r\n"
                + "A lifeline that cannot be used on the question is not on the page.\r\n"
                + "\r\n"
                + "LEVELS\r\n"
                + "\r\n"
                + "Level 1: Questions 1 to 5, 15 seconds each.\r\n"
                + "Level 2: Questions 6 to 10, 30 seconds each.\r\n"
                + "Level 3: Questions 11 to 14, 45 seconds each.\r\n"
                + "Level 4: Question 15, 45 seconds.\r\n"
                + "\r\n"
                + "QUESTION FILES\r\n"
                + "\r\n"
                + "A question file is a plain text file with nine lines:\r\n"
                + "\r\n"
                + "Line 1: the topic\r\n"
                + "Lines 2 to 4: the question (leave the lines you do not need empty)\r\n"
                + "Lines 5 to 8: the choices A, B, C and D\r\n"
                + "Line 9: the correct answer, either the exact text of the correct choice or its letter (A, B, C or D)\r\n"
                + "\r\n"
                + "Anything after line 9 is ignored.\r\n"
                + "\r\n"
                + "Put the number of the question in every file name, in digits: \"Question 01\" to \"Question 15\". Roman numerals, number words and kanji numerals are not read as numbers. After an import, look at the list: it shows which file each question has, and the line under it says which files were placed by a number elsewhere in their name.\r\n"
                + "\r\n"
                + "UNDO LAST STEP\r\n"
                + "\r\n"
                + "File, Undo Last Step... takes the show back to just before the last lifeline that was used, the last answer that was revealed (also the first Double Dip answer, and a time-out) or the taking of the Second Chance. It asks first and names the step.\r\n"
                + "It takes back one step, once: the step before it cannot be taken back, and an undo cannot be undone. Every sound stops and none is played again.\r\n"
                + "The clock comes back stopped. If it was counting down, the large button reads Restart Clock and the clock restarts at the 15 second mark at or above the time it shows (17.5 restarts at 30; a clock that had just been restarted at 15 restarts at 15); the answer or the lifeline the player asked for can be clicked instead.\r\n"
                + "Trust the Computer, undone and used again on the same question, locks in the same choice.\r\n"
                + "\r\n"
                + "IF THE SHOW IS INTERRUPTED\r\n"
                + "\r\n"
                + "After every step the show is written to the file \"Show in progress.txt\" in the folder %LOCALAPPDATA%\\Otaku Millionaire Hot Seat. The file holds the questions with their answers, so keep it private. It is removed when the Winnings page is reached, on New Game and when you close the program during a show.\r\n"
                + "After a crash or a power cut, start the program again, with or without question files: it asks whether to resume the show. Yes brings both screens up at the last step, with the clock stopped (Restart Clock restarts it at the 15 second mark at or above the time it shows); music is not started again. No keeps the file, with its answers, and File, Resume Interrupted Show... offers the show again until a new show is started.\r\n"
                + "Starting a new show removes the saved one for good. If you were not asked about it since the program was started, Start The Show asks first; No is under Enter.\r\n"
                + "A file that is damaged or was changed by hand is not resumed: it is set aside as \"Show in progress (unreadable).txt\" in the same folder. That copy still holds the questions with their answers. It is removed when the next show is started, or delete it yourself.\r\n"
                + "\r\n"
                + "RESULTS AND PROBLEMS\r\n"
                + "\r\n"
                + "When the Winnings page is reached, the result is added to \"Results.txt\" in the same folder: the date, the six names, what happened on each question, the Second Chance, the prize and the winner. It holds no question and no answer.\r\n"
                + "Problems are written to \"Problems.log\" in that folder, each different problem once in a run of the program. A log that has grown large is kept as \"Problems.old.log\".\r\n"
                + "\r\n"
                + "SOUNDS\r\n"
                + "\r\n"
                + "To replace a sound, put a WAV file with the same name into " + SoundsFolderInWords() + ". It must be a plain (uncompressed, PCM) WAV file; any other file is passed over and the built-in sound plays. The Welcome page names such files in the last line of the bar.\r\n"
                + "\r\n"
                + "MENUS\r\n"
                + "\r\n"
                + "File, New Game... goes back to the Welcome page. The question files you imported stay on the list.\r\n"
                + "File, Resume Interrupted Show... and File, Undo Last Step... are described above.\r\n"
                + "Player Screen shows or hides the window for the players, switches it to full screen and moves it to the next display.\r\n"
                + "Sound, Mute silences the sounds. Stop Sound stops the sound that is playing now.";

            private readonly Font _font;
            private bool _shown;

            public HelpDialog()
            {
                _font = new Font(DesignSurface.FontName, 9.75f);

                SuspendLayout();
                AutoScaleDimensions = new SizeF(96f, 96f);
                AutoScaleMode = AutoScaleMode.Dpi;
                Font = _font;
                Text = "How To Run The Show";
                FormBorderStyle = FormBorderStyle.Sizable;
                MaximizeBox = false;
                MinimizeBox = false;
                ShowIcon = false;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = Palette.Surface;
                ForeColor = Palette.Text;
                ClientSize = new Size(640, 560);
                MinimumSize = new Size(420, 300);

                var steps = new TextBox
                {
                    Multiline = true,
                    ReadOnly = true,
                    WordWrap = true,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = SystemColors.Window,
                    ForeColor = SystemColors.WindowText,
                    Text = Steps,
                    Bounds = new Rectangle(12, 12, 616, 499),
                    Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                    TabIndex = 1
                };
                steps.Select(0, 0);
                steps.KeyPress += OnStepsKeyPress;

                var close = new Button
                {
                    Text = "Close",
                    UseVisualStyleBackColor = true,
                    Bounds = new Rectangle(553, 523, 75, 25),
                    Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                    TabIndex = 0
                };
                close.Click += OnCloseClick;

                Controls.Add(steps);
                Controls.Add(close);
                AcceptButton = close;
                CancelButton = close;
                ActiveControl = close;
                ResumeLayout(false);
            }

            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                CenterOnOwner();
            }

            /// <summary>
            /// The text cannot be changed. Windows answers a key typed into such a text with its warning
            /// tone, so the keys stop here; Ctrl+C (copy) is the only one the text has a use for.
            /// </summary>
            private static void OnStepsKeyPress(object sender, KeyPressEventArgs e)
            {
                const char Copy = (char)3;
                if (e.KeyChar != Copy)
                {
                    e.Handled = true;
                }
            }

            /// <summary>Alt with a letter that no menu knows is answered without the Windows warning tone.</summary>
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                UnknownMenuKeys.Answer(ref m);
            }

            /// <summary>
            /// A click on this window while the vote entry or a question is open in front of it is answered
            /// without the Windows warning tone (see <see cref="BlockedClicks"/>).
            /// </summary>
            protected override void DefWndProc(ref Message m)
            {
                if (!BlockedClicks.Handle(ref m))
                {
                    base.DefWndProc(ref m);
                }
            }

            protected override void OnShown(EventArgs e)
            {
                _shown = true;
                base.OnShown(e);
            }

            protected override void OnDpiChanged(DpiChangedEventArgs e)
            {
                base.OnDpiChanged(e);
                if (!_shown)
                {
                    CenterOnOwner();
                }
            }

            protected override void Dispose(bool disposing)
            {
                base.Dispose(disposing);
                if (disposing)
                {
                    _font.Dispose();
                }
            }

            private void OnCloseClick(object sender, EventArgs e)
            {
                Close();
            }

            private void CenterOnOwner()
            {
                Form owner = Owner;
                Rectangle limits;
                Rectangle anchor;
                if (owner != null && !owner.IsDisposed && owner.Visible && owner.WindowState != FormWindowState.Minimized)
                {
                    anchor = owner.Bounds;
                    limits = Screen.FromControl(owner).WorkingArea;
                }
                else
                {
                    limits = Screen.FromPoint(Cursor.Position).WorkingArea;
                    anchor = limits;
                }

                Size size = Size;
                if (size.Height > limits.Height)
                {
                    size.Height = limits.Height;
                    Size = size;
                }

                int x = anchor.Left + (anchor.Width - size.Width) / 2;
                int y = anchor.Top + (anchor.Height - size.Height) / 2;
                x = Math.Max(limits.Left, Math.Min(x, limits.Right - size.Width));
                y = Math.Max(limits.Top, Math.Min(y, limits.Bottom - size.Height));
                Location = new Point(x, y);
            }
        }
    }
}
