using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Game;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The first page of the host's window, shown before a game exists. The host imports the fifteen
    /// question files here (one file per question; the topic is line 1 of each file), sees for every
    /// question whether its file can be used, may type the six players' names, and starts the show.
    /// </summary>
    /// <remarks>
    /// The page never shows the text of a question, its choices or its answer: only the file name, the
    /// topic and what is wrong with a file. It works without a show (<see cref="HostPage.Controller"/> is
    /// null here) and does not depend on <see cref="Render"/> being called.
    /// </remarks>
    public sealed class WelcomePage : HostPage
    {
        private const int RowCount = GameEngine.QuestionCount;
        private const int PlayerCount = GameEngine.ContestantCount;
        private const int NameLength = 24;
        private const string ProgramName = "Otaku Millionaire Hot Seat";
        private const string FileFilter = "Text files (*.txt)|*.txt|All files (*.*)|*.*";

        // ---- the table of question files, in design pixels on the 1264 x 681 surface ----
        // The widths of the columns with fixed texts and of the buttons are what those texts need at
        // their own size in every window from 900 x 500 up: letters are a whole number of pixels high,
        // so in some windows a text is a little wider, for its size, than in the design. The file
        // name and the topic have the rest.
        private const int TableLeft = 16;
        private const int NumberWidth = 92;
        private const int LevelLeft = TableLeft + NumberWidth;
        private const int LevelWidth = 152;
        private const int FileLeft = LevelLeft + LevelWidth;
        private const int FileWidth = 191;
        private const int TopicLeft = FileLeft + FileWidth;
        private const int TopicWidth = 191;
        private const int StatusLeft = TopicLeft + TopicWidth + 4;
        private const int StatusWidth = 144;
        private const int BrowseLeft = StatusLeft + StatusWidth + 6;
        private const int BrowseWidth = 80;
        private const int RemoveLeft = BrowseLeft + BrowseWidth + 4;
        private const int RemoveWidth = 72;
        private const int TableRight = RemoveLeft + RemoveWidth;
        private const int HeaderTop = 12;
        private const int HeaderHeight = 20;
        private const int RowsTop = 34;
        private const int RowPitch = 30;
        private const int StatusInset = 3;
        private const int ButtonInset = 2;

        /// <summary>Room kept free at the right end of a file name, so that it stays apart from the topic beside it.</summary>
        private const int FileNameGap = 6;

        /// <summary>Pixels on the screen between the edge of a button and the room for its caption.</summary>
        private const int ButtonFrame = 4;

        // ---- below the table: the buttons for the selected row, then the details ----
        private const int ToolsTop = RowsTop + RowCount * RowPitch + 6;
        private const int ToolsHeight = 30;
        private const int ToolWidth = 104;
        private const int NotesTop = ToolsTop + ToolsHeight + 8;
        private const int NotesBottom = 669;
        private const int NotesGap = 4;

        // ---- the column on the right, where the original Welcome window had its one tall button ----
        private const int SideLeft = 962;
        private const int SideWidth = 266;
        private const int LogoTop = 12;
        private const int LogoHeight = 150;
        private const int NameTop = 166;
        private const int NameHeight = 26;
        private const int ImportTop = 202;
        private const int ImportHeight = 50;
        private const int PlayersCaptionTop = 258;
        private const int PlayersCaptionHeight = 42;
        private const int PlayersTop = 302;
        private const int PlayerPitch = 29;
        private const int PlayerBoxHeight = 24;
        private const int PlayerLabelWidth = 64;
        private const int ReadyTop = 478;
        private const int ReadyHeight = 70;
        private const int StartTop = 554;
        private const int StartHeight = 115;

        // ---- font sizes in points, as on the design surface ----
        private const float HeaderPoints = 9f;
        private const float CellPoints = 10f;
        private const float MinCellPoints = 8f;

        /// <summary>
        /// To make it fit, the text of a label is never made smaller than letters of this many pixels,
        /// whatever the window size: it is what the smallest size of the table comes to in a 900 x 500
        /// window, and about the least that can be read.
        /// </summary>
        private const float SmallestLetters = 7.5f;
        private const float RowButtonPoints = 9f;
        private const float ToolPoints = 10f;
        private const float NotePoints = 10f;
        private const float MinNotePoints = 8f;
        private const float TitlePoints = 12f;
        private const float ImportPoints = 14f;
        private const float StartPoints = 22f;

        // ---- tab order: the main steps first, then the table ----
        private const int ImportTabIndex = 0;
        private const int FirstNameTabIndex = 1;
        private const int StartTabIndex = FirstNameTabIndex + PlayerCount;
        private const int FirstRowTabIndex = StartTabIndex + 1;
        private const int FirstToolTabIndex = FirstRowTabIndex + RowCount * 2;

        /// <summary>
        /// The widest of the short texts of the status column. The column takes the size at which this one
        /// fits, so that the statuses of all rows look alike at every window size.
        /// </summary>
        private const string WidestStatus = "Answer not a choice";

        /// <summary>How a label measures a text that needs no line break.</summary>
        private const TextFormatFlags LineFlags = TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        /// <summary>How a label measures a text that it breaks into lines.</summary>
        private const TextFormatFlags BlockFlags = LineFlags | TextFormatFlags.WordBreak;

        private static readonly Size Unbounded = new Size(int.MaxValue, int.MaxValue);
        private static readonly char[] Spaces = { ' ' };

        /// <summary>How a text is fitted into a cell of the table.</summary>
        private enum CellKind
        {
            /// <summary>One line; the end is replaced by dots when even the smallest size is too wide.</summary>
            OneLine,

            /// <summary>
            /// One line or, for a long name with spaces, two; when that is still too little the middle is
            /// replaced by dots, so that the start and the end of the name stay.
            /// </summary>
            FileName,

            /// <summary>One line or, for a long text with spaces, two; the end is replaced by dots.</summary>
            Topic
        }

        /// <summary>The controls of one row of the table.</summary>
        private sealed class Row
        {
            public Label Number;
            public Label Level;
            public Label File;
            public Label Topic;
            public Label Status;
            public Button Browse;
            public Button Remove;
        }

        /// <summary>What a control was last fitted with, so that fitting the same again costs nothing.</summary>
        private sealed class Fit
        {
            public string Key;
            public bool Shortened;
        }

        private readonly Row[] _rows = new Row[RowCount];
        private readonly QuestionFileResult[] _files = new QuestionFileResult[RowCount];
        private readonly TextBox[] _names = new TextBox[PlayerCount];
        private readonly List<Label> _headers = new List<Label>();
        private readonly List<Label> _numberCells = new List<Label>();
        private readonly List<Label> _levelCells = new List<Label>();
        private readonly List<Label> _playerLabels = new List<Label>();
        private readonly Dictionary<Control, Fit> _fits = new Dictionary<Control, Fit>();
        private readonly Dictionary<Control, string> _tipTexts = new Dictionary<Control, string>();
        private readonly Dictionary<Control, bool> _enabled = new Dictionary<Control, bool>();
        private readonly List<int> _problemRows = new List<int>();
        private readonly List<int> _checkRows = new List<int>();
        private readonly List<int> _missing = new List<int>();
        private readonly Stopwatch _sinceStart = new Stopwatch();
        private int _startedAt;
        private readonly ToolTip _tips = new ToolTip();
        private readonly object _logoLock = new object();

        private List<int>[] _shared = new List<int>[RowCount];

        /// <summary>
        /// For every row, the numbers of the other questions whose files - other files - hold the same
        /// question (the same text and the same four choices), or null.
        /// </summary>
        private List<int>[] _sameText = new List<int>[RowCount];

        /// <summary>The questions the rows were last compared for, and the groups of the same question found among them.</summary>
        private readonly Question[] _sameJudged = new Question[RowCount];
        private IList<IList<int>> _sameGroups;

        /// <summary>The questions whose files were gone or could not be opened when the files were last read again.</summary>
        private readonly List<int> _notReadAgain = new List<int>();
        private int _readyCount;
        private bool _anyShared;
        private bool _anySameText;
        private PictureBox _logo;
        private Bitmap _logoArrived;
        private bool _logoCancelled;
        private Bitmap _logoMaster;
        private Bitmap _logoShown;
        private Label _title;
        private Label _playersCaption;
        private Button _import;
        private Button _start;
        private Button _moveUp;
        private Button _moveDown;
        private Button _clearAll;
        private Label _moveHint;
        private Label _details;
        private Label _remarks;
        private Label _readyLine;
        private OpenFileDialog _importDialog;
        private OpenFileDialog _browseDialog;
        private int _selected = -1;
        private int _hover = -1;
        private float _statusPoints = CellPoints;
        private string _importSummary = string.Empty;
        private string _importNote = string.Empty;

        /// <summary>Which usable files the last import took the place of ("Replaced: ..."), or an empty string.</summary>
        private string _importReplaced = string.Empty;

        /// <summary>
        /// What was handed to <see cref="ImportFiles"/> while "Clear All" waits for its answer, batch
        /// by batch; null while no such question is open.
        /// </summary>
        private List<List<string>> _arrivedWhileAsked;

        /// <summary>
        /// Where the reports of the imports are kept while the host cannot see what the page says of each: a
        /// window stands in front of it, or several imports follow one another in one step. Null
        /// otherwise. What they said is then told together (see <see cref="SayTogether"/>).
        /// </summary>
        private List<ImportReport> _reports;

        /// <summary>
        /// True when the files in the list were taken one higher than the numbers in their names, because
        /// those count from 0 ("Question 00" is Question 1). A corrected file that is imported later is
        /// then read the same way.
        /// </summary>
        private bool _listCountsFromZero;

        /// <summary>
        /// For each question, whether its file was taken one higher than the number in its name. The
        /// list counts from 0 while it holds such a file, and no longer once the last of them has been
        /// replaced or removed (see <see cref="NoteCounting"/>).
        /// </summary>
        private readonly bool[] _oneHigher = new bool[RowCount];
        private string _overview = string.Empty;
        private string _notesKey;
        private bool _remarksShown;
        private bool _refreshing;
        private bool _refreshAgain;

        /// <summary>Creates the page with an empty list of question files.</summary>
        public WelcomePage()
        {
            Surface.SuspendLayout();
            try
            {
                BuildTable();
                BuildTools();
                BuildSide();
            }
            finally
            {
                Surface.ResumeLayout(false);
            }

            Surface.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    SelectRow(RowAt(Surface.ToDesign(e.Location)));
                }
            };
            Surface.MouseMove += delegate { TrackPointer(); };
            Surface.MouseLeave += delegate { TrackPointer(); };
            Surface.FactorChanged += OnFactorChanged;

            // Dropping files needs a single-threaded apartment, which the program's main thread is.
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                AllowDrop = true;
                Surface.AllowDrop = true;
                DragEnter += delegate(object sender, DragEventArgs e) { FilesDragged(e); };
                DragOver += delegate(object sender, DragEventArgs e) { FilesDragged(e); };
                DragDrop += delegate(object sender, DragEventArgs e) { FilesDropped(e); };
                Surface.DragEnter += delegate(object sender, DragEventArgs e) { FilesDragged(e); };
                Surface.DragOver += delegate(object sender, DragEventArgs e) { FilesDragged(e); };
                Surface.DragDrop += delegate(object sender, DragEventArgs e) { FilesDropped(e); };
            }

            FitFixedTexts();
            RefreshView();

            // The logo is a very large picture; reading it must not hold up the window.
            ThreadPool.QueueUserWorkItem(LoadLogoInBackground);
        }

        // ================================================================== what the host's window uses

        /// <summary>
        /// Raised when the host clicks "Start The Show". Only raised while <see cref="IsReady"/>.
        /// </summary>
        public event EventHandler StartRequested;

        /// <summary>True when all fifteen questions have a file that can be used.</summary>
        public bool IsReady
        {
            get
            {
                for (int i = 0; i < RowCount; i++)
                {
                    if (_files[i] == null || !_files[i].IsValid)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// The fifteen questions in the order they are asked. The list is empty while the page is not
        /// <see cref="IsReady"/>.
        /// </summary>
        public IList<Question> GetQuestions()
        {
            var questions = new List<Question>(RowCount);
            if (IsReady)
            {
                for (int i = 0; i < RowCount; i++)
                {
                    questions.Add(_files[i].Question);
                }
            }

            return questions;
        }

        /// <summary>
        /// The six players' names in line order (the first one starts in the Hot Seat). An entry is an
        /// empty string where the host left the box blank.
        /// </summary>
        public IList<string> GetContestantNames()
        {
            var names = new List<string>(PlayerCount);
            for (int i = 0; i < PlayerCount; i++)
            {
                string name = (_names[i].Text ?? string.Empty).Trim();
                if (name.Length > NameLength)
                {
                    int length = char.IsHighSurrogate(name[NameLength - 1]) ? NameLength - 1 : NameLength;
                    name = name.Substring(0, length).Trim();
                }

                names.Add(name);
            }

            return names;
        }

        /// <summary>
        /// Reads question files as if the host had picked them with "Import Question Files...": the files
        /// are put with the questions they belong to (see <see cref="QuestionImport.Plan"/>), replacing
        /// what those questions held. A folder among the paths stands for the text files inside it.
        /// Nothing changes when no path is given. Call it on the thread of the window.
        /// </summary>
        /// <param name="paths">Full paths of the files; null and blank entries are ignored.</param>
        public void ImportFiles(IEnumerable<string> paths)
        {
            if (paths == null)
            {
                return;
            }

            List<string> given = paths.ToList();
            if (_arrivedWhileAsked != null)
            {
                // "Clear All" is waiting for its answer: after "Yes" these files are put into the
                // emptied list once more, as if they had come after the answer.
                _arrivedWhileAsked.Add(given);
            }

            bool folders;
            List<string> chosen = FilesAmong(given, out folders);
            if (chosen.Count == 0)
            {
                // Nothing was chosen at all: as when the Open dialog is cancelled, nothing changes.
                if (folders)
                {
                    _importSummary = NoTextFiles;
                    _importNote = string.Empty;
                    _importReplaced = string.Empty;
                    KeepReport(new ImportReport());
                    RefreshView();
                }

                return;
            }

            var report = new ImportReport();
            report.Names.AddRange(chosen.Select(QuestionImport.ShownName));
            _importNote = string.Empty;
            _importReplaced = string.Empty;

            // A few files without question numbers in their names go where no usable file is yet, and a
            // file the list already holds is read again where it is.
            var taken = new bool[RowCount];
            var listed = new string[RowCount];
            bool anyListed = false;
            for (int i = 0; i < RowCount; i++)
            {
                taken[i] = _files[i] != null && _files[i].IsValid;
                listed[i] = _files[i] != null ? _files[i].SourcePath : null;
                anyListed |= _files[i] != null;
            }

            if (!anyListed)
            {
                // Nothing is left of the list that counted from 0.
                Array.Clear(_oneHigher, 0, RowCount);
                _listCountsFromZero = false;
            }

            ImportPlan plan;
            try
            {
                plan = QuestionImport.Plan(chosen, RowCount, null, taken, listed, _listCountsFromZero);
            }
            catch (Exception ex) when (IsFileTrouble(ex))
            {
                _importSummary = "The files could not be imported: " + ex.Message;
                report.Failed = true;
                KeepReport(report);
                RefreshView();
                return;
            }

            report.CompleteSet = plan.CompleteSet;
            var filled = new List<int>();
            var replaced = new List<RowFile>();
            for (int i = 0; i < RowCount && i < plan.Slots.Count; i++)
            {
                if (plan.Slots[i] != null)
                {
                    bool sameFile = _files[i] != null
                                    && string.Equals(PathKey(_files[i].SourcePath), PathKey(plan.Slots[i].SourcePath), StringComparison.OrdinalIgnoreCase);
                    // A file that cannot be used is no loss, unless the host is about to read that it
                    // was imported.
                    if ((taken[i] || CameWith(_reports, i)) && !sameFile)
                    {
                        replaced.Add(new RowFile(i, _files[i].SourcePath));
                    }

                    _files[i] = plan.Slots[i];
                    if (i < plan.TakenOneHigher.Count && plan.TakenOneHigher[i])
                    {
                        report.OneHigher.Add(new RowFile(i, _files[i].SourcePath));
                    }

                    // A file that was only read again where it stands was not counted this time: it
                    // keeps what was noted when it came.
                    if (plan.CompleteSet || !sameFile)
                    {
                        _oneHigher[i] = i < plan.TakenOneHigher.Count && plan.TakenOneHigher[i];
                    }

                    filled.Add(i + 1);
                    report.Filled.Add(i);
                    report.Placed.Add(QuestionImport.ShownName(_files[i].SourcePath));
                }
                else if (plan.CompleteSet)
                {
                    // A complete set replaces the whole list. A question it has no file for (two of its
                    // files are named for the same question) must not keep the file of the show before
                    // and call itself ready.
                    _files[i] = null;
                    _oneHigher[i] = false;
                    report.LeftWithout.Add(i);
                }
            }

            // A file that stands in more than one row was read again for the first of them (see
            // QuestionImport.Plan): the other rows show the same reading.
            for (int i = 0; !plan.CompleteSet && i < RowCount && i < plan.Slots.Count; i++)
            {
                if (plan.Slots[i] == null)
                {
                    continue;
                }

                string key = PathKey(plan.Slots[i].SourcePath);
                for (int other = 0; other < RowCount; other++)
                {
                    if (other != i && _files[other] != null && (other >= plan.Slots.Count || plan.Slots[other] == null)
                        && string.Equals(PathKey(_files[other].SourcePath), key, StringComparison.OrdinalIgnoreCase))
                    {
                        _files[other] = plan.Slots[i];
                    }
                }
            }

            NoteCounting();
            report.LeftOut.AddRange(plan.Skipped);

            if (filled.Count == 0)
            {
                _importSummary = NothingImported;
            }
            else if (filled.Count == RowCount)
            {
                _importSummary = RowCount + " files were imported, one for each question.";
            }
            else if (filled.Count == 1)
            {
                _importSummary = "1 file was imported for " + QuestionList(filled) + ".";
            }
            else
            {
                _importSummary = filled.Count + " files were imported for " + QuestionList(filled) + ".";
            }

            // When only some questions were given new files, say which usable files they took the
            // place of. It stands behind what the import has to say about files it moved or left
            // out (see Remarks): where the notes area is too short for all of it, that must not be
            // the part that is cut off.
            if (replaced.Count > 0 && filled.Count < RowCount && !plan.CompleteSet)
            {
                report.Replaced.AddRange(replaced);
                _importReplaced = ReplacedList(replaced);
            }

            _importNote = plan.Note ?? string.Empty;
            KeepReport(report);
            _selected = -1;
            RefreshView();
        }

        /// <summary>What the page says when a folder was given that has no text files in it, and nothing else.</summary>
        private const string NoTextFiles = "No files were imported: there are no text files (.txt) in that folder.";

        /// <summary>The same news beside that of other files, which were imported (see <see cref="SayTogether"/>).</summary>
        private const string NoTextFilesBesideOthers = "Nothing was imported from a folder that has no text files (.txt) in it.";

        /// <summary>What the page says first when no question was given a file; the note says why.</summary>
        private const string NothingImported = "None of the chosen files were imported.";

        /// <summary>
        /// How the sentence of the note on a complete set begins when a question was left without a
        /// file (see <see cref="ImportPlan.Note"/>): "No chosen file is for Question 7, which has no
        /// file now."
        /// </summary>
        private const string LeftWithoutFile = "No chosen file is for ";

        /// <summary>How the note begins that says why files were taken one higher than their names say.</summary>
        private const string NamesFromZero = "The numbers in the file names start at 0";

        /// <summary>The same when the files in the list are the reason (<see cref="_listCountsFromZero"/>).</summary>
        private const string ListFromZero = "The files in the list are numbered from 0";

        /// <summary>How many files a sentence of the page gives by name; it counts the others.</summary>
        private const int NamesInASentence = 5;

        /// <summary>A file and the row (counted from 0) in which an import put it or found it.</summary>
        private sealed class RowFile
        {
            public RowFile(int row, string path)
            {
                Row = row;
                Path = path;
            }

            public int Row { get; }

            public string Path { get; }
        }

        /// <summary>What one call of <see cref="ImportFiles"/> had to say, and what is needed to say it together with others.</summary>
        private sealed class ImportReport
        {
            public string Summary = string.Empty;
            public string Note = string.Empty;

            /// <summary>True for a complete set, which replaced the whole list.</summary>
            public bool CompleteSet;

            /// <summary>True when the import failed as a whole, so that nothing was done with its files.</summary>
            public bool Failed;

            /// <summary>The names of the files, as the note gives them.</summary>
            public readonly List<string> Names = new List<string>();

            /// <summary>The rows (counted from 0) that were given a file.</summary>
            public readonly List<int> Filled = new List<int>();

            /// <summary>The names, as the note gives them, of the files that were put into a row.</summary>
            public readonly List<string> Placed = new List<string>();

            /// <summary>The rows (counted from 0) that a complete set had no file for.</summary>
            public readonly List<int> LeftWithout = new List<int>();

            /// <summary>The files that were taken one higher than the number in their name.</summary>
            public readonly List<RowFile> OneHigher = new List<RowFile>();

            /// <summary>The paths of the files that were left out, in the order in which the note speaks of them.</summary>
            public readonly List<string> LeftOut = new List<string>();

            /// <summary>The files that were replaced.</summary>
            public readonly List<RowFile> Replaced = new List<RowFile>();
        }

        /// <summary>A sentence of the note of an import, and the files it is about.</summary>
        private sealed class NoteSentence
        {
            public NoteSentence(string text, IEnumerable<string> names)
            {
                Text = text;
                string covered = Covered(text, names, Names);
                SaysLeftOut = covered.Contains(" left out") || covered.Contains(" not imported");
            }

            public string Text { get; }

            /// <summary>
            /// Whether the sentence says of files that they were left out or not imported. The other
            /// sentences give a reason or speak of a number; they may name such a file once more.
            /// (The names of the files are not looked at for this.)
            /// </summary>
            public bool SaysLeftOut { get; }

            /// <summary>The names of files that stand in the sentence.</summary>
            public List<string> Names { get; } = new List<string>();

            /// <summary>
            /// The paths of the files of which this sentence says that they were left out: first those it
            /// names, then those it only counts (see <see cref="ShareOutLeftOut"/>).
            /// </summary>
            public List<string> LeftOut { get; } = new List<string>();

            /// <summary>How many of <see cref="LeftOut"/> the sentence names.</summary>
            public int Named { get; set; }
        }

        /// <summary>Keeps what the page now says of an import, when it is to be told together with others.</summary>
        private void KeepReport(ImportReport report)
        {
            report.Summary = _importSummary;
            report.Note = _importNote;
            if (_reports != null)
            {
                _reports.Add(report);
            }
        }

        /// <summary>Imports files as one of several imports that are told together.</summary>
        private void ImportAlso(IEnumerable<string> paths, List<ImportReport> reports)
        {
            _reports = reports;
            try
            {
                ImportFiles(paths);
            }
            finally
            {
                _reports = null;
            }
        }

        /// <summary>Whether the file that stands in a row came with one of these imports.</summary>
        private bool CameWith(IList<ImportReport> reports, int row)
        {
            return reports != null && _files[row] != null && reports.Any(report => report.Filled.Contains(row));
        }

        /// <summary>Whether a row holds this very file.</summary>
        private bool StandsIn(int row, string path)
        {
            return _files[row] != null
                   && string.Equals(PathKey(_files[row].SourcePath), PathKey(path), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether any row holds this very file.</summary>
        private bool IsListed(string path)
        {
            return Enumerable.Range(0, RowCount).Any(row => StandsIn(row, path));
        }

        /// <summary>
        /// The sentence about the files that were replaced: the first five by name, the others counted;
        /// an empty string when there are none.
        /// </summary>
        private static string ReplacedList(IEnumerable<RowFile> files)
        {
            const int named = NamesInASentence;
            List<string> replaced = files
                .Select(file => "Question " + (file.Row + 1) + " (" + QuestionImport.ShownName(file.Path) + ")")
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (replaced.Count == 0)
            {
                return string.Empty;
            }

            int more = replaced.Count - named;
            return "Replaced: " + string.Join(", ", replaced.Take(named))
                   + (more > 0 ? " and " + more + (more == 1 ? " other" : " others") : string.Empty) + ".";
        }

        /// <summary>
        /// Puts what several imports had to say into one remark that is true of the list as it stands
        /// after the last of them. In their order: how many files and what was done with those that were
        /// moved or left out, import by import, and last which files were replaced. What no longer
        /// holds is left out. Returns false, and changes nothing, when there are not several: what
        /// the page says of one import is right as it is.
        /// </summary>
        private bool SayTogether(IList<ImportReport> reports)
        {
            if (reports.Count < 2)
            {
                return false;
            }

            // A complete set replaces the whole list, so nothing of what was said of the files before
            // the last such set is true of the list any more. That a folder had no text files in it
            // still is, and so is that files could not be imported at all.
            int start = reports.Count - 1;
            while (start > 0 && !reports[start].CompleteSet)
            {
                start--;
            }

            List<ImportReport> told = reports.Where((report, at) => at >= start || report.Summary == NoTextFiles || report.Failed).ToList();
            bool onlyFolders = told.All(report => report.Summary == NoTextFiles);
            bool imported = told.Any(report => report.Filled.Count > 0);
            var sentences = new List<string>();
            string saidLast = string.Empty;
            foreach (ImportReport report in told)
            {
                string summary = report.Summary;
                if (summary == NoTextFiles && !onlyFolders)
                {
                    summary = NoTextFilesBesideOthers;
                }
                else if (summary == NothingImported && imported)
                {
                    // It would be read as said of all of them. The note names the files that were not
                    // imported.
                    summary = string.Empty;
                }

                // The same number of files for the same questions is not said twice in a row. Where
                // another import stands between the two it is said again: what follows would
                // otherwise be read as said of that one.
                bool again = report.Filled.Count > 0 ? summary == saidLast : sentences.Contains(summary);
                if (summary.Length > 0 && !again)
                {
                    sentences.Add(summary);
                }

                if (report.Filled.Count > 0)
                {
                    saidLast = summary;
                }

                foreach (string sentence in NoteAsItStands(report))
                {
                    if (!sentences.Contains(sentence))
                    {
                        sentences.Add(sentence);
                    }
                }
            }

            _importSummary = string.Join(" ", sentences);
            _importNote = string.Empty;

            // A file that was put back into its row by a later import was not replaced after all.
            _importReplaced = ReplacedList(told.SelectMany(report => report.Replaced).Where(file => !StandsIn(file.Row, file.Path)));
            return true;
        }

        /// <summary>
        /// The sentences of the note of an import that are true of the list as it now stands. Whether one
        /// is true is not read from its words but known from what the import did and from the rows.
        /// </summary>
        private List<string> NoteAsItStands(ImportReport report)
        {
            bool stillHigher = report.OneHigher.Any(file => StandsIn(file.Row, file.Path));
            List<int> without = report.LeftWithout.Where(row => _files[row] == null).Select(row => row + 1).ToList();
            List<string> listedSince = report.LeftOut.Where(IsListed).Select(QuestionImport.ShownName).ToList();
            var standing = new List<string>();
            bool gone = false;
            List<NoteSentence> sentences = SentencesOf(report.Note, report.Names).Select(text => new NoteSentence(text, report.Names)).ToList();
            ShareOutLeftOut(report, sentences);
            foreach (NoteSentence about in sentences)
            {
                string sentence = about.Text;
                if (sentence.StartsWith(LeftWithoutFile, StringComparison.Ordinal))
                {
                    if (without.Count == report.LeftWithout.Count)
                    {
                        standing.Add(sentence);
                    }
                    else if (without.Count > 0)
                    {
                        standing.Add(LeftWithoutFile + QuestionList(without) + (without.Count == 1 ? ", which has no file now." : ", which have no file now."));
                    }

                    continue;
                }

                if (!stillHigher && (sentence.StartsWith(NamesFromZero, StringComparison.Ordinal) || sentence.StartsWith(ListFromZero, StringComparison.Ordinal)))
                {
                    // The files this was said of have been replaced since.
                    continue;
                }

                // A file that was left out and has been put on the list since: what was said of it no
                // longer holds, nor does what follows without naming a file (advice, a reason). The
                // sentence that says which files were left out may only have counted that file.
                if (about.LeftOut.Count > 0)
                {
                    gone = about.LeftOut.Any(IsListed);
                }
                else if (about.Names.Count > 0)
                {
                    gone = about.Names.Any(listedSince.Contains);
                }

                if (!gone)
                {
                    standing.Add(sentence);
                    continue;
                }

                // Of the other files that were left out with it the page still says that they were: by
                // name as before, or by number. Where none is left of those that had a name in the
                // sentence, the next ones are named.
                List<string> stillNamed = about.LeftOut.Take(about.Named).Where(path => !IsListed(path)).Select(QuestionImport.ShownName).ToList();
                List<string> stillCounted = about.LeftOut.Skip(about.Named).Where(path => !IsListed(path)).Select(QuestionImport.ShownName).ToList();
                if (stillNamed.Count == 0)
                {
                    stillNamed = stillCounted.Take(NamesInASentence).ToList();
                    stillCounted.RemoveRange(0, stillNamed.Count);
                }

                if (stillNamed.Count > 0)
                {
                    standing.Add(string.Join(", ", stillNamed)
                                 + (stillCounted.Count > 0 ? " and " + stillCounted.Count + " more" : string.Empty)
                                 + (stillNamed.Count + stillCounted.Count == 1 ? " was left out." : " were left out."));
                }
            }

            return standing;
        }

        /// <summary>
        /// Finds for every file that was left out the sentence that says so. A sentence names the first few
        /// of its files and counts the rest, and the plan gives the files in the order of the sentences:
        /// those that stand between the last file one sentence names and the first that the next one
        /// names are the ones the former counted. How many they are is not read from its words.
        /// Several such sentences can follow each other (a complete set says of each group of files why
        /// it was left out); a sentence that only gives a reason or speaks of a number is never the one.
        /// </summary>
        private static void ShareOutLeftOut(ImportReport report, List<NoteSentence> sentences)
        {
            List<string> names = report.LeftOut.Select(QuestionImport.ShownName).ToList();
            NoteSentence owner = null;
            int next = 0;
            for (int i = 0; i < sentences.Count; i++)
            {
                NoteSentence sentence = sentences[i];
                if (!sentence.SaysLeftOut)
                {
                    // It gives a reason or speaks of a number. It may name a file that was left out once
                    // more, but it is not the sentence that says so.
                    continue;
                }

                int first = names.FindIndex(sentence.Names.Contains);
                if (first < next)
                {
                    // It names no file that was left out, or says something more of one that a sentence
                    // before it has already said this of.
                    continue;
                }

                if (sentence.Names.All(report.Placed.Contains) && sentences.Skip(i + 1).Any(later => later.SaysLeftOut && later.Names.Contains(names[first])))
                {
                    // It speaks of a file that was put into a row. The one that was left out has the same
                    // name and comes from another folder, and a later sentence says so.
                    continue;
                }

                if (owner != null)
                {
                    owner.LeftOut.AddRange(report.LeftOut.GetRange(next, first - next));
                }

                owner = sentence;
                next = first;
                while (next < names.Count && sentence.Names.Contains(names[next]))
                {
                    owner.LeftOut.Add(report.LeftOut[next]);
                    next++;
                }

                owner.Named = owner.LeftOut.Count;
            }

            if (owner != null)
            {
                owner.LeftOut.AddRange(report.LeftOut.Skip(next));
            }
        }

        /// <summary>
        /// The text with every name of a file in it covered up, sign for sign; the names that were found
        /// are added to <paramref name="found"/>. The longest is looked for first, because a name can be
        /// part of another.
        /// </summary>
        private static string Covered(string text, IEnumerable<string> names, ICollection<string> found)
        {
            foreach (string name in names.Where(name => name.Length > 0).OrderByDescending(name => name.Length))
            {
                if (text.Contains(name))
                {
                    found.Add(name);
                    text = text.Replace(name, new string('_', name.Length));
                }
            }

            return text;
        }

        /// <summary>
        /// The sentences of a note, a remark in brackets being one of its own. A dot and a blank inside the
        /// name of a file ("Dr. Stone.txt") do not end a sentence.
        /// </summary>
        private static List<string> SentencesOf(string note, IEnumerable<string> names)
        {
            string covered = Covered(note, names, new List<string>());
            var sentences = new List<string>();
            int start = 0;
            for (int i = 1; i < covered.Length; i++)
            {
                if (covered[i] == ' ' && (covered[i - 1] == '.' || (i > 1 && covered[i - 1] == ')' && covered[i - 2] == '.')))
                {
                    sentences.Add(note.Substring(start, i - start));
                    start = i + 1;
                }
            }

            if (start < note.Length)
            {
                sentences.Add(note.Substring(start));
            }

            return sentences;
        }

        /// <summary>
        /// The list counts from 0 while it holds a file that was taken one higher than the number in
        /// its name. Once the last of those has been replaced with Browse..., removed or cleared,
        /// nothing in the list counts from 0, and a file that comes later is read by its own number.
        /// </summary>
        private void NoteCounting()
        {
            _listCountsFromZero = _oneHigher.Any(higher => higher);
        }

        /// <summary>
        /// Reads the listed files once more, so that a file the host corrected after importing it is used as
        /// it is now. A file that cannot be found or opened any more (a memory stick that was taken out)
        /// keeps what was imported, and its question is noted in <see cref="NotReadAgain"/>. Returns the
        /// numbers of the questions whose files have become unusable.
        /// </summary>
        internal IList<int> ReadFilesAgain()
        {
            var spoiled = new List<int>();
            _notReadAgain.Clear();
            for (int i = 0; i < RowCount; i++)
            {
                if (_files[i] == null || !_files[i].IsValid)
                {
                    continue;
                }

                QuestionFileResult fresh = QuestionFile.Load(_files[i].SourcePath);
                if (fresh.IsValid)
                {
                    _files[i] = fresh;
                }
                else if (!fresh.Problems.Contains(QuestionFileProblem.NotFound) &&
                         !fresh.Problems.Contains(QuestionFileProblem.Unreadable))
                {
                    _files[i] = fresh;
                    spoiled.Add(i + 1);
                }
                else
                {
                    _notReadAgain.Add(i + 1);
                }
            }

            return spoiled;
        }

        /// <summary>
        /// The numbers of the questions whose files were gone or could not be opened when
        /// <see cref="ReadFilesAgain"/> last read the files: they are played as they were imported.
        /// </summary>
        internal IList<int> NotReadAgain
        {
            get { return _notReadAgain.ToArray(); }
        }

        /// <summary>
        /// What the host is asked before the show starts, with the list as it stands and what
        /// <see cref="ReadFilesAgain"/> last found: which files could not be read again and which
        /// questions are the same question. Null when there is nothing to ask about.
        /// </summary>
        internal string StartQuestion()
        {
            var questions = new Question[RowCount];
            var paths = new string[RowCount];
            for (int i = 0; i < RowCount; i++)
            {
                if (_files[i] != null && _files[i].IsValid)
                {
                    questions[i] = _files[i].Question;
                    paths[i] = PathKey(_files[i].SourcePath);
                }
            }

            return HostNotices.StartQuestion(_notReadAgain, HostNotices.SameQuestions(questions, paths));
        }

        /// <summary>
        /// Does nothing: this page shows no part of a running game. It is kept up to date by what the host
        /// does on it.
        /// </summary>
        public override void Render(HostView host, PlayerView player)
        {
        }

        // ================================================================== for previews and tests

        /// <summary>
        /// Stands in for the Open dialog when set: given true for "several files" and the dialog's title,
        /// returns the chosen paths, or null for Cancel. Null (the normal case) shows the real dialog.
        /// </summary>
        internal Func<bool, string, string[]> FilePicker { get; set; }

        /// <summary>
        /// Stands in for the questions of this page when set: "Clear All", and the one that is asked
        /// before the show starts when files could not be read again or two rows hold the same
        /// question. Null shows the real message box.
        /// </summary>
        internal Func<string, bool> Confirm { get; set; }

        /// <summary>Number of the selected question (1 to 15), or 0 when no row is selected.</summary>
        internal int SelectedQuestion
        {
            get { return _selected + 1; }
            set { SelectRow(value - 1); }
        }

        /// <summary>The text of the details line.</summary>
        internal string DetailsText
        {
            get { return _details.Text; }
        }

        /// <summary>The remarks above the details line (what the last import did, files used twice).</summary>
        internal string RemarksText
        {
            get { return _remarksShown ? _remarks.Text : string.Empty; }
        }

        /// <summary>The line beside "Start The Show".</summary>
        internal string ReadyText
        {
            get { return _readyLine.Text; }
        }

        /// <summary>The status shown for a question (1 to 15).</summary>
        internal string StatusText(int question)
        {
            return question >= 1 && question <= RowCount ? _rows[question - 1].Status.Text : string.Empty;
        }

        /// <summary>True once the logo has been read and is on the page.</summary>
        internal bool LogoShown
        {
            get { return _logoShown != null; }
        }

        /// <summary>The tooltip of a control of this page, or an empty string.</summary>
        internal string TipOf(Control control)
        {
            return _tips.GetToolTip(control) ?? string.Empty;
        }

        /// <summary>Puts the mouse pointer, as far as the page is concerned, on a point of the design surface.</summary>
        internal void HoverAt(Point design)
        {
            SetHover(RowAt(design));
        }

        /// <summary>Handles a key as if it had been pressed while the page has the focus.</summary>
        internal bool PressKey(Keys keyData)
        {
            return HandleKey(keyData);
        }

        /// <summary>Files are being dragged over the page: a copy is offered when they are files.</summary>
        internal void FilesDragged(DragEventArgs e)
        {
            bool files = false;
            try
            {
                files = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
            }
            catch (ExternalException)
            {
                files = false;
            }

            // Never "move": the program only reads the files.
            if (files && (e.AllowedEffect & DragDropEffects.Copy) != 0)
            {
                e.Effect = DragDropEffects.Copy;
            }
            else if (files && (e.AllowedEffect & DragDropEffects.Link) != 0)
            {
                e.Effect = DragDropEffects.Link;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        /// <summary>Files were dropped onto the page: the same as picking them with the import button.</summary>
        internal void FilesDropped(DragEventArgs e)
        {
            string[] paths = null;
            try
            {
                paths = e.Data == null ? null : e.Data.GetData(DataFormats.FileDrop) as string[];
            }
            catch (ExternalException)
            {
                paths = null;
            }

            if (paths != null && paths.Length > 0)
            {
                ImportFiles(paths);
            }
        }

        // ================================================================== building the page

        private void BuildTable()
        {
            _headers.Add(AddCell("Question", TableLeft, HeaderTop, NumberWidth, HeaderHeight, ContentAlignment.MiddleLeft));
            _headers.Add(AddCell("Level and time", LevelLeft, HeaderTop, LevelWidth, HeaderHeight, ContentAlignment.MiddleLeft));
            _headers.Add(AddCell("File", FileLeft, HeaderTop, FileWidth, HeaderHeight, ContentAlignment.MiddleLeft));
            _headers.Add(AddCell("Topic", TopicLeft, HeaderTop, TopicWidth, HeaderHeight, ContentAlignment.MiddleLeft));
            _headers.Add(AddCell("Status", StatusLeft, HeaderTop, StatusWidth, HeaderHeight, ContentAlignment.MiddleCenter));

            for (int i = 0; i < RowCount; i++)
            {
                _rows[i] = BuildRow(i);
                _numberCells.Add(_rows[i].Number);
                _levelCells.Add(_rows[i].Level);
            }
        }

        private Row BuildRow(int index)
        {
            int number = index + 1;
            int y = RowsTop + index * RowPitch;
            var row = new Row();
            row.Number = AddCell("Question " + number, TableLeft, y, NumberWidth, RowPitch, ContentAlignment.MiddleLeft);
            row.Level = AddCell(LevelAndTime(number), LevelLeft, y, LevelWidth, RowPitch, ContentAlignment.MiddleLeft);
            row.File = AddCell(string.Empty, FileLeft, y, FileWidth, RowPitch, ContentAlignment.MiddleLeft);
            row.Topic = AddCell(string.Empty, TopicLeft, y, TopicWidth, RowPitch, ContentAlignment.MiddleLeft);
            row.Status = AddCell(string.Empty, StatusLeft, y + StatusInset, StatusWidth, RowPitch - 2 * StatusInset, ContentAlignment.MiddleCenter);
            row.Browse = AddButton("Browse...", BrowseLeft, y + ButtonInset, BrowseWidth, RowPitch - 2 * ButtonInset, RowButtonPoints, delegate { BrowseFor(index); });
            row.Remove = AddButton("Remove", RemoveLeft, y + ButtonInset, RemoveWidth, RowPitch - 2 * ButtonInset, RowButtonPoints, delegate { RemoveFile(index); });
            row.Browse.TabIndex = FirstRowTabIndex + index * 2;
            row.Remove.TabIndex = FirstRowTabIndex + index * 2 + 1;
            row.Browse.AccessibleName = "Browse for the file of Question " + number;
            row.Remove.AccessibleName = "Remove the file of Question " + number;

            foreach (Label cell in new[] { row.Number, row.Level, row.File, row.Topic, row.Status })
            {
                cell.MouseDown += delegate(object sender, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        SelectRow(index);
                    }
                };
                WatchPointer(cell);
            }

            foreach (Button button in new[] { row.Browse, row.Remove })
            {
                button.UseCompatibleTextRendering = false;
                button.Enter += delegate { SelectRow(index); };
                WatchPointer(button);
            }

            return row;
        }

        private void BuildTools()
        {
            _moveUp = AddButton("Move Up", TableLeft, ToolsTop, ToolWidth, ToolsHeight, ToolPoints, delegate { MoveSelected(-1); });
            _moveDown = AddButton("Move Down", TableLeft + ToolWidth + 6, ToolsTop, ToolWidth, ToolsHeight, ToolPoints, delegate { MoveSelected(1); });
            _clearAll = AddButton("Clear All", TableRight - ToolWidth, ToolsTop, ToolWidth, ToolsHeight, ToolPoints, delegate { ClearAllClicked(); });
            _moveUp.TabIndex = FirstToolTabIndex;
            _moveDown.TabIndex = FirstToolTabIndex + 1;
            _clearAll.TabIndex = FirstToolTabIndex + 2;
            foreach (Button button in new[] { _moveUp, _moveDown, _clearAll })
            {
                button.UseCompatibleTextRendering = false;
            }

            _tips.SetToolTip(_moveUp, "Swap the selected question's file with the one above it. With the keyboard: Ctrl+Up on one of the question's buttons.");
            _tips.SetToolTip(_moveDown, "Swap the selected question's file with the one below it. With the keyboard: Ctrl+Down on one of the question's buttons.");
            _tips.SetToolTip(_clearAll, "Take every file off the list. The files themselves are not deleted.");

            int hintLeft = TableLeft + 2 * ToolWidth + 14;
            _moveHint = AddCell(string.Empty, hintLeft, ToolsTop, TableRight - ToolWidth - 8 - hintLeft, ToolsHeight, ContentAlignment.MiddleLeft);

            _remarks = AddCell(string.Empty, TableLeft, NotesTop, TableRight - TableLeft, 1, ContentAlignment.TopLeft);
            _remarks.Visible = false;
            _details = AddCell(string.Empty, TableLeft, NotesTop, TableRight - TableLeft, NotesBottom - NotesTop, ContentAlignment.TopLeft);

            // The tip of a cut remark (see TipWhenCut) is a text of several lines. The usual five
            // seconds are too short to read it; this is the longest time Windows allows.
            _tips.AutoPopDelay = short.MaxValue;
        }

        private void BuildSide()
        {
            _logo = AddPicture(null, SideLeft, LogoTop, SideWidth, LogoHeight);
            _title = AddCell(ProgramName, SideLeft, NameTop, SideWidth, NameHeight, ContentAlignment.MiddleCenter);

            _import = AddButton("Import Question Files...", SideLeft, ImportTop, SideWidth, ImportHeight, ImportPoints, delegate { ImportClicked(); });
            _import.UseCompatibleTextRendering = false;
            _import.TabIndex = ImportTabIndex;
            _tips.SetToolTip(_import, "Choose all fifteen question files at once. The files can also be dropped onto this window.");

            _playersCaption = AddCell(
                "Players' names (optional). Player 1 starts in the Hot Seat.",
                SideLeft,
                PlayersCaptionTop,
                SideWidth,
                PlayersCaptionHeight,
                ContentAlignment.BottomLeft);

            for (int i = 0; i < PlayerCount; i++)
            {
                int y = PlayersTop + i * PlayerPitch;
                _playerLabels.Add(AddCell("Player " + (i + 1), SideLeft, y, PlayerLabelWidth, PlayerBoxHeight, ContentAlignment.MiddleLeft));
                var box = new NameBox { MaxLength = NameLength, AccessibleName = "Name of Player " + (i + 1) };
                _names[i] = Surface.Place(box, SideLeft + PlayerLabelWidth + 2, y, SideWidth - PlayerLabelWidth - 2, PlayerBoxHeight, CellPoints);
                box.TabIndex = FirstNameTabIndex + i;
            }

            _readyLine = AddCell(string.Empty, SideLeft, ReadyTop, SideWidth, ReadyHeight, ContentAlignment.BottomCenter);

            _start = AddButton("Start The Show", SideLeft, StartTop, SideWidth, StartHeight, StartPoints, delegate { StartClicked(); });
            _start.UseCompatibleTextRendering = false;
            _start.TabIndex = StartTabIndex;
        }

        /// <summary>A label with a fixed size, as all texts of this page are: none is cut off without a sign.</summary>
        private Label AddCell(string text, int x, int y, int width, int height, ContentAlignment alignment)
        {
            Label cell = AddBox(text, x, y, width, height, CellPoints, alignment);
            cell.AutoEllipsis = true;
            cell.UseCompatibleTextRendering = false;
            return cell;
        }

        private void WatchPointer(Control control)
        {
            control.MouseEnter += delegate { TrackPointer(); };
            control.MouseLeave += delegate { TrackPointer(); };
        }

        // ================================================================== what the host does

        private void ImportClicked()
        {
            List<ImportReport> reports;
            string[] chosen = ChooseFiles(true, "Import Question Files", null, out reports);
            if (chosen != null && chosen.Length > 0)
            {
                ImportAlso(chosen, reports);
            }

            if (SayTogether(reports))
            {
                RefreshView();
            }
        }

        private void BrowseFor(int index)
        {
            SelectRow(index);
            List<ImportReport> reports;
            string[] chosen = ChooseFiles(false, "Choose the file for Question " + (index + 1), FolderFor(index), out reports);
            if (chosen == null || chosen.Length == 0 || string.IsNullOrWhiteSpace(chosen[0]))
            {
                if (SayTogether(reports))
                {
                    RefreshView();
                }

                return;
            }

            // The file goes to this question whatever its name says. The file the row already holds,
            // chosen once more (to read it again after a correction), keeps what was noted when it
            // came: it still stands one question higher than its name says, and the list still
            // counts from 0.
            QuestionFileResult before = _files[index];
            bool cameMeanwhile = CameWith(reports, index);
            _files[index] = QuestionFile.Load(chosen[0]);
            bool sameFile = before != null
                            && string.Equals(PathKey(before.SourcePath), PathKey(_files[index].SourcePath), StringComparison.OrdinalIgnoreCase);
            if (!sameFile)
            {
                _oneHigher[index] = false;
            }

            NoteCounting();
            if (reports.Count == 0)
            {
                ForgetImportRemarks();
            }
            else
            {
                // Files were handed to this window while the Open dialog stood in front of it (a second
                // start of the program does that). What was done with them is news and stays, as far
                // as it still holds beside the file that was chosen.
                var own = new ImportReport();
                own.Filled.Add(index);
                if (!sameFile && cameMeanwhile)
                {
                    own.Replaced.Add(new RowFile(index, before.SourcePath));
                }

                reports.Add(own);
                SayTogether(reports);
            }

            _selected = index;
            RefreshView();
        }

        private void RemoveFile(int index)
        {
            if (_files[index] != null)
            {
                _files[index] = null;
                ForgetImportRemarks();

                // Nothing is left of a list that counted from 0 once the last file that was taken one
                // higher is gone.
                _oneHigher[index] = false;
                NoteCounting();
            }

            _selected = index;
            RefreshView();
        }

        private void MoveSelected(int step)
        {
            MoveFile(_selected, _selected + step);
        }

        /// <summary>Swaps the files of two questions; the selection goes with the file that was moved.</summary>
        private void MoveFile(int from, int to)
        {
            if (from < 0 || from >= RowCount || to < 0 || to >= RowCount || from == to)
            {
                return;
            }

            QuestionFileResult moved = _files[from];
            _files[from] = _files[to];
            _files[to] = moved;
            bool higher = _oneHigher[from];
            _oneHigher[from] = _oneHigher[to];
            _oneHigher[to] = higher;
            ForgetImportRemarks();
            _selected = to;
            RefreshView();
        }

        private void ClearAllClicked()
        {
            int count = 0;
            for (int i = 0; i < RowCount; i++)
            {
                if (_files[i] != null)
                {
                    count++;
                }
            }

            if (count == 0 || _arrivedWhileAsked != null)
            {
                return;
            }

            string question = (count == 1 ? "Take the question file off the list?" : "Take all " + count + " question files off the list?")
                              + "\r\n\r\nThe files themselves are not deleted.";

            // The question is about the files of this moment. Others can arrive while it waits for
            // its answer (a second start of the program hands its files to this window): "Yes" is not
            // said of them. ImportFiles notes them here, batch by batch.
            var arrived = new List<List<string>>();
            _arrivedWhileAsked = arrived;
            var reports = new List<ImportReport>();
            _reports = reports;
            bool yes;
            try
            {
                yes = Ask(question);
            }
            finally
            {
                _arrivedWhileAsked = null;
                _reports = null;
            }

            if (!yes)
            {
                if (SayTogether(reports))
                {
                    RefreshView();
                }

                return;
            }

            // The list is cleared. What arrived meanwhile is then put into the empty list, batch by
            // batch, as if it had come after the answer: while the question waited the files were put
            // where the old list left room - or nowhere, where it left none - and one question
            // higher when the old list counted from 0.
            for (int i = 0; i < RowCount; i++)
            {
                _files[i] = null;
                _oneHigher[i] = false;
            }

            _listCountsFromZero = false;
            ForgetImportRemarks();
            _selected = -1;
            RefreshView();

            // Each import overwrites what the one before said, and the host has seen none of it.
            reports.Clear();
            foreach (List<string> batch in arrived)
            {
                ImportAlso(batch, reports);
            }

            if (SayTogether(reports))
            {
                RefreshView();
            }
        }

        private void StartClicked()
        {
            if (!IsReady)
            {
                RefreshView();
                return;
            }

            // A double click must not start two shows. What counts is when the second press was made,
            // not when the window gets round to it (reading fifteen files takes a moment).
            if (_sinceStart.IsRunning)
            {
                if (_sinceStart.ElapsedMilliseconds >= Presses.LongestWaitMilliseconds)
                {
                    _sinceStart.Reset();
                }
                else if (Presses.Between(_startedAt, Presses.MadeAt()) < SecondPressGuardMilliseconds)
                {
                    return;
                }
            }

            _sinceStart.Restart();
            _startedAt = Environment.TickCount;

            // A file may have been corrected since it was imported: the show uses the files as they are now.
            IList<int> spoiled = ReadFilesAgain();

            // Reading takes a moment. A press made meanwhile was made before the host could see what
            // the first one did: the time counts from here (as in HostPage.Advance).
            _startedAt = Environment.TickCount;
            if (spoiled.Count > 0)
            {
                _importSummary = "The show was not started: the file of " + QuestionList(spoiled)
                                 + (spoiled.Count == 1 ? " was" : " were")
                                 + " changed after it was imported and can no longer be used. Select the row to see what is wrong.";
                _importNote = string.Empty;
                _importReplaced = string.Empty;
                _selected = spoiled[0] - 1;
                RefreshView();
                return;
            }

            // The table shows what the show is played with: a topic that was corrected since the import
            // must not still read the old way when the host comes back to this page.
            RefreshView();

            // A file that is gone is played as it was imported, and the same question twice does not
            // stop a show either - but the host is asked first, once, about all of it.
            string question = StartQuestion();
            if (question != null && !StartConfirmed(question))
            {
                return;
            }

            EventHandler handler = StartRequested;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Asks the question of <see cref="StartQuestion"/>; true when the show is to start. Files can be
        /// handed to this window while the question waits (a second start of the program does that):
        /// the "Yes" was not said of them, so the show is not started then and the page says why.
        /// </summary>
        private bool StartConfirmed(string question)
        {
            var meanwhile = new List<ImportReport>();
            _reports = meanwhile;
            bool yes;
            try
            {
                yes = Ask(question, "Start The Show");
            }
            finally
            {
                _reports = null;
            }

            if (meanwhile.Count > 0)
            {
                SayTogether(meanwhile);
                _importSummary = "The show was not started: question files arrived while the question was open. "
                                 + "Check the list, then click Start The Show again. " + _importSummary;
                RefreshView();
                return false;
            }

            if (!yes)
            {
                RefreshView();
            }

            return yes && IsReady;
        }

        private void SelectRow(int index)
        {
            if (index < 0 || index >= RowCount)
            {
                index = -1;
            }

            if (_selected != index)
            {
                _selected = index;
                RefreshView();
            }
        }

        private void ForgetImportRemarks()
        {
            _importSummary = string.Empty;
            _importNote = string.Empty;
            _importReplaced = string.Empty;
        }

        /// <summary>
        /// The folder in which the Open dialog of a row starts: that of the row's own file or, when the
        /// row is empty, that of the nearest question that has a file. Null when no file is known.
        /// </summary>
        internal string FolderFor(int index)
        {
            for (int distance = 0; distance < RowCount; distance++)
            {
                foreach (int row in new[] { index - distance, index + distance })
                {
                    if (row < 0 || row >= RowCount || _files[row] == null || string.IsNullOrWhiteSpace(_files[row].SourcePath))
                    {
                        continue;
                    }

                    try
                    {
                        string folder = Path.GetDirectoryName(Path.GetFullPath(_files[row].SourcePath));
                        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                        {
                            return folder;
                        }
                    }
                    catch (Exception ex) when (IsFileTrouble(ex))
                    {
                        // A path that cannot be understood names no folder.
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Shows the Open dialog. Files can be handed to this window while the dialog stands in front of it
        /// (a second start of the program does that): <paramref name="meanwhile"/> is given the reports of
        /// those imports, which the host has not seen.
        /// </summary>
        private string[] ChooseFiles(bool several, string title, string folder, out List<ImportReport> meanwhile)
        {
            meanwhile = new List<ImportReport>();
            _reports = meanwhile;
            try
            {
                string[] chosen = PickFiles(several, title, folder);
                if (meanwhile.Count > 0 && _importSummary != meanwhile[meanwhile.Count - 1].Summary)
                {
                    // The dialog failed, and the page says so instead of what it said of the last import.
                    // That is news like theirs and is told together with them, after them.
                    KeepReport(new ImportReport());
                }

                return chosen;
            }
            finally
            {
                _reports = null;

                // The Open dialog stood in front of the page. The click or the key that closed it, made
                // twice, must not press what lies behind it: a Remove button, "Start The Show".
                OnStepDone();
            }
        }

        private string[] PickFiles(bool several, string title, string folder)
        {
            Func<bool, string, string[]> picker = FilePicker;
            if (picker != null)
            {
                return picker(several, title);
            }

            OpenFileDialog dialog;
            if (several)
            {
                dialog = _importDialog ?? (_importDialog = NewFileDialog(true));
            }
            else
            {
                dialog = _browseDialog ?? (_browseDialog = NewFileDialog(false));
            }

            dialog.Title = title;
            dialog.FileName = string.Empty;

            // Without a folder of its own the dialog opens where it was last used.
            dialog.InitialDirectory = folder ?? string.Empty;
            try
            {
                return dialog.ShowDialog(FindForm()) == DialogResult.OK ? dialog.FileNames : null;
            }
            catch (InvalidOperationException ex)
            {
                _importSummary = "The files could not be chosen: " + ex.Message;
                _importNote = string.Empty;
                _importReplaced = string.Empty;
                RefreshView();
                return null;
            }
        }

        private static OpenFileDialog NewFileDialog(bool several)
        {
            return new OpenFileDialog
            {
                Filter = FileFilter,
                Multiselect = several,
                CheckFileExists = true,
                CheckPathExists = true,
                RestoreDirectory = true
            };
        }

        private bool Ask(string question)
        {
            return Ask(question, "Clear All");
        }

        /// <param name="question">The question, to be answered with Yes or No; "No" is the button under Enter and Space.</param>
        /// <param name="title">The title of the message box.</param>
        private bool Ask(string question, string title)
        {
            Func<string, bool> confirm = Confirm;
            bool yes = confirm != null
                ? confirm(question)
                : MessageBox.Show(
                      FindForm(),
                      question,
                      title,
                      MessageBoxButtons.YesNo,
                      MessageBoxIcon.Question,
                      MessageBoxDefaultButton.Button2) == DialogResult.Yes;

            // The click that answered, made twice, must not press the button of a row that happens
            // to lie under the place where the question stood (a Remove button, for one).
            OnStepDone();
            return yes;
        }

        // ================================================================== keyboard and mouse

        /// <summary>
        /// Enter in a name box goes on to the next box. On a row's buttons, Up and Down go to the row above
        /// or below, and Ctrl+Up and Ctrl+Down move that row's file up or down. An Enter key that is held
        /// down presses a button once.
        /// </summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Windows repeats a key that is held down. On a button every repeat would be another click,
            // and when the click moves the focus (Remove hands it to Browse...) the repeats would press
            // the button that took it over. So the repeats of Enter are dropped while a button has the focus.
            if ((keyData & Keys.KeyCode) == Keys.Enter && IsRepeat(msg) && AButtonHasFocus())
            {
                return true;
            }

            return HandleKey(keyData) || base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>Puts the logo on the page if it was read before the page had its window.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            TakeLogo();
        }

        /// <summary>The pointer is no longer on a row once the page is hidden.</summary>
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible)
            {
                SetHover(-1);
            }
        }

        /// <summary>True for the repeats Windows sends while a key is held down (bit 30 of the key message).</summary>
        private static bool IsRepeat(Message msg)
        {
            const int KeyDown = 0x0100;
            const int SystemKeyDown = 0x0104;
            const long WasDownBefore = 0x40000000L;
            return (msg.Msg == KeyDown || msg.Msg == SystemKeyDown) && (msg.LParam.ToInt64() & WasDownBefore) != 0;
        }

        private bool AButtonHasFocus()
        {
            foreach (Control control in Surface.Controls)
            {
                if (control is Button && control.Focused)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The box for a player's name. A name has 24 characters at most. A character over that is not
        /// taken - here, without a sound: left to the box, Windows would answer it with its warning
        /// tone, as it does the Escape key and the other keys that have no use in such a box. The
        /// check is made where a character reaches the box (the message "character"), not where a key
        /// is pressed: an input method hands over several characters at once, and the two halves of
        /// a character outside the basic plane one behind the other, and each of them is then
        /// checked against what the box really holds. (A longer text that is pasted is cut to what
        /// fits.)
        /// </summary>
        private sealed class NameBox : TextBox
        {
            private const int CharacterMessage = 0x0102;
            private const char BackspaceKey = '\b';
            private const char SelectAllKeys = '\u0001';
            private const char CopyKeys = '\u0003';
            private const char PasteKeys = '\u0016';
            private const char CutKeys = '\u0018';
            private const char UndoKeys = '\u001A';

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == CharacterMessage && !Takes(unchecked((char)m.WParam.ToInt64())))
                {
                    return;
                }

                base.WndProc(ref m);
            }

            /// <summary>True for a character that is handed on to the box.</summary>
            internal bool Takes(char typed)
            {
                if (char.IsControl(typed))
                {
                    // Backspace, and what Ctrl with A, C, V, X and Z arrives as: the box acts on those
                    // (select all, copy, paste, cut, undo). The others - Escape, the line feed of
                    // Ctrl+Enter, the "delete" sign of Ctrl+Backspace, which the box would put into the
                    // name - have no use here.
                    return typed == BackspaceKey || typed == SelectAllKeys || typed == CopyKeys || typed == PasteKeys
                           || typed == CutKeys || typed == UndoKeys;
                }

                if (char.IsLowSurrogate(typed))
                {
                    // The second half of a character outside the basic plane: taken only behind its first half.
                    int caret = SelectionStart;
                    string text = Text;
                    if (caret <= 0 || caret > text.Length || !char.IsHighSurrogate(text[caret - 1]))
                    {
                        return false;
                    }
                }

                // Such a character arrives as two halves and needs room for both.
                int room = MaxLength - (TextLength - SelectionLength);
                return room >= (char.IsHighSurrogate(typed) ? 2 : 1);
            }
        }

        private bool HandleKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            Keys modifiers = keyData & Keys.Modifiers;

            if (key == Keys.Enter && modifiers == Keys.None)
            {
                for (int i = 0; i < PlayerCount; i++)
                {
                    if (_names[i].Focused)
                    {
                        if (i + 1 < PlayerCount)
                        {
                            _names[i + 1].Focus();
                        }
                        else if (_start.Enabled)
                        {
                            _start.Focus();
                        }

                        return true;
                    }
                }

                return false;
            }

            if ((key != Keys.Up && key != Keys.Down) || (modifiers != Keys.None && modifiers != Keys.Control))
            {
                return false;
            }

            int row;
            bool onRemove;
            if (!FocusedRowButton(out row, out onRemove))
            {
                return false;
            }

            int to = row + (key == Keys.Up ? -1 : 1);
            if (to >= 0 && to < RowCount)
            {
                if (modifiers == Keys.Control)
                {
                    MoveFile(row, to);
                }

                FocusRowButton(to, onRemove);
            }

            return true;
        }

        private bool FocusedRowButton(out int row, out bool onRemove)
        {
            for (int i = 0; i < RowCount; i++)
            {
                if (_rows[i].Browse.Focused || _rows[i].Remove.Focused)
                {
                    row = i;
                    onRemove = _rows[i].Remove.Focused;
                    return true;
                }
            }

            row = -1;
            onRemove = false;
            return false;
        }

        private void FocusRowButton(int row, bool onRemove)
        {
            Button button = onRemove && _rows[row].Remove.Enabled ? _rows[row].Remove : _rows[row].Browse;
            button.Focus();
        }

        /// <summary>The row of the table at a point of the design surface, or -1.</summary>
        private static int RowAt(Point design)
        {
            if (design.X < TableLeft || design.X >= TableRight || design.Y < RowsTop || design.Y >= RowsTop + RowCount * RowPitch)
            {
                return -1;
            }

            return (design.Y - RowsTop) / RowPitch;
        }

        /// <summary>Works out which row the mouse pointer is on; that row is described in the details.</summary>
        private void TrackPointer()
        {
            if (IsDisposed || !Surface.IsHandleCreated)
            {
                return;
            }

            Point pointer = Surface.PointToClient(MousePosition);
            SetHover(Surface.ClientRectangle.Contains(pointer) ? RowAt(Surface.ToDesign(pointer)) : -1);
        }

        private void SetHover(int row)
        {
            if (_hover != row)
            {
                _hover = row;
                ShowDetails();
            }
        }

        // ================================================================== bringing the page up to date

        private void OnFactorChanged(object sender, EventArgs e)
        {
            // Every control has a new size: fit every text again.
            _fits.Clear();
            _notesKey = null;
            ShowLogo();
            FitFixedTexts();
            RefreshView();
        }

        /// <summary>
        /// A display was added, taken away or changed. The windows can now be larger or smaller than
        /// before, and with them the letters of the host's pages: which texts are very long for those
        /// pages is found again.
        /// </summary>
        internal void DisplaysChanged()
        {
            RefreshView();
        }

        /// <summary>Shows the list of files, the buttons and the notes as they are now.</summary>
        private void RefreshView()
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            if (_refreshing)
            {
                _refreshAgain = true;
                return;
            }

            _refreshing = true;
            try
            {
                do
                {
                    _refreshAgain = false;
                    TakeStock();
                    for (int i = 0; i < RowCount; i++)
                    {
                        RefreshRow(i);
                    }

                    Enable(_moveUp, _selected > 0);
                    Enable(_moveDown, _selected >= 0 && _selected < RowCount - 1);
                    Enable(_clearAll, _missing.Count < RowCount);
                    Enable(_start, _readyCount == RowCount);

                    string hint = _selected >= 0
                        ? "Question " + (_selected + 1) + " is selected: Move Up and Move Down swap its file with the one above or below."
                        : "Click a question to select it. Its file can then be moved up or down.";
                    FitCell(_moveHint, hint, HeaderPoints, MinCellPoints, CellKind.OneLine);
                    FitBlock(_readyLine, ReadyLine(), NotePoints, MinNotePoints);

                    LayoutNotes();
                    _overviewIsOld = true;
                    ShowDetails();
                }
                while (_refreshAgain);
            }
            finally
            {
                _refreshing = false;
            }
        }

        /// <summary>Counts what is ready, what is missing and what needs a look, and finds files used twice.</summary>
        private void TakeStock()
        {
            _shared = FindSharedFiles();
            _sameText = FindSameQuestions();
            _problemRows.Clear();
            _checkRows.Clear();
            _missing.Clear();
            _readyCount = 0;
            _anyShared = false;
            _anySameText = false;
            for (int i = 0; i < RowCount; i++)
            {
                QuestionFileResult file = _files[i];
                _anyShared |= _shared[i] != null;
                _anySameText |= _sameText[i] != null;
                if (file == null)
                {
                    _missing.Add(i + 1);
                }
                else if (!file.IsValid)
                {
                    _problemRows.Add(i);
                }
                else
                {
                    _readyCount++;
                    if (WarningsOf(file).Count > 0)
                    {
                        _checkRows.Add(i);
                    }
                }
            }
        }

        private void RefreshRow(int index)
        {
            Row row = _rows[index];
            QuestionFileResult file = _files[index];

            string name = file == null ? string.Empty : FileNameOf(file.SourcePath);
            string topic = string.Empty;
            string status;
            Swatch swatch;
            if (file == null)
            {
                status = "No file yet";
                swatch = Palette.Plain;
            }
            else if (!file.IsValid)
            {
                status = ShortProblem(file);
                swatch = Palette.Of(AnswerMark.Incorrect);
            }
            else
            {
                topic = TopicOf(file);
                bool check = WarningsOf(file).Count > 0 || _shared[index] != null || _sameText[index] != null;
                status = check ? "Ready - check" : "Ready";
                swatch = check ? Palette.Of(ClockColor.Yellow) : Palette.Of(AnswerMark.Correct);
            }

            FitCell(row.File, name, CellPoints, MinCellPoints, CellKind.FileName);
            bool topicShortened = FitCell(row.Topic, topic, CellPoints, MinCellPoints, CellKind.Topic);
            FitCell(row.Status, status, _statusPoints, MinCellPoints, CellKind.OneLine);
            Colorize(row.Status, swatch);

            bool selected = index == _selected;
            Color back = selected ? SystemColors.Highlight : Palette.Surface;
            Color fore = selected ? SystemColors.HighlightText : Palette.Text;
            Tint(row.Number, back, fore);
            Tint(row.Level, back, fore);
            Tint(row.File, back, fore);
            Tint(row.Topic, back, fore);

            // The whole path and a topic that had to be shortened can be read by pointing at them.
            SetTip(row.File, file == null ? string.Empty : file.SourcePath);
            SetTip(row.Topic, topicShortened ? topic : string.Empty);

            Enable(row.Remove, file != null);
        }

        private void SetTip(Control control, string text)
        {
            text = text ?? string.Empty;
            string known;
            if (_tipTexts.TryGetValue(control, out known) && string.Equals(known, text, StringComparison.Ordinal))
            {
                return;
            }

            _tipTexts[control] = text;
            _tips.SetToolTip(control, text.Length == 0 ? null : TipLines(text));
        }

        /// <summary>
        /// The room in a line of a tip (see <see cref="TipLines"/>): a Japanese or Chinese character
        /// takes two places of it, any other character one.
        /// </summary>
        internal const int TipLineRoom = 120;

        /// <summary>
        /// A text for a tip, with a line break wherever a line is full - behind a blank or a backslash
        /// if the second half of the line has one, and never inside a character that is made of several
        /// signs (only a single such character can make a line longer than the room). Nothing else of the
        /// text is changed. Windows breaks
        /// the lines of a tip itself only when the tip is as wide as the screen, and it takes very long
        /// over that when the text is Japanese or Chinese: a second for 250 characters, most of a
        /// minute for 1,000, with the window standing still meanwhile.
        /// </summary>
        internal static string TipLines(string text)
        {
            var lines = new StringBuilder(text.Length + 16);
            int start = 0;
            while (start < text.Length)
            {
                int room = TipLineRoom;
                int end = start;
                int after = -1;
                while (end < text.Length)
                {
                    int places = text[end] >= '\u2E80' ? 2 : 1;
                    if (places > room)
                    {
                        break;
                    }

                    room -= places;
                    end++;
                    char last = text[end - 1];
                    if (room * 2 <= TipLineRoom && (last == ' ' || last == '\\' || last == '/') && TextCut.Before(text, end) == end)
                    {
                        after = end;
                    }
                }

                if (end < text.Length)
                {
                    if (after > start)
                    {
                        end = after;
                    }
                    else
                    {
                        // Not inside a character. One that is longer than a whole line is taken whole.
                        int before = TextCut.Before(text, end);
                        end = before > start ? before : TextCut.After(text, end);
                    }
                }

                if (start > 0)
                {
                    lines.Append("\r\n");
                }

                lines.Append(text, start, end - start);
                start = end;
            }

            return lines.ToString();
        }

        /// <summary>
        /// Enables or disables a button. A button that has the keyboard focus hands it on first (see
        /// <see cref="FocusAfter"/>): left to itself, Windows gives the focus to the next button in the
        /// Tab order, which for a row's "Remove" is in the next row and would select that row.
        /// </summary>
        private void Enable(Control control, bool enabled)
        {
            bool known;
            if (_enabled.TryGetValue(control, out known) && known == enabled)
            {
                return;
            }

            if (!enabled && control.Focused)
            {
                Control next = FocusAfter(control);
                if (next.CanFocus)
                {
                    next.Focus();
                }
            }

            _enabled[control] = enabled;
            control.Enabled = enabled;
        }

        /// <summary>
        /// Where the keyboard focus goes when a button is disabled while it has it: from a row's "Remove"
        /// to the "Browse..." of the same row, from one of the two move buttons to the other, and from
        /// anything else to the import button.
        /// </summary>
        private Control FocusAfter(Control control)
        {
            for (int i = 0; i < RowCount; i++)
            {
                if (control == _rows[i].Remove)
                {
                    return _rows[i].Browse;
                }
            }

            if (control == _moveUp && _moveDown.Enabled)
            {
                return _moveDown;
            }

            if (control == _moveDown && _moveUp.Enabled)
            {
                return _moveUp;
            }

            return _import;
        }

        private static void Tint(Control control, Color back, Color fore)
        {
            if (control.BackColor != back)
            {
                control.BackColor = back;
            }

            if (control.ForeColor != fore)
            {
                control.ForeColor = fore;
            }
        }

        /// <summary>
        /// The remarks that were measured last, with their width, the most room they may take and the
        /// scale, and what was found: the size of their letters and the height they need. They are
        /// laid out whenever a row is clicked, and Windows takes long over a long Japanese text.
        /// </summary>
        private string _notesMeasured;
        private float _notesPoints;
        private int _notesNeeded;

        /// <summary>
        /// Gives the remarks (what the last import did, files used twice) the room they need at the top of
        /// the notes area and the details line the rest.
        /// </summary>
        private void LayoutNotes()
        {
            string remarks = Remarks();
            int room = NotesBottom - NotesTop;
            int width = TableRight - TableLeft;
            int share = room * 2 / 5;
            int height = 0;
            float points = NotePoints;
            if (remarks.Length > 0)
            {
                int deviceWidth = Math.Max(1, Surface.ToDevice(width));
                int deviceLimit = Math.Max(1, Surface.ToDevice(share));
                string measured = deviceWidth + "|" + deviceLimit + "|" + Surface.Factor.ToString("R") + "|" + remarks;
                if (!string.Equals(measured, _notesMeasured, StringComparison.Ordinal))
                {
                    int needed = BlockHeight(remarks, points, deviceWidth);
                    float low = Readable(MinNotePoints, NotePoints);
                    while (needed > deviceLimit && points > low)
                    {
                        points -= 0.5f;
                        needed = BlockHeight(remarks, points, deviceWidth);
                    }

                    _notesMeasured = measured;
                    _notesPoints = points;
                    _notesNeeded = needed;
                }

                points = _notesPoints;
                height = Math.Min(share, (int)Math.Ceiling(_notesNeeded / Surface.Factor) + 2);
                height = Math.Max(1, height);
            }

            string key = height + "|" + points;
            if (!string.Equals(key, _notesKey, StringComparison.Ordinal))
            {
                _notesKey = key;
                if (height > 0)
                {
                    Surface.Place(_remarks, TableLeft, NotesTop, width, height, points);
                    Surface.Place(_details, TableLeft, NotesTop + height + NotesGap, width, room - height - NotesGap);
                }
                else
                {
                    Surface.Place(_details, TableLeft, NotesTop, width, room);
                }
            }

            SetText(_remarks, remarks);
            bool show = height > 0;
            if (_remarksShown != show)
            {
                _remarksShown = show;
                _remarks.Visible = show;
            }

            TipWhenCut(_remarks);
        }

        /// <summary>True when the page was brought up to date since the overview was last worked out or found unchanged.</summary>
        private bool _overviewIsOld = true;

        /// <summary>Shows the row under the pointer, else the selected row, else all that needs attention.</summary>
        private void ShowDetails()
        {
            int row = _hover >= 0 ? _hover : _selected;
            if (row < 0 && _overviewIsOld)
            {
                _overview = DescribeAll();
                _overviewIsOld = false;
            }

            FitBlock(_details, row >= 0 ? DescribeRow(row) : _overview, NotePoints, MinNotePoints);
            TipWhenCut(_details);
        }

        /// <summary>
        /// Gives a label of the notes its whole text as a tip when it shows only the beginning, and no
        /// tip otherwise. Left to itself the label would show the whole text as a tip of its own, on
        /// one unbroken line, which takes Windows seconds when the text is Japanese (see
        /// <see cref="TipLines"/>). It does so only while no other tip was ever set for it, and only
        /// when it finds its text cut; so the label itself is asked here, in the way it asks when it
        /// draws. Each line of the text is broken on its own, so that the lines it has stay.
        /// </summary>
        private void TipWhenCut(Label label)
        {
            Size room = label.ClientSize;
            Size needed = label.Text.Length == 0 ? Size.Empty : label.GetPreferredSize(room);
            string text = needed.Width > room.Width || needed.Height > room.Height ? label.Text : string.Empty;
            string known;
            if (_tipTexts.TryGetValue(label, out known) && string.Equals(known, text, StringComparison.Ordinal))
            {
                return;
            }

            _tipTexts[label] = text;
            _tips.SetToolTip(label, text.Length == 0 ? null : string.Join("\r\n", text.Split(LineBreak, StringSplitOptions.None).Select(TipLines)));
        }

        private static readonly string[] LineBreak = { "\r\n" };

        // ================================================================== the words on the page

        private static string LevelAndTime(int question)
        {
            return "Level " + GameEngine.LevelOfQuestion(question) + " - " + GameEngine.TimeLimitForQuestion(question) + " seconds";
        }

        /// <summary>"Question 4", "Questions 4 and 9", "Questions 4, 9 and 12 to 15".</summary>
        private static string QuestionList(IList<int> numbers)
        {
            return HostNotices.QuestionList(numbers);
        }

        /// <summary>The line beside "Start The Show": how many files are ready and which are still needed.</summary>
        private string ReadyLine()
        {
            if (_readyCount == RowCount)
            {
                return "All " + RowCount + " question files are ready.";
            }

            var needed = new List<int>();
            for (int i = 0; i < RowCount; i++)
            {
                if (_files[i] == null || !_files[i].IsValid)
                {
                    needed.Add(i + 1);
                }
            }

            return _readyCount + " of " + RowCount + " question files are ready. Still needed: " + QuestionList(needed) + ".";
        }

        /// <summary>
        /// What the last import did - how many files, then what it did with files it moved or left
        /// out, then which files were replaced - and a warning when one file is used for two
        /// questions or two files hold the same question. The most telling comes first: the label shows the beginning, with three dots
        /// (and the whole text when the pointer rests on it), where its room is too short.
        /// </summary>
        private string Remarks()
        {
            var text = new StringBuilder();
            text.Append(_importSummary);
            foreach (string part in new[] { _importNote, _importReplaced })
            {
                if (part.Length > 0)
                {
                    if (text.Length > 0)
                    {
                        text.Append(' ');
                    }

                    text.Append(part);
                }
            }

            bool first = true;
            for (int i = 0; i < RowCount; i++)
            {
                List<int> others = _shared[i];
                if (others == null || others[0] < i + 1)
                {
                    continue;
                }

                var all = new List<int> { i + 1 };
                all.AddRange(others);
                if (first)
                {
                    if (text.Length > 0)
                    {
                        text.Append("\r\n");
                    }

                    text.Append("Warning: the same file is used for ");
                }
                else
                {
                    text.Append(", and for ");
                }

                text.Append(QuestionList(all)).Append(" (").Append(QuestionImport.ShownName(_files[i].SourcePath)).Append(')');
                first = false;
            }

            if (!first)
            {
                text.Append(". Each question needs a file of its own.");
            }

            // The same question in two files: the audience would be asked it twice.
            // (Not said of rows that hold one and the same file: the warning above is about those.)
            foreach (IList<int> all in _sameGroups ?? new List<IList<int>>())
            {
                if (!all.Any(number => _sameText[number - 1] != null))
                {
                    continue;
                }

                if (text.Length > 0)
                {
                    text.Append("\r\n");
                }

                text.Append("Warning: ").Append(QuestionList(all)).Append(" are the same question, in different files (")
                    .Append(string.Join(", ", all.Select(number => QuestionImport.ShownName(_files[number - 1].SourcePath)).Distinct(StringComparer.Ordinal)))
                    .Append(").");
            }

            return text.ToString();
        }

        /// <summary>Everything about one question's file: its name, its topic and all that is wrong with it.</summary>
        private string DescribeRow(int index)
        {
            int number = index + 1;
            QuestionFileResult file = _files[index];
            var text = new StringBuilder();
            text.Append("Question ").Append(number).Append(" (").Append(LevelAndTime(number)).Append("): ");
            if (file == null)
            {
                text.Append("no file yet.\r\nClick Browse... in this row to choose its file, or Import Question Files... to choose all fifteen at once.");
                return text.ToString();
            }

            List<int> others = _shared[index];
            List<int> same = _sameText[index];
            if (!file.IsValid)
            {
                text.Append("this file cannot be used.");
            }
            else if (WarningsOf(file).Count > 0 || others != null || same != null)
            {
                text.Append("ready, but please check.");
            }
            else
            {
                text.Append("ready.");
            }

            text.Append("\r\nFile: ").Append(QuestionImport.ShownName(file.SourcePath));
            if (file.IsValid)
            {
                text.Append("\r\nTopic: ").Append(TopicForDetails(TopicOf(file)));
            }

            var findings = new List<string>();
            findings.AddRange(file.Errors);
            findings.AddRange(WarningsOf(file));
            if (others != null)
            {
                findings.Add("The same file is also used for " + QuestionList(others) + ".");
            }

            if (same != null)
            {
                findings.Add("This is the same question as " + QuestionList(same)
                             + ": the same question text and the same four choices, in another file.");
            }

            if (findings.Count > 0)
            {
                text.Append("\r\n").Append(string.Join(" ", findings));
            }

            if (!file.IsValid)
            {
                text.Append("\r\nCorrect the file, then choose it again with Browse... in this row.");
            }

            return text.ToString();
        }

        /// <summary>
        /// What the overview was last worked out for: the size of the details line, the scale and the
        /// overview with every file in it, which holds all that is known of the files. Null when it
        /// was not measured.
        /// </summary>
        private string _overviewKey;

        /// <summary>
        /// What needs attention on the whole list, with as many files described in full as the details
        /// line has room for.
        /// </summary>
        private string DescribeAll()
        {
            int entries = _problemRows.Count + _checkRows.Count;
            string text = Overview(entries);
            if (entries == 0)
            {
                _overviewKey = null;
                return text;
            }

            int width = Math.Max(1, _details.ClientSize.Width);
            int height = _details.ClientSize.Height;
            float low = Readable(MinNotePoints, NotePoints);
            string key = width + "x" + height + "|" + Surface.Factor.ToString("R") + "|" + text;
            if (string.Equals(key, _overviewKey, StringComparison.Ordinal))
            {
                return _overview;
            }

            // A line break of the text begins a new line whatever stands before it, so the height of
            // the whole is the sum of the heights of its paragraphs, and each needs to be measured
            // only once. The first paragraphs - the sentence about the whole list and one for each
            // file described - stand in every longer overview as well: once they alone are too high,
            // no longer one fits. Until then every length is tried: in a narrow box one file more can
            // take fewer lines, where the sentence about the others takes more room than a file.
            var heights = new Dictionary<string, int>(StringComparer.Ordinal);
            string most = null;
            for (int described = 0; described <= entries; described++)
            {
                string overview = described == entries ? text : Overview(described);
                string[] paragraphs = overview.Split(LineBreak, StringSplitOptions.None);
                int needed = 0;
                int i = 0;
                while (i < paragraphs.Length && needed <= height)
                {
                    int paragraph;
                    if (!heights.TryGetValue(paragraphs[i], out paragraph))
                    {
                        paragraph = BlockHeight(paragraphs[i], low, width);
                        heights.Add(paragraphs[i], paragraph);
                    }

                    needed += paragraph;
                    i++;
                }

                if (most == null || needed <= height)
                {
                    most = overview;
                }

                if (needed > height && i <= described + 1)
                {
                    break;
                }
            }

            _overviewKey = key;
            return most;
        }

        private string Overview(int entries)
        {
            if (_missing.Count == RowCount)
            {
                return "No question files yet. Click Import Question Files... and choose all fifteen files at once, or drop the files onto this window. "
                       + "Browse... in a row chooses the file for that one question.\r\n"
                       + "A question file is a plain text file with nine lines: line 1 the topic, lines 2 to 4 the question, "
                       + "lines 5 to 8 the choices A to D, line 9 the correct answer (its text or its letter).";
            }

            var text = new StringBuilder();
            if (_readyCount == RowCount)
            {
                text.Append("All ").Append(RowCount).Append(" question files are ready.");
            }
            else
            {
                text.Append(_readyCount).Append(" of ").Append(RowCount).Append(" question files are ready.");
            }

            if (_missing.Count > 0)
            {
                text.Append(' ').Append(QuestionList(_missing)).Append(_missing.Count == 1 ? " has no file yet." : " have no file yet.");
            }

            if (_problemRows.Count > 0)
            {
                text.Append(_problemRows.Count == 1 ? " 1 file cannot be used:" : " " + _problemRows.Count + " files cannot be used:");
            }

            int shown = Math.Min(entries, _problemRows.Count);
            for (int k = 0; k < shown; k++)
            {
                QuestionFileResult file = _files[_problemRows[k]];
                text.Append("\r\nQuestion ").Append(_problemRows[k] + 1).Append(" (").Append(QuestionImport.ShownName(file.SourcePath)).Append("): ");
                text.Append(string.Join(" ", file.Errors));
            }

            if (shown < _problemRows.Count)
            {
                text.Append("\r\n");
                if (shown > 0)
                {
                    text.Append("And ").Append(_problemRows.Count - shown).Append(" more. ");
                }

                text.Append("Click a question to see what is wrong with its file.");
            }

            int checksShown = Math.Min(entries - shown, _checkRows.Count);
            for (int k = 0; k < checksShown; k++)
            {
                QuestionFileResult file = _files[_checkRows[k]];
                text.Append("\r\nPlease check Question ").Append(_checkRows[k] + 1).Append(" (").Append(QuestionImport.ShownName(file.SourcePath)).Append("): ");
                text.Append(string.Join(" ", WarningsOf(file)));
            }

            if (checksShown < _checkRows.Count)
            {
                int rest = _checkRows.Count - checksShown;
                text.Append("\r\n").Append(rest == 1 ? "1 file" : rest + " files");
                text.Append(checksShown > 0 ? " more" : string.Empty);
                text.Append(rest == 1 ? " is marked \"Ready - check\": click it to see why." : " are marked \"Ready - check\": click one to see why.");
            }

            if (_readyCount == RowCount && _checkRows.Count == 0 && !_anyShared && !_anySameText)
            {
                text.Append(" Type the players' names if you like, then click Start The Show.");
            }

            return text.ToString();
        }

        /// <summary>
        /// A few words for the status column. <see cref="QuestionFileResult"/> only carries whole sentences,
        /// so the words are chosen from the wording of the first one; a sentence that is not recognised
        /// gives "Cannot be used", and the details line always shows the sentences themselves.
        /// </summary>
        private static string ShortProblem(QuestionFileResult file)
        {
            IReadOnlyList<QuestionFileProblem> problems = file.Problems;
            if (problems == null || problems.Count == 0)
            {
                return "Cannot be used";
            }

            if (problems.Count > 1)
            {
                return problems.Count + " problems";
            }

            switch (problems[0])
            {
                case QuestionFileProblem.NotFound:
                    return "File not found";
                case QuestionFileProblem.TooLarge:
                    return "File too large";
                case QuestionFileProblem.Unreadable:
                    return "Cannot be read";
                case QuestionFileProblem.NotPlainText:
                    return "Not a text file";
                case QuestionFileProblem.Empty:
                    return "File is empty";
                case QuestionFileProblem.TooFewLines:
                    return "Too few lines";
                case QuestionFileProblem.NoQuestionText:
                    return "No question text";
                case QuestionFileProblem.ChoiceABlank:
                    return "Choice A is blank";
                case QuestionFileProblem.ChoiceBBlank:
                    return "Choice B is blank";
                case QuestionFileProblem.ChoiceCBlank:
                    return "Choice C is blank";
                case QuestionFileProblem.ChoiceDBlank:
                    return "Choice D is blank";
                case QuestionFileProblem.NoAnswer:
                    return "No answer given";
                case QuestionFileProblem.AnswerUnclear:
                    return "Answer is unclear";
                case QuestionFileProblem.AnswerNotAChoice:
                    return "Answer not a choice";
                case QuestionFileProblem.LineTooLong:
                    return "Line too long";
                default:
                    return "Cannot be used";
            }
        }

        /// <summary>What the host is told about a file with a character that cannot be shown here.</summary>
        private const string NoFontWarning =
            "The file has a character this computer has no font for (an unusual sign or a very new emoji). "
            + "The Player Screen shows an empty box in its place.";

        /// <summary>What the host is told about a file whose texts could not be measured.</summary>
        private const string NotMeasuredWarning =
            "This computer could not work out whether the texts of this file fit the Player Screen and your own pages. "
            + "Look at this question on both screens before the show. If something is missing there, shorten the text in the file "
            + "(a long row of emoji can be the reason) and choose the file again.";

        /// <summary>
        /// The files whose texts could not be measured, each with all its warnings. They are not measured
        /// again: the page asks for the warnings of every file several times whenever it is refreshed. A
        /// file that is read again is a new result and is measured anew.
        /// </summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<QuestionFileResult, List<string>> NotMeasured =
            new System.Runtime.CompilerServices.ConditionalWeakTable<QuestionFileResult, List<string>>();

        /// <summary>
        /// What the host should look at in a usable file: what the reading of the file found, and whether
        /// every character of it can be shown on this computer. Says nothing of the file's contents.
        /// </summary>
        private static IList<string> WarningsOf(QuestionFileResult file)
        {
            List<string> all;
            if (NotMeasured.TryGetValue(file, out all))
            {
                return all;
            }

            all = file.Warnings.ToList();
            if (!file.IsValid)
            {
                return all;
            }

            try
            {
                AddWarningsOfTexts(file.Question, all);
            }
            catch (Exception problem) when (problem.GetType() == typeof(ArgumentException) || problem is ExternalException ||
                                            problem.GetType() == typeof(InvalidOperationException) || problem is OutOfMemoryException)
            {
                // These four are what Windows' drawing reports when it cannot draw or measure a text or
                // make a font. One such file must not keep the page from showing the others. Any other
                // exception is a mistake in the program and is not hidden here, and neither are the
                // kinds derived from the first and the third: a place outside a text, a missing
                // argument, a font that was disposed of too early.
                all.Add(NotMeasuredWarning);
                NotMeasured.Add(file, all);
            }

            return all;
        }

        /// <summary>Adds what the host should know about how the texts of a question are shown on the screens.</summary>
        private static void AddWarningsOfTexts(Question question, List<string> all)
        {
            bool shown = GlyphRuns.CanShow(question.Topic);
            for (int i = 0; shown && i < question.Lines.Count; i++)
            {
                shown = GlyphRuns.CanShow(question.Lines[i]);
            }

            for (int i = 0; shown && i < question.Choices.Count; i++)
            {
                shown = GlyphRuns.CanShow(question.Choices[i]);
            }

            if (!shown)
            {
                all.Add(NoFontWarning);
            }

            // A text far longer than a question should have: the players would see only its beginning.
            IList<string> cut = PlayerCanvas.TextsCutShort(question);
            if (cut.Count > 0)
            {
                all.Add(
                    "Too long for the Player Screen even at the smallest size, so that only the beginning is shown there, "
                    + "ending in three dots: " + string.Join(", ", cut) + ".");
            }

            // The host's own pages give the topic and each line of the question a single row (the
            // money tree gives a topic two lines of small letters): a text the players see whole, in
            // several lines, can be too long for them. The host is told, so as not to find out during
            // the show that the question cannot be read out from the page. How much the pages hold
            // depends a little on the size of the window, so a text near the limit is named as well.
            List<string> here = QuestionPage.TextsCutShort(question).ToList();
            if (LevelPage.MayCutTopic(question.Topic) && !here.Contains("the topic"))
            {
                here.Insert(0, "the topic");
            }

            here = here.Where(text => !cut.Contains(text)).ToList();
            if (here.Count > 0)
            {
                all.Add(
                    "Very long for your own pages, which may show only the beginning, ending in three dots "
                    + "(how much they show depends on the size of the window): "
                    + string.Join(", ", here) + ". The Player Screen shows "
                    + (here.Count == 1 ? "it" : "them") + " whole.");
            }
        }

        /// <summary>The topic of a usable file: the only part of a question this page ever shows.</summary>
        private static string TopicOf(QuestionFileResult file)
        {
            string topic = file.Question == null ? null : file.Question.Topic;
            return string.IsNullOrWhiteSpace(topic) ? "(no topic)" : topic;
        }

        /// <summary>The number of characters of a topic that the details line gives (see <see cref="TopicForDetails"/>).</summary>
        internal const int DetailsTopicLength = 150;

        /// <summary>
        /// A topic as the details line gives it: whole, or its beginning and three dots when it is
        /// very long. What the host should look at stands behind the topic there and must not be
        /// pushed out of the few lines there are; the whole topic is in the tip of its cell in the
        /// list. (Windows also takes long over wrapping a very long line.)
        /// </summary>
        private static string TopicForDetails(string topic)
        {
            return topic.Length <= DetailsTopicLength ? topic : Beginning(topic, DetailsTopicLength).TrimEnd() + "...";
        }

        // ================================================================== files

        private static string FileNameOf(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFileName(path);
            }
            catch (ArgumentException)
            {
                int cut = path.LastIndexOfAny(new[] { '\\', '/' });
                return cut >= 0 ? path.Substring(cut + 1) : path;
            }
        }

        /// <summary>
        /// The chosen paths with every folder replaced by the text files directly inside it.
        /// <paramref name="folders"/> says whether there was a folder among them.
        /// </summary>
        private static List<string> FilesAmong(IEnumerable<string> paths, out bool folders)
        {
            var files = new List<string>();
            folders = false;
            foreach (string path in paths)
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                string access = path;
                try
                {
                    access = QuestionFile.ForFileAccess(path);
                }
                catch (Exception ex) when (IsFileTrouble(ex))
                {
                    // A path that cannot be understood is no folder; reading it as a file says what is wrong.
                }

                if (!Directory.Exists(access))
                {
                    files.Add(path);
                    continue;
                }

                folders = true;
                try
                {
                    foreach (string file in Directory.GetFiles(access, "*.txt"))
                    {
                        // "*.txt" also finds longer endings such as ".txt~"; those are not meant.
                        if (file.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                        {
                            files.Add(Path.Combine(path, Path.GetFileName(file)));
                        }
                    }
                }
                catch (Exception ex) when (IsFileTrouble(ex))
                {
                    // A folder that cannot be read contributes no files.
                }
            }

            return files;
        }

        private static bool IsFileTrouble(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException
                   || ex is NotSupportedException || ex is System.Security.SecurityException;
        }

        /// <summary>
        /// For every row, the numbers of the other questions that use the same file, or null when the
        /// file is used once.
        /// </summary>
        private List<int>[] FindSharedFiles()
        {
            var shared = new List<int>[RowCount];
            var rowsByPath = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < RowCount; i++)
            {
                if (_files[i] == null)
                {
                    continue;
                }

                string key = PathKey(_files[i].SourcePath);
                if (key.Length == 0)
                {
                    continue;
                }

                List<int> rows;
                if (!rowsByPath.TryGetValue(key, out rows))
                {
                    rows = new List<int>();
                    rowsByPath.Add(key, rows);
                }

                rows.Add(i);
            }

            foreach (List<int> rows in rowsByPath.Values)
            {
                if (rows.Count < 2)
                {
                    continue;
                }

                foreach (int row in rows)
                {
                    var others = new List<int>(rows.Count - 1);
                    foreach (int other in rows)
                    {
                        if (other != row)
                        {
                            others.Add(other + 1);
                        }
                    }

                    shared[row] = others;
                }
            }

            return shared;
        }

        /// <summary>
        /// For every row, the numbers of the other questions that hold the same question in another
        /// file, or null. (The same file in two rows is found by <see cref="FindSharedFiles"/>.) The
        /// texts are compared again only when a row has got another question since the last time.
        /// </summary>
        private List<int>[] FindSameQuestions()
        {
            var questions = new Question[RowCount];
            bool known = _sameGroups != null;
            for (int i = 0; i < RowCount; i++)
            {
                questions[i] = _files[i] != null && _files[i].IsValid ? _files[i].Question : null;
                known &= ReferenceEquals(questions[i], _sameJudged[i]);
            }

            if (!known)
            {
                _sameGroups = HostNotices.SameQuestions(questions, null);
                Array.Copy(questions, _sameJudged, RowCount);
            }

            var same = new List<int>[RowCount];
            foreach (IList<int> group in _sameGroups)
            {
                foreach (int number in group)
                {
                    int row = number - 1;
                    List<int> others = group
                        .Where(other => other != number && (_shared[row] == null || !_shared[row].Contains(other)))
                        .ToList();
                    if (others.Count > 0)
                    {
                        same[row] = others;
                    }
                }
            }

            return same;
        }

        private static string PathKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFullPath(path);
            }
            catch (Exception ex) when (IsFileTrouble(ex))
            {
                return path;
            }
        }

        // ================================================================== fitting text

        // Texts are measured the way the labels draw them, with the font the label really has at the
        // present window size, so that what is measured to fit does fit.

        /// <summary>
        /// How often Windows was asked for the size of a text here, and how many characters those
        /// texts had together. The page does not use the two numbers: with them it can be checked that
        /// long texts are not measured more often, or at greater length, than they need to be,
        /// whatever else the computer is doing.
        /// </summary>
        private int _measurings;
        private long _charactersMeasured;

        private int LineWidth(string text, float points, FontStyle style)
        {
            _measurings++;
            _charactersMeasured += text.Length;
            return TextRenderer.MeasureText(text, Surface.FontFor(points, style), Unbounded, LineFlags).Width;
        }

        private int BlockHeight(string text, float points, int width)
        {
            _measurings++;
            _charactersMeasured += text.Length;
            return TextRenderer.MeasureText(text, Surface.FontFor(points), new Size(width, int.MaxValue), BlockFlags).Height;
        }

        /// <summary>The height, in pixels on the screen, of the letters of a design size at the present window size.</summary>
        private float PixelsOf(float points)
        {
            return points * DesignSurface.PixelsPerPoint * Surface.Factor;
        }

        /// <summary>
        /// The smallest size that may be used at the present window size: the given one, or a larger one
        /// when the window is so small that the given one could no longer be read.
        /// </summary>
        private float Readable(float minPoints, float maxPoints)
        {
            float factor = Surface.Factor;
            if (factor <= 0f)
            {
                return minPoints;
            }

            float readable = (float)Math.Ceiling(SmallestLetters / (DesignSurface.PixelsPerPoint * factor) * 2f) / 2f;
            return Math.Min(maxPoints, Math.Max(minPoints, readable));
        }

        /// <summary>The room a text of two lines may take in a cell: a little less than the cell, so that rows stay apart.</summary>
        private int RoomForLines(int height)
        {
            return height - Math.Max(1, Surface.ToDevice(2));
        }

        /// <summary>True when a cell of this height has room for two lines of this size.</summary>
        private bool TwoLinesFit(float points, int height)
        {
            return 2 * TextRenderer.MeasureText("Ag", Surface.FontFor(points), Unbounded, LineFlags).Height <= RoomForLines(height);
        }

        /// <summary>True when the text, broken between words, fits a cell without breaking a word.</summary>
        private bool Wraps(string text, float points, int width, int height)
        {
            // All three questions must be answered with yes, so their order changes only the time it
            // takes. The longest word comes first: Windows is much quicker over one line than over
            // breaking a text into lines, and that word is the likeliest to be too wide. The height
            // comes before the other words: a text of many short words is far more often too high than
            // one of them too wide, and every word takes a measuring of its own.
            string[] words = text.Split(Spaces, StringSplitOptions.RemoveEmptyEntries);
            string longest = string.Empty;
            foreach (string word in words)
            {
                if (word.Length > longest.Length)
                {
                    longest = word;
                }
            }

            if (!OnOneLine(longest, points, width))
            {
                return false;
            }

            int room = RoomForLines(height);
            if (BeginningIsTooLong(text, beginning => BlockHeight(beginning, points, width) > room)
                || BlockHeight(text, points, width) > room)
            {
                return false;
            }

            foreach (string word in words)
            {
                if (word != longest && !OnOneLine(word, points, width))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>True when the text fits a width on one line.</summary>
        private bool OnOneLine(string text, float points, int width)
        {
            return !BeginningIsTooLong(text, beginning => LineWidth(beginning, points, FontStyle.Regular) > width)
                   && LineWidth(text, points, FontStyle.Regular) <= width;
        }

        /// <summary>The number of characters of a longer text that are measured first (see <see cref="BeginningIsTooLong"/>).</summary>
        private const int FirstMeasured = 40;

        /// <summary>
        /// True when a beginning of a long text is too long already, so that the whole text need not be
        /// measured: Windows takes long over a long line of Japanese or Chinese. First a short
        /// beginning is tried, then longer ones, for a cell can hold many narrow letters. A beginning
        /// proves something only where every character of the whole text has the same width wherever
        /// it stands (see <see cref="HasItsOwnWidth"/>): the whole text is then at least as wide, and
        /// takes at least as many lines. It is not enough to look at the beginning alone. An accent on
        /// its own makes Windows draw all the Korean syllables before it narrower, however many there
        /// are, and an Indian letter does so with the digits and signs before it. False says nothing:
        /// the whole text must then be measured.
        /// </summary>
        private static bool BeginningIsTooLong(string text, Func<string, bool> tooLong)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (!HasItsOwnWidth(text, i))
                {
                    return false;
                }
            }

            for (int length = FirstMeasured; length < text.Length; length *= 2)
            {
                if (tooLong(text.Substring(0, length)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// True for a character that Windows draws in the same way wherever it stands in a text in
        /// which this is true of every character: English letters, digits and signs, kana, Chinese
        /// characters, Korean syllables and the full-width forms (see <see cref="HostPage.LineWidths"/>).
        /// Not for emoji, accents on their own or signs that may come from different fonts, nor for an
        /// ideographic space beside a blank.
        /// </summary>
        private static bool HasItsOwnWidth(string text, int index)
        {
            const char IdeographicSpace = '\u3000';
            char c = text[index];
            if (c == IdeographicSpace)
            {
                return (index == 0 || text[index - 1] != ' ') && (index + 1 == text.Length || text[index + 1] != ' ');
            }

            return (c >= ' ' && c <= '~') || (c > IdeographicSpace && LineWidths.StandsAlone(c));
        }

        /// <summary>
        /// What the control was last fitted with, when that was this text at the control's present size;
        /// otherwise null, and the text is noted as the one being fitted now.
        /// </summary>
        private Fit KnownFit(Control control, string text, out Fit fit)
        {
            string key = control.Width + "x" + control.Height + "|" + text;
            if (_fits.TryGetValue(control, out fit))
            {
                if (string.Equals(fit.Key, key, StringComparison.Ordinal))
                {
                    return fit;
                }
            }
            else
            {
                fit = new Fit();
                _fits.Add(control, fit);
            }

            fit.Key = key;
            fit.Shortened = false;
            return null;
        }

        private void Put(Label label, string text, float points, FontStyle style = FontStyle.Regular)
        {
            Surface.SetFont(label, points, style);
            SetText(label, text);
        }

        /// <summary>
        /// Shows a text in a cell at the largest size at which it fits: on one line, for a long text with
        /// spaces on two, and as a last resort shortened with dots (the details line has it in full).
        /// Returns true when the text had to be shortened.
        /// </summary>
        private bool FitCell(Label label, string text, float maxPoints, float minPoints, CellKind kind)
        {
            text = text ?? string.Empty;
            Fit fit;
            Fit known = KnownFit(label, text, out fit);
            if (known != null)
            {
                return known.Shortened;
            }

            if (text.Length == 0)
            {
                SetText(label, text);
                return false;
            }

            int width = Math.Max(1, label.ClientSize.Width - label.Padding.Horizontal);
            float low = Readable(minPoints, maxPoints);
            bool mayWrap = kind != CellKind.OneLine && text.IndexOf(' ') > 0;

            // Rounding makes some rows a pixel higher than others; all go by the lowest, so that the same
            // text gets the same size in every row.
            int height = mayWrap ? LowestRowHeight() : label.ClientSize.Height;

            // Two lines need a row that is two lines high. The height of a line of small letters does not
            // shrink evenly with the window (letters are a whole number of pixels high), so at some window
            // sizes two lines of the smallest size are a pixel or two too high for the row while a slightly
            // smaller size fits. That size is used then, as long as its letters can still be read.
            bool wrapsAtSomeSize = mayWrap;
            float wrapPoints = low;
            while (mayWrap && !TwoLinesFit(wrapPoints, height))
            {
                wrapPoints -= 0.5f;
                if (wrapPoints <= 0f || PixelsOf(wrapPoints) < SmallestLetters)
                {
                    mayWrap = false;
                }
            }

            // A text far longer than a cell holds is fitted by its beginning. What does not fit of the
            // beginning does not fit of the whole text either, at any size. What is shown is a
            // beginning that fits, and three dots, but not always the one that fitting the whole text
            // would find: a word that just fills the line may fit with the next word behind it on a
            // second line and not with the dots alone, so where the search ends depends on where it
            // starts. A little more or a little less of the text is shown then. (Windows takes long
            // over a long line of Japanese or Chinese, and a text is measured at every size.)
            bool inTheMiddle = kind == CellKind.FileName;
            string measured = text;
            float found;
            if (!inTheMiddle && text.Length > LongCellText
                && !FitsWhole(Beginning(text, LongCellText), maxPoints, low, width, height, wrapsAtSomeSize, mayWrap ? wrapPoints : low, out found))
            {
                measured = Beginning(text, LongCellText);
            }
            else if (FitsWhole(text, maxPoints, low, width, height, wrapsAtSomeSize, mayWrap ? wrapPoints : low, out found))
            {
                Put(label, text, found);
                return false;
            }

            float size = mayWrap ? wrapPoints : low;
            string shortened = mayWrap
                ? Shorten(measured, inTheMiddle, candidate => Wraps(candidate, size, width, height))
                : Shorten(measured, inTheMiddle, candidate => OnOneLine(candidate, size, width));
            Put(label, shortened, size);
            fit.Shortened = true;
            return true;
        }

        /// <summary>The length from which a text in a cell of the list is first fitted by its beginning (see <see cref="FitCell"/>).</summary>
        private const int LongCellText = 200;

        /// <summary>
        /// The first characters of a text; not a part of a character at the end - unless the text begins
        /// with one that is longer than the length: then only the halves of a pair are kept together.
        /// </summary>
        private static string Beginning(string text, int length)
        {
            string whole = TextCut.Beginning(text, length);
            if (whole.Length > 0)
            {
                return whole;
            }

            return text.Substring(0, char.IsLowSurrogate(text[length]) ? length - 1 : length);
        }

        /// <summary>
        /// True when a text fits a cell whole: at the largest size from <paramref name="maxPoints"/>
        /// down to <paramref name="low"/> at which it does, on one line if that is possible at that
        /// size, else on two; or on two lines at <paramref name="wrapPoints"/> when that is smaller.
        /// </summary>
        private bool FitsWhole(string text, float maxPoints, float low, int width, int height, bool mayWrap, float wrapPoints, out float points)
        {
            // The largest size wins, on one line if that is possible at that size.
            for (points = maxPoints; points >= low; points -= 0.5f)
            {
                if (OnOneLine(text, points, width) || (mayWrap && Wraps(text, points, width, height)))
                {
                    return true;
                }
            }

            points = wrapPoints;
            return wrapPoints < low && Wraps(text, wrapPoints, width, height);
        }

        private int LowestRowHeight()
        {
            int height = int.MaxValue;
            for (int i = 0; i < RowCount; i++)
            {
                height = Math.Min(height, _rows[i].File.ClientSize.Height);
            }

            return height;
        }

        /// <summary>Shows a text that runs over several lines at the largest size at which it fits its box.</summary>
        private void FitBlock(Label label, string text, float maxPoints, float minPoints)
        {
            text = text ?? string.Empty;
            Fit fit;
            if (KnownFit(label, text, out fit) != null)
            {
                return;
            }

            float points = maxPoints;
            if (text.Length > 0)
            {
                int width = Math.Max(1, label.ClientSize.Width);
                int height = label.ClientSize.Height;
                float low = Readable(minPoints, maxPoints);
                while (points > low && BlockHeight(text, points, width) > height)
                {
                    points -= 0.5f;
                }
            }

            Put(label, text, points);
        }

        /// <summary>
        /// Gives all the labels of a group (a column of the table, the headings) one size: the largest at
        /// which each of their texts fits on one line.
        /// </summary>
        private void FitGroup(IList<Label> labels, float maxPoints, float minPoints, FontStyle style)
        {
            float points = maxPoints;
            float low = Readable(minPoints, maxPoints);
            foreach (Label label in labels)
            {
                int width = label.ClientSize.Width;
                while (points > low && LineWidth(label.Text, points, style) > width)
                {
                    points -= 0.5f;
                }
            }

            foreach (Label label in labels)
            {
                Surface.SetFont(label, points, style);
            }
        }

        /// <summary>The longest version of a text, with dots at the end or in the middle, that fits.</summary>
        private static string Shorten(string text, bool inTheMiddle, Func<string, bool> fits)
        {
            const string Dots = "...";
            string best = Dots;
            int low = 1;
            int high = text.Length - 1;
            while (low <= high)
            {
                int keep = (low + high) / 2;
                int head = inTheMiddle ? (keep + 1) / 2 : keep;
                int tail = keep - head;
                if (head > 0 && char.IsHighSurrogate(text[head - 1]))
                {
                    head--;
                }

                int tailStart = text.Length - tail;
                if (tailStart < text.Length && char.IsLowSurrogate(text[tailStart]))
                {
                    tailStart++;
                }

                string candidate = text.Substring(0, head).TrimEnd() + Dots + text.Substring(tailStart).TrimStart();
                if (fits(candidate))
                {
                    best = candidate;
                    low = keep + 1;
                }
                else
                {
                    high = keep - 1;
                }
            }

            return best;
        }

        /// <summary>Fits the texts that never change; they still have to fit at every window size.</summary>
        private void FitFixedTexts()
        {
            // The file names and the topics stand side by side in cells that touch (the bar of the selected
            // row has no gaps); a long name therefore keeps a little room free at its right end.
            var nameRoom = new Padding(0, 0, Math.Max(2, Surface.ToDevice(FileNameGap)), 0);
            for (int i = 0; i < RowCount; i++)
            {
                if (_rows[i].File.Padding != nameRoom)
                {
                    _rows[i].File.Padding = nameRoom;
                }
            }

            FitGroup(_headers, HeaderPoints, MinCellPoints, FontStyle.Bold);
            FitGroup(_numberCells, CellPoints, MinCellPoints, FontStyle.Regular);
            FitGroup(_levelCells, CellPoints, MinCellPoints, FontStyle.Regular);
            FitGroup(_playerLabels, CellPoints, MinCellPoints, FontStyle.Regular);
            FitGroup(new[] { _title }, TitlePoints, MinNotePoints, FontStyle.Bold);
            FitBlock(_playersCaption, _playersCaption.Text, NotePoints, MinNotePoints);

            // The statuses change with the files, but the column keeps one size (see WidestStatus).
            _statusPoints = CellPoints;
            float lowestStatus = Readable(MinCellPoints, CellPoints);
            int statusRoom = _rows[0].Status.ClientSize.Width;
            while (_statusPoints > lowestStatus && LineWidth(WidestStatus, _statusPoints, FontStyle.Regular) > statusRoom)
            {
                _statusPoints -= 0.5f;
            }

            Surface.SetFont(_import, ButtonPoints(_import, ImportPoints, 9f));
            Surface.SetFont(_start, ButtonPoints(_start, StartPoints, 12f));

            float tool = Math.Min(
                ButtonPoints(_moveUp, ToolPoints, MinCellPoints),
                Math.Min(ButtonPoints(_moveDown, ToolPoints, MinCellPoints), ButtonPoints(_clearAll, ToolPoints, MinCellPoints)));
            Surface.SetFont(_moveUp, tool);
            Surface.SetFont(_moveDown, tool);
            Surface.SetFont(_clearAll, tool);

            // Rounding makes the buttons of some rows a pixel lower than those of others: all rows go by
            // the smallest, so that the captions look alike.
            float row = RowButtonPoints;
            for (int i = 0; i < RowCount; i++)
            {
                row = Math.Min(row, ButtonPoints(_rows[i].Browse, row, 6.5f));
                row = Math.Min(row, ButtonPoints(_rows[i].Remove, row, 6.5f));
            }

            for (int i = 0; i < RowCount; i++)
            {
                Surface.SetFont(_rows[i].Browse, row);
                Surface.SetFont(_rows[i].Remove, row);
            }
        }

        /// <summary>The largest size at which a button's caption fits on one line inside the button's frame.</summary>
        private float ButtonPoints(Button button, float maxPoints, float minPoints)
        {
            // A button draws its caption inside a frame of four pixels on every side, whatever the size of
            // the window; a caption that is wider is broken or cut off, and one that is higher loses the
            // lower ends of its letters. Wide buttons keep some more space beside their caption.
            int width = button.ClientSize.Width - Math.Max(2 * ButtonFrame, button.ClientSize.Width / 8);
            int height = button.ClientSize.Height - 2 * ButtonFrame;
            float points = maxPoints;
            while (points > minPoints)
            {
                Size caption = TextRenderer.MeasureText(button.Text, Surface.FontFor(points), Unbounded, LineFlags);
                if (caption.Width <= width && caption.Height <= height)
                {
                    break;
                }

                points -= 0.5f;
            }

            return points;
        }

        // ================================================================== the logo

        /// <summary>
        /// Runs on a worker thread: reads the logo and hands it to the page. Reading and reducing it takes
        /// about half a second, which the window should not wait for.
        /// </summary>
        private void LoadLogoInBackground(object state)
        {
            Bitmap master;
            try
            {
                master = LoadLogo();
            }
            catch (Exception)
            {
                // Nothing may escape from a worker thread, and the page works without its picture.
                master = null;
            }

            if (master == null)
            {
                return;
            }

            lock (_logoLock)
            {
                if (_logoCancelled)
                {
                    master.Dispose();
                    return;
                }

                _logoArrived = master;
            }

            try
            {
                if (IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)TakeLogo);
                }
            }
            catch (InvalidOperationException)
            {
                // The page is being closed; Dispose releases the picture.
            }
        }

        /// <summary>Takes over the logo the worker thread has read, if it has arrived.</summary>
        private void TakeLogo()
        {
            Bitmap master;
            lock (_logoLock)
            {
                master = _logoArrived;
                _logoArrived = null;
            }

            if (master == null)
            {
                return;
            }

            if (IsDisposed || Disposing)
            {
                master.Dispose();
                return;
            }

            _logoMaster = master;
            ShowLogo();
        }

        /// <summary>
        /// The logo, reduced once from its full 3840 x 2160 pixels to a size that is ample for this page,
        /// so that the page does not keep the full picture in memory.
        /// </summary>
        private static Bitmap LoadLogo()
        {
            try
            {
                using (Bitmap original = Otaku_Millionaire_Hot_Seat.Properties.Resources.Logo)
                {
                    if (original == null || original.Width < 1 || original.Height < 1)
                    {
                        return null;
                    }

                    int width = Math.Min(original.Width, SideWidth * 4);
                    int height = Math.Max(1, (int)Math.Round(width * (double)original.Height / original.Width));
                    return Resample(original, width, height);
                }
            }
            catch (Exception ex) when (IsPictureTrouble(ex))
            {
                // The page works without its picture.
                return null;
            }
        }

        /// <summary>Shows the logo at exactly the size of its box, smoothly reduced.</summary>
        private void ShowLogo()
        {
            if (_logoMaster == null || _logo == null)
            {
                return;
            }

            Size size = _logo.ClientSize;
            if (size.Width < 1 || size.Height < 1 || (_logoShown != null && _logoShown.Size == size))
            {
                return;
            }

            Bitmap scaled;
            try
            {
                scaled = Resample(_logoMaster, size.Width, size.Height);
            }
            catch (Exception ex) when (IsPictureTrouble(ex))
            {
                return;
            }

            _logo.Image = scaled;
            if (_logoShown != null)
            {
                _logoShown.Dispose();
            }

            _logoShown = scaled;
        }

        private static Bitmap Resample(Image source, int width, int height)
        {
            var result = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(result))
                using (var attributes = new ImageAttributes())
                {
                    attributes.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.DrawImage(
                        source,
                        new Rectangle(0, 0, width, height),
                        0,
                        0,
                        source.Width,
                        source.Height,
                        GraphicsUnit.Pixel,
                        attributes);
                }

                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        private static bool IsPictureTrouble(Exception ex)
        {
            return ex is ArgumentException || ex is InvalidOperationException || ex is ExternalException
                   || ex is OutOfMemoryException || ex is System.Resources.MissingManifestResourceException;
        }

        /// <summary>Releases the tooltips, the file dialogs and the pictures of the logo.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _tips.Dispose();
                if (_importDialog != null)
                {
                    _importDialog.Dispose();
                    _importDialog = null;
                }

                if (_browseDialog != null)
                {
                    _browseDialog.Dispose();
                    _browseDialog = null;
                }

                lock (_logoLock)
                {
                    _logoCancelled = true;
                    if (_logoArrived != null)
                    {
                        _logoArrived.Dispose();
                        _logoArrived = null;
                    }
                }

                if (_logo != null)
                {
                    _logo.Image = null;
                }

                if (_logoShown != null)
                {
                    _logoShown.Dispose();
                    _logoShown = null;
                }

                if (_logoMaster != null)
                {
                    _logoMaster.Dispose();
                    _logoMaster = null;
                }
            }

            base.Dispose(disposing);
        }
    }
}
