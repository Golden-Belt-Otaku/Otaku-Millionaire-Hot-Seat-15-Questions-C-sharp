using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Game;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The host's view of a question: what is at stake, the topic, the clock, the question, the four choices
    /// (clicked when the player gives a final answer), the lifelines (clicked when the player asks for one)
    /// and the main button that moves the show on.
    /// </summary>
    /// <remarks>
    /// One page serves all fifteen questions. It follows the original question windows: Q01 for Questions 1
    /// to 5, Q06 for 6 to 10, Q11 for 11 to 14 and Q15 for the last one. Those four are the same layout moved
    /// by a few pixels as a whole, with the lifeline pictures in different places. The page shows exactly
    /// what the <see cref="HostView"/> says and decides nothing about the game itself; in particular a choice
    /// is only ever coloured as its <see cref="HostChoiceView.State"/> tells.
    /// </remarks>
    public sealed class QuestionPage : HostPage
    {
        private const int ChoiceCount = 4;
        private const int LineCount = 3;

        // The six figures, in the order of the tables that hold them.
        private const int Value = 0;
        private const int TopPrize = 1;
        private const int QuestionsLeft = 2;
        private const int SafeHaven = 3;
        private const int AtRisk = 4;
        private const int PlayersLeft = 5;
        private const int FigureCount = 6;

        // Font sizes in points, as in the original game's windows (30 point for everything on a question
        // window, the default 8.25 point for its button). The sizes below 30 are the limits for long texts.
        private const float BigPoints = 30f;
        private const float SmallestLinePoints = 12f;
        private const float SmallestChoicePoints = 10f;
        private const float WrapChoiceBelowPoints = 16f;
        private const float LastResortPoints = 6f;
        private const float CaptionPoints = 10f;
        private const float PollPoints = 12f;
        private const float ButtonPoints = 8.25f;

        // Places on the 1264 x 681 surface, from the original window of Question 1.
        private const int RowHeight = 46;

        // A caption stands above the figure it names or below it, in the 21 pixels the original leaves
        // between its two rows of figures (and as many above the first row, and below the second). Its
        // text begins where the digits of the figure begin, 6 pixels right of the figure's corner.
        private const int CaptionHeight = 21;
        private const int CaptionIndent = 6;

        // The topic and the question get this much more height than their rows: a line of text can be a
        // pixel or two higher than its row when the window is small, and must not lose its lower edge.
        private const int RowSlack = 8;
        private const int TopicLeft = 46;
        private const int TopicTop = 204;
        private const int TopicWidth = 460;
        private const int LineLeft = 87;
        private const int LineTop = 317;
        private const int LineWidth = 1150;

        // The audience line and its button, in the free band between the figures and the topic. The
        // button is wide enough for its text at every window size; the line may use what is left of the
        // band before the caption "Players left" begins.
        private const int PollLeft = 51;
        private const int PollTop = 167;
        private const int PollHeight = 26;
        private const int PollRoom = 605;
        private const int VotesButtonGap = 10;
        private const int VotesButtonWidth = 120;

        // A choice was a check box whose text began 16 pixels right of its corner and was 50 pixels high. The
        // box that replaces it starts at the same corner but is larger, so that two lines fit and a click
        // anywhere counts. It is placed 16 pixels higher, which keeps a single line exactly where it was.
        private const int ChoiceWidth = 546;
        private const int ChoiceHeight = 80;
        private const int ChoiceIndent = 16;
        private const int ChoiceRise = 16;

        // Room a 30 point label keeps free left and right of its text; smaller text keeps less.
        private const int LabelMargin = 20;

        /// <summary>How far Q01, Q06, Q11 and Q15 are moved as a whole against Q01.</summary>
        private static readonly Point[] Shifts =
        {
            new Point(0, 0), new Point(-14, 1), new Point(-6, 1), new Point(2, 1)
        };

        private static readonly Point[] ChoicePlaces =
        {
            new Point(54, 500), new Point(696, 500), new Point(54, 588), new Point(696, 588)
        };

        /// <summary>The lifelines in the order of <see cref="HostView.Lifelines"/> and of the tables below.</summary>
        private static readonly Lifeline[] Lifelines =
        {
            Lifeline.Pass, Lifeline.AskAFriend, Lifeline.TrustTheComputer, Lifeline.DoubleDip, Lifeline.AskTheAudience
        };

        private static readonly string[] LifelineNames =
        {
            "Pass", "Ask a Friend", "Trust the Computer", "Double Dip", "Ask the Audience"
        };

        private static readonly string[] LifelinePictureNames =
        {
            "PassPic", "AskFriendPic", "TrustPic", "DoubleDipPic", "AskPic"
        };

        /// <summary>
        /// Where the lifeline pictures are in Q01, Q06, Q11 and Q15 (not moved by <see cref="Shifts"/>: these
        /// are the original window's own numbers). Pass and Ask the Audience share a place; null where a window has
        /// no picture for a lifeline.
        /// </summary>
        private static readonly Point?[][] IconPlaces =
        {
            new Point?[] { new Point(999, 40), null, null, null, null },
            new Point?[] { new Point(806, 54), new Point(921, 54), new Point(1027, 54), new Point(1133, 54), new Point(806, 54) },
            new Point?[] { new Point(806, 41), new Point(912, 41), new Point(1018, 41), new Point(1124, 41), new Point(806, 41) },
            new Point?[] { new Point(867, 42), new Point(982, 42), null, new Point(1097, 42), new Point(867, 42) }
        };

        /// <summary>
        /// Used when the view shows a lifeline for which the question's own window has no picture: all five
        /// then take the row of the neighbouring level (Q06's row for a Level 1 question, Q11's for Question
        /// 15), moved along with the rest of the layout, so that nothing lies on top of anything else. Null
        /// for Q06 and Q11, which have a place for every lifeline and so never need this.
        /// </summary>
        private static readonly Point[][] SpareIconPlaces =
        {
            new[] { new Point(820, 53), new Point(935, 53), new Point(1041, 53), new Point(1147, 53), new Point(820, 53) },
            null,
            null,
            new[] { new Point(814, 41), new Point(920, 41), new Point(1026, 41), new Point(1132, 41), new Point(814, 41) }
        };

        private static readonly HostView Blank = new HostView();

        /// <summary>A control and its place in Q01.</summary>
        private struct Pin
        {
            /// <summary>The control.</summary>
            public readonly Control Control;

            /// <summary>Its left edge in Q01, in design pixels.</summary>
            public readonly int X;

            /// <summary>Its top edge in Q01, in design pixels.</summary>
            public readonly int Y;

            /// <summary>Notes the place of a control.</summary>
            public Pin(Control control, int x, int y)
            {
                Control = control;
                X = x;
                Y = y;
            }
        }

        private readonly List<Pin> _pins = new List<Pin>();
        private readonly Dictionary<Control, bool> _displayed = new Dictionary<Control, bool>();
        private readonly ToolTip _toolTip;
        private readonly Image[] _pictures = new Image[Lifelines.Length];

        private readonly TextBlock[] _figures = new TextBlock[FigureCount];
        private readonly TextBlock[] _captions = new TextBlock[FigureCount];
        private readonly TextBlock _markCorrect;
        private readonly TextBlock _markIncorrect;
        private readonly ClockFace _clock;
        private readonly TextBlock _poll;
        private readonly Button _votesButton;
        private readonly Button _mainButton;
        private readonly TextBlock _topic;
        private readonly TextBlock _question;
        private readonly TextBlock[] _choices = new TextBlock[ChoiceCount];
        private readonly LifelineIcon[] _icons = new LifelineIcon[Lifelines.Length];

        // What the page shows now, so that Render touches a control only when something changed.
        private int _layout;
        private readonly string[] _figuresShown = new string[FigureCount];
        private string _captionShown;
        private bool _stepEnabled = true;
        private string _clockShown;
        private string _topicShown;
        private readonly string[] _linesShown = new string[LineCount];
        private readonly string[] _choicesShown = new string[ChoiceCount];
        private readonly bool[] _choiceLive = new bool[ChoiceCount];
        private readonly bool[] _iconShown = new bool[Lifelines.Length];
        private readonly bool[] _iconLive = new bool[Lifelines.Length];

        // When the last click on a lifeline picture was carried out (see OnLifelineClick).
        private readonly System.Diagnostics.Stopwatch _sincePicture = new System.Diagnostics.Stopwatch();
        private int _pictureAt;
        private readonly string[] _iconHint = new string[Lifelines.Length];
        private readonly string[] _iconTip = new string[Lifelines.Length];
        private bool _iconsPlaced;
        private bool _iconsSpare;
        private bool _needsVotes;
        private bool _pollKnown;
        private readonly int[] _pollPercent = new int[ChoiceCount];
        private readonly int[] _pollVotes = new int[ChoiceCount];
        private bool _askingForVotes;

        /// <summary>
        /// For the preview program only: called with the vote entry just before it opens, so that a test can
        /// fill it in and close it without a person. Null in the game.
        /// </summary>
        internal Action<AudienceVotesDialog> VotesDialogOpening { get; set; }

        private const string TrustTheComputerTitle = "Trust the Computer";
        private const string TrustTheComputerQuestion =
            "Use Trust the Computer?\r\n\r\n"
            + "The computer picks one of the choices and locks it in as the final answer. "
            + "The player must accept it, and it cannot be changed.";

        private bool _askingAboutComputer;

        /// <summary>
        /// Answers the question "Use Trust the Computer?" in place of the message box. For programs that
        /// drive the page without a person, such as the preview program; null (the default) asks the host.
        /// </summary>
        internal Func<string, bool> ConfirmTrustTheComputer { get; set; }

        /// <summary>Creates the page. It shows nothing until <see cref="Render"/> is given a view.</summary>
        public QuestionPage()
        {
            Name = "QuestionPage";
            _toolTip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 400, ReshowDelay = 100 };

            // What is at stake: two rows of figures, at 40 and at 107. The original shows bare numbers; the
            // small captions tell them apart. Every figure and every caption has a box of its own that
            // reaches to its neighbour on the right, so that nothing can run into anything else. (The
            // neighbour of the orange box and of its caption is a lifeline picture of Level 3.)
            _figures[Value] = Figure("QuestionValue", 58, 40, 266);
            _figures[TopPrize] = Figure("TopPrizeAmount", 324, 40, 325);
            _figures[QuestionsLeft] = Figure("TopPrizeQuestionRemaining", 649, 40, 79);
            _figures[SafeHaven] = Figure("SafeHavenQuestionsRemaining", 728, 40, 78);
            Colorize(_figures[SafeHaven], Palette.SafeHaven);
            _figures[AtRisk] = Figure("AmountAtRisk", 324, 107, 325);
            _markCorrect = Figure("Correct", 649, 107, 79);
            Colorize(_markCorrect, Palette.Of(AnswerMark.Correct));
            _markCorrect.Text = "C";
            _markIncorrect = Figure("Incorrect", 728, 107, 56);
            Colorize(_markIncorrect, Palette.Of(AnswerMark.Incorrect));
            _markIncorrect.Text = "I";
            _figures[PlayersLeft] = Figure("PlayersRemaining", 784, 107, 240);

            // A caption stands above its figure, with two exceptions: a caption above the orange box would
            // run into "Questions left" next to it, and one above the players would lie on that one or on
            // a lifeline picture of Level 2. Those two stand below their figures. The one below the orange
            // box begins at the corner of the box: it needs all the room there is before the pictures.
            _captions[Value] = Caption("This question", 58 + CaptionIndent, 40, true, 260);
            _captions[TopPrize] = Caption("Top prize", 324 + CaptionIndent, 40, true, 319);
            _captions[QuestionsLeft] = Caption("Questions left", 649 + CaptionIndent, 40, true, 150);
            _captions[SafeHaven] = Caption("To \u00A51,000", 728, 40, false, 84);
            _captions[AtRisk] = Caption("At risk", 324 + CaptionIndent, 107, true, 300);
            _captions[PlayersLeft] = Caption("Players left", 784 + CaptionIndent, 107, false, 234);
            FitCaptions();

            // The audience vote for the host: one line, and behind it the button that corrects it.
            _poll = new TextBlock(Look.Snug, 0, 0);
            Pinned(Surface.Place(_poll, PollLeft, PollTop, PollRoom, PollHeight, PollPoints), "Poll", PollLeft, PollTop);
            _votesButton = AddButton(
                "Correct Votes...", PollLeft + PollRoom + VotesButtonGap, PollTop, VotesButtonWidth, PollHeight, ButtonPoints, OnCorrectVotesClick);
            _votesButton.Name = "CorrectVotes";

            // Topic and clock. The clock stands where the original has its three labels (seconds, point
            // and tenths, beginning at 510, 560 and 580).
            _topic = new TextBlock(Look.Plain, 0, RowHeight);
            Pinned(Surface.Place(_topic, TopicLeft, TopicTop, TopicWidth, RowHeight + RowSlack, BigPoints), "Topic", TopicLeft, TopicTop);
            _clock = new ClockFace { Name = "Clock" };
            Pinned(Surface.Place(_clock, 510, 204, ClockFace.DesignWidth, RowHeight, BigPoints), "Clock", 510, 204);

            _mainButton = Pinned(AddButton(string.Empty, 1031, 130, 183, 73, ButtonPoints, OnMainButtonClick), "MasterButton", 1031, 130);

            // The main button is the first stop of the Tab key, before "Correct Votes...".
            _mainButton.TabIndex = 0;

            // The question: three rows, 46 pixels apart.
            _question = new TextBlock(Look.Plain, 0, RowHeight);
            Pinned(Surface.Place(_question, LineLeft, LineTop, LineWidth, LineCount * RowHeight + RowSlack, BigPoints), "Question", LineLeft, LineTop);

            for (int i = 0; i < ChoiceCount; i++)
            {
                var choice = new TextBlock(Look.Framed, ChoiceIndent, 0);
                choice.MouseClick += OnChoiceClick;
                int x = ChoicePlaces[i].X;
                int y = ChoicePlaces[i].Y - ChoiceRise;
                _choices[i] = Pinned(Surface.Place(choice, x, y, ChoiceWidth, ChoiceHeight, BigPoints), "Choice" + (char)('A' + i), x, y);
            }

            _pictures[0] = Picture(() => Properties.Resources.PassLifeline);
            _pictures[1] = Picture(() => Properties.Resources.AskAFriendLifeline);
            _pictures[2] = Picture(() => Properties.Resources.TrustTheComputerLifeline);
            _pictures[3] = Picture(() => Properties.Resources.DoubleDipLifeline);
            _pictures[4] = Picture(() => Properties.Resources.AskTheAudienceLifeline);
            for (int i = 0; i < _icons.Length; i++)
            {
                var icon = new LifelineIcon(_pictures[i], LifelineNames[i]) { Name = LifelinePictureNames[i] };
                icon.MouseClick += OnLifelineClick;
                Point place = IconPlaces[0][i] ?? SpareIconPlaces[0][i];
                _icons[i] = Surface.Place(icon, place.X, place.Y, 100, 50, CaptionPoints);
                _iconHint[i] = string.Empty;
                _iconTip[i] = string.Empty;
            }

            Surface.FactorChanged += OnSurfaceFactorChanged;
            Render(Blank, null);
        }

        /// <summary>The keyboard belongs on the button of the next step.</summary>
        public override Control KeyboardHome
        {
            get { return _mainButton; }
        }

        /// <summary>
        /// Shows the question as the view describes it. Cheap when nothing changed: a control is only touched
        /// when its value differs from what it already shows.
        /// </summary>
        /// <param name="host">What the host's screen shows now; null clears the page.</param>
        /// <param name="player">What the Player Screen shows now. Not used by this page.</param>
        public override void Render(HostView host, PlayerView player)
        {
            if (IsDisposed)
            {
                return;
            }

            if (host == null)
            {
                host = Blank;
            }

            UseLayout(LayoutOf(host.QuestionNumber));
            ShowFigures(host);
            ShowClock(host.Clock, host.ClockColor);
            ShowTopic(host.Topic);
            ShowQuestion(host.QuestionLines, host.QuestionVisible);
            ShowChoices(host.Choices);
            ShowLifelines(host.Lifelines);
            ShowMainButton(host);
            ShowPoll(host);
        }

        /// <summary>Releases the lifeline pictures and the tool tips along with the controls.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Surface.FactorChanged -= OnSurfaceFactorChanged;
                _toolTip.Dispose();
            }

            base.Dispose(disposing);

            // The pictures go after the controls that draw them.
            if (disposing)
            {
                for (int i = 0; i < _pictures.Length; i++)
                {
                    if (_pictures[i] != null)
                    {
                        _pictures[i].Dispose();
                        _pictures[i] = null;
                    }
                }
            }
        }

        // ================================================================== building the page

        /// <summary>
        /// A figure: 30 point text in a row of the original, with room up to its neighbour on the right.
        /// When it is coloured, the colour lies behind the text only, as on a label that sizes itself.
        /// </summary>
        private TextBlock Figure(string name, int x, int y, int room)
        {
            return Pinned(Surface.Place(new TextBlock(Look.Snug, 0, 0), x, y, room, RowHeight, BigPoints), name, x, y);
        }

        /// <summary>The small caption of the figure in the row at figureY: in the band above that row, or below it.</summary>
        private TextBlock Caption(string text, int x, int figureY, bool above, int room)
        {
            int y = above ? figureY - CaptionHeight : figureY + RowHeight;
            TextBlock caption = Pinned(
                Surface.Place(new TextBlock(Look.Snug, 0, 0), x, y, room, CaptionHeight, CaptionPoints), string.Empty, x, y);
            caption.Text = text;
            return caption;
        }

        /// <summary>
        /// Shows or hides a control only when that changed. The page keeps its own record of what it asked
        /// for: a control's Visible reads false whenever the page itself is hidden, whatever the control was
        /// told, so it cannot be compared with.
        /// </summary>
        private void Display(Control control, bool visible)
        {
            bool displayed;
            if (!_displayed.TryGetValue(control, out displayed) || displayed != visible)
            {
                _displayed[control] = visible;
                control.Visible = visible;
            }
        }

        /// <summary>Remembers where a control sits in Q01, so that it can follow the layout of the other levels.</summary>
        private T Pinned<T>(T control, string name, int x, int y)
            where T : Control
        {
            if (!string.IsNullOrEmpty(name))
            {
                control.Name = name;
            }

            _pins.Add(new Pin(control, x, y));
            return control;
        }

        /// <summary>Fetches a lifeline picture. A picture that cannot be loaded leaves a labelled box instead.</summary>
        private static Image Picture(Func<Image> fetch)
        {
            try
            {
                return fetch();
            }
            catch (Exception)
            {
                return null;
            }
        }

        // ================================================================== layout

        /// <summary>Which original window a question follows: 0 = Q01 (Questions 1 to 5), 1 = Q06 (6 to 10),
        /// 2 = Q11 (11 to 14), 3 = Q15.</summary>
        private static int LayoutOf(int questionNumber)
        {
            if (questionNumber >= 15)
            {
                return 3;
            }

            if (questionNumber >= 11)
            {
                return 2;
            }

            return questionNumber >= 6 ? 1 : 0;
        }

        private void UseLayout(int layout)
        {
            if (layout == _layout)
            {
                return;
            }

            _layout = layout;
            Point shift = Shifts[layout];
            foreach (Pin pin in _pins)
            {
                Surface.MoveTo(pin.Control, pin.X + shift.X, pin.Y + shift.Y);
            }

            _iconsPlaced = false;
            FitAgain();
        }

        private void OnSurfaceFactorChanged(object sender, EventArgs e)
        {
            FitAgain();
        }

        /// <summary>
        /// Fits every text again. Windows makes letters in whole pixels, so a text that just fits at one
        /// window size, or at one place, can be a pixel too wide at another.
        /// </summary>
        private void FitAgain()
        {
            for (int i = 0; i < FigureCount; i++)
            {
                FitFigure(_figures[i]);
            }

            FitCaptions();
            if (_topicShown != null)
            {
                FitTopic();
            }

            if (_linesShown[0] != null)
            {
                FitQuestion();
            }

            if (_choicesShown[0] != null)
            {
                FitChoices();
            }

            if (_pollKnown)
            {
                FitPoll();
            }
        }

        // ================================================================== what the view says

        private void ShowFigures(HostView host)
        {
            ShowFigure(Value, host.QuestionValue, true);
            Colorize(_figures[Value], host.QuestionValueWon ? Palette.Of(RungColor.Won) : Palette.Plain);
            ShowFigure(TopPrize, host.TopPrize, true);
            ShowFigure(QuestionsLeft, host.QuestionsRemaining, true);
            ShowFigure(SafeHaven, host.SafeHavenRemaining, host.SafeHavenVisible);
            ShowFigure(AtRisk, host.AmountAtRisk, true);
            ShowFigure(PlayersLeft, host.PlayersRemaining, true);
            Display(_markCorrect, host.Mark == AnswerMark.Correct);
            Display(_markIncorrect, host.Mark == AnswerMark.Incorrect);
        }

        private void ShowFigure(int which, string text, bool wanted)
        {
            text = OneLine(text);
            if (!string.Equals(text, _figuresShown[which], StringComparison.Ordinal))
            {
                _figuresShown[which] = text;
                SetText(_figures[which], text);
                FitFigure(_figures[which]);
            }

            bool visible = wanted && text.Length > 0;
            Display(_figures[which], visible);
            Display(_captions[which], visible);
        }

        private void ShowClock(string clock, ClockColor color)
        {
            clock = clock ?? string.Empty;
            if (!string.Equals(clock, _clockShown, StringComparison.Ordinal))
            {
                _clockShown = clock;
                SetText(_clock, clock);
                Display(_clock, clock.Length > 0);
            }

            Colorize(_clock, Palette.Of(color));
        }

        private void ShowTopic(string topic)
        {
            topic = OneLine(topic);
            if (!string.Equals(topic, _topicShown, StringComparison.Ordinal))
            {
                _topicShown = topic;
                FitTopic();
                Display(_topic, topic.Length > 0);
            }
        }

        private void ShowQuestion(string[] lines, bool visible)
        {
            bool changed = false;
            bool any = false;
            for (int i = 0; i < LineCount; i++)
            {
                string line = lines != null && i < lines.Length ? OneLine(lines[i]) : string.Empty;
                any |= line.Length > 0;
                if (!string.Equals(line, _linesShown[i], StringComparison.Ordinal))
                {
                    _linesShown[i] = line;
                    changed = true;
                }
            }

            if (changed)
            {
                FitQuestion();
            }

            Display(_question, visible && any);
        }

        private void ShowChoices(HostChoiceView[] choices)
        {
            bool changed = false;
            for (int i = 0; i < ChoiceCount; i++)
            {
                HostChoiceView choice = choices != null && i < choices.Length ? choices[i] : null;
                string text = choice != null ? OneLine(choice.Text) : string.Empty;
                if (!string.Equals(text, _choicesShown[i], StringComparison.Ordinal))
                {
                    _choicesShown[i] = text;
                    changed = true;
                }
            }

            if (changed)
            {
                FitChoices();
            }

            for (int i = 0; i < ChoiceCount; i++)
            {
                HostChoiceView choice = choices != null && i < choices.Length ? choices[i] : null;
                bool visible = choice != null && choice.Visible;
                _choiceLive[i] = visible && choice.Enabled;
                Colorize(_choices[i], Palette.Of(choice != null ? choice.State : ChoiceState.Normal));
                _choices[i].Clickable = _choiceLive[i];
                Display(_choices[i], visible);
            }
        }

        private void ShowLifelines(HostLifelineView[] lifelines)
        {
            for (int i = 0; i < _icons.Length; i++)
            {
                _iconShown[i] = false;
                _iconLive[i] = false;
                _iconHint[i] = string.Empty;
            }

            if (lifelines != null)
            {
                for (int n = 0; n < lifelines.Length; n++)
                {
                    HostLifelineView view = lifelines[n];
                    int i = view != null ? Array.IndexOf(Lifelines, view.Lifeline) : -1;
                    if (i >= 0)
                    {
                        _iconShown[i] = view.Visible;
                        _iconLive[i] = view.Visible && view.Enabled;
                        _iconHint[i] = view.Hint ?? string.Empty;
                    }
                }
            }

            Point?[] places = IconPlaces[_layout];
            bool spare = false;
            for (int i = 0; i < _icons.Length; i++)
            {
                spare |= _iconShown[i] && !places[i].HasValue;
            }

            if (!_iconsPlaced || spare != _iconsSpare)
            {
                for (int i = 0; i < _icons.Length; i++)
                {
                    Point place = !spare && places[i].HasValue ? places[i].Value : SpareIconPlaces[_layout][i];
                    Surface.MoveTo(_icons[i], place.X, place.Y);
                }

                _iconsPlaced = true;
                _iconsSpare = spare;
            }

            for (int i = 0; i < _icons.Length; i++)
            {
                if (!string.Equals(_iconTip[i], _iconHint[i], StringComparison.Ordinal))
                {
                    _iconTip[i] = _iconHint[i];
                    _toolTip.SetToolTip(_icons[i], _iconHint[i]);
                }

                _icons[i].Clickable = _iconLive[i];
                Display(_icons[i], _iconShown[i]);
            }
        }

        private void ShowMainButton(HostView host)
        {
            string caption = host.StepCaption ?? string.Empty;
            _needsVotes = host.NeedsAudienceVotes;
            if (!string.Equals(caption, _captionShown, StringComparison.Ordinal))
            {
                _captionShown = caption;
                SetText(_mainButton, caption);
            }

            if (_stepEnabled != host.StepEnabled)
            {
                _stepEnabled = host.StepEnabled;
                _mainButton.Enabled = host.StepEnabled;
            }

            Display(_mainButton, caption.Length > 0);
        }

        private void ShowPoll(HostView host)
        {
            bool entered = host.PollEntered;
            if (entered && PollChanged(host.PollPercentages, host.PollVotes))
            {
                SetText(_poll, PollLine());
                FitPoll();
            }

            Display(_poll, entered);
            Display(_votesButton, entered && host.PollCanBeCorrected);
        }

        /// <summary>Takes over the numbers of the audience vote; true when they differ from the ones on screen.</summary>
        private bool PollChanged(int[] percentages, int[] votes)
        {
            bool changed = !_pollKnown;
            for (int i = 0; i < ChoiceCount; i++)
            {
                int percent = percentages != null && i < percentages.Length ? percentages[i] : 0;
                int count = votes != null && i < votes.Length ? votes[i] : 0;
                if (percent != _pollPercent[i] || count != _pollVotes[i])
                {
                    _pollPercent[i] = percent;
                    _pollVotes[i] = count;
                    changed = true;
                }
            }

            _pollKnown = true;
            return changed;
        }

        /// <summary>For example "Audience:  A 60% (12)   B 15% (3)   C 20% (4)   D 5% (1)".</summary>
        private string PollLine()
        {
            var line = new StringBuilder("Audience:");
            for (int i = 0; i < ChoiceCount; i++)
            {
                line.Append(i == 0 ? "  " : "   ");
                line.Append((char)('A' + i)).Append(' ');
                line.Append(_pollPercent[i]).Append("% (").Append(_pollVotes[i]).Append(')');
            }

            return line.ToString();
        }

        /// <summary>A text from a question file on a single line: a stray line break must not add a row.</summary>
        private static string OneLine(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            return text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0
                ? text
                : text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
        }

        // ================================================================== fitting long texts

        /// <summary>A figure is 30 point; one longer than a show has is made smaller rather than cut off.</summary>
        private void FitFigure(TextBlock figure)
        {
            Surface.SetFont(figure, FitOnScreen(BigPoints, figure));
        }

        /// <summary>The six captions have one size.</summary>
        private void FitCaptions()
        {
            float points = FitOnScreen(CaptionPoints, _captions);
            for (int i = 0; i < FigureCount; i++)
            {
                Surface.SetFont(_captions[i], points);
            }
        }

        /// <summary>
        /// Makes the audience line as wide as its text and puts the "Correct Votes..." button right behind
        /// it. A line that is longer than its room, as with thousands of votes for every choice in a small
        /// window, is made smaller.
        /// </summary>
        private void FitPoll()
        {
            int x = PollLeft + Shifts[_layout].X;
            int y = PollTop + Shifts[_layout].Y;
            int room = Surface.ToDevice(new Rectangle(x, y, PollRoom, PollHeight)).Width;
            float points = PollPoints;
            while (points > LastResortPoints && _poll.WidthIn(Surface.FontFor(points)) > room)
            {
                points -= TextFit.Step;
            }

            Surface.SetFont(_poll, points);

            // One pixel more than the text needs: the edges of a box are rounded to whole pixels.
            int width = Math.Min(PollRoom, (int)Math.Ceiling((_poll.WidthIn(_poll.Font) + 1) / Surface.Factor));
            Surface.Place(_poll, x, y, width, PollHeight);
            Surface.MoveTo(_votesButton, x + width + VotesButtonGap, y);
        }

        private void FitTopic()
        {
            float points = TextFit.Shrink(_topicShown, BigPoints, SmallestLinePoints, TopicWidth - LabelMargin);
            SetText(_topic, _topicShown);
            Surface.SetFont(_topic, FitOnScreen(points, _topic));
        }

        private void FitQuestion()
        {
            // One common size for the three lines.
            float points = TextFit.ShrinkAll(_linesShown, BigPoints, SmallestLinePoints, LineWidth - LabelMargin);
            SetText(_question, string.Join("\n", _linesShown));
            Surface.SetFont(_question, FitOnScreen(points, _question));
        }

        private void FitChoices()
        {
            // Each choice is laid out on its own (one line, or two when it is long, and up to four at a
            // smaller size when it is longer than that); all four are then drawn at the smallest of the
            // four sizes, so that they look like one set.
            float points = BigPoints;
            for (int i = 0; i < ChoiceCount; i++)
            {
                ChoiceLayout layout = LayOutChoice(_choicesShown[i]);
                points = Math.Min(points, layout.Points);
                SetText(_choices[i], layout.Text);
            }

            points = FitOnScreen(points, _choices);
            Font font = Surface.FontFor(points);
            for (int i = 0; i < ChoiceCount; i++)
            {
                // At some sizes of the window Windows makes the smallest letters wider than their share
                // of the design, and lines that fit there do not fit here: each of them would lose its
                // end. Such a choice is broken again for the letters as they are on this screen, so
                // that only the end of the choice is left out.
                if (points <= LastResortPoints && !_choices[i].Holds(font))
                {
                    SetText(_choices[i], _choices[i].LinesThatFit(_choicesShown[i], font, MostChoiceLines));
                }

                Surface.SetFont(_choices[i], points);
            }
        }

        /// <summary>A choice as it is laid out in its box on this page.</summary>
        private struct ChoiceLayout
        {
            /// <summary>The lines, separated by line breaks.</summary>
            public readonly string Text;

            /// <summary>The size at which the lines fit the box on the design surface.</summary>
            public readonly float Points;

            /// <summary>False when only the beginning of the choice is shown, ending in three dots.</summary>
            public readonly bool Whole;

            public ChoiceLayout(string text, float points, bool whole)
            {
                Text = text;
                Points = points;
                Whole = whole;
            }
        }

        // The Player Screen gives a choice that is too long for two lines up to four at a smaller size
        // (PlayerCanvas.ChoiceRule). This page does the same, so that the host can read what the
        // players read.
        private const int MostChoiceLines = 4;
        private const int ChoiceLayoutsKept = 200;

        private static readonly Dictionary<string, ChoiceLayout> ChoiceLayouts =
            new Dictionary<string, ChoiceLayout>(StringComparer.Ordinal);

        /// <summary>The lines and the size of a choice in its box. Remembered: it is asked at every change of the window.</summary>
        private static ChoiceLayout LayOutChoice(string text)
        {
            text = text ?? string.Empty;
            ChoiceLayout layout;
            if (ChoiceLayouts.TryGetValue(text, out layout))
            {
                return layout;
            }

            float width = ChoiceWidth - ChoiceIndent - LabelMargin - 6;
            float height = ChoiceHeight - 6;

            // One line, or two when it is long ...
            FittedText fitted = TextFit.Layout(text, BigPoints, SmallestChoicePoints, width, height, 2, WrapChoiceBelowPoints);
            bool whole = fitted.LineCount > 1 || TextFit.FitsWidth(fitted.Text, fitted.Points, width);
            if (!whole)
            {
                // ... more lines at a smaller size when it is longer than that ...
                fitted = TextFit.Layout(text, SmallestChoicePoints, LastResortPoints, width, height, MostChoiceLines, float.MaxValue);
                whole = fitted.LineCount > 1 || TextFit.FitsWidth(fitted.Text, fitted.Points, width);
            }

            layout = new ChoiceLayout(fitted.Text, fitted.Points, whole);
            if (!whole)
            {
                // ... and of a text longer than anything a show would use, its beginning: as many lines
                // as the box holds at the smallest size, ending in three dots.
                int lines = Math.Max(1, Math.Min(MostChoiceLines, (int)(height / TextFit.LineHeight(LastResortPoints))));
                bool cut;
                string[] kept = TextFit.Clip(text, lines, line => TextFit.FitsWidth(line, LastResortPoints, width), out cut);
                layout = new ChoiceLayout(string.Join("\r\n", kept), LastResortPoints, !cut);
            }

            if (ChoiceLayouts.Count >= ChoiceLayoutsKept)
            {
                ChoiceLayouts.Clear();
            }

            ChoiceLayouts[text] = layout;
            return layout;
        }

        /// <summary>What was found for a question, and for which letters (see <see cref="HostPage.LastResortLetters.HighestNow"/>).</summary>
        private sealed class Found
        {
            public int Highest;
            public string[] Texts;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Question, Found> CutShort =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Question, Found>();

        /// <summary>
        /// The texts of a question of which this page may show only the beginning: "the topic",
        /// "question line 2", "choice C". The topic and each line of the question have one row here
        /// and a choice up to four lines; what is too long for that even at the smallest size ends in
        /// three dots. A text near the limit is whole at one size of the window and cut at another
        /// (see <see cref="HostPage.LastResortLetters"/>), so each text is measured as the page
        /// measures it with the smallest letters of every size a window can have on the displays
        /// present, and named when it does not fit at one of them. The import page warns the host
        /// with it; it says nothing about which choice is correct.
        /// </summary>
        public static IList<string> TextsCutShort(Question question)
        {
            if (question == null)
            {
                return new string[0];
            }

            Found found = CutShort.GetOrCreateValue(question);
            int highest = LastResortLetters.HighestNow;
            if (found.Texts == null || found.Highest != highest)
            {
                found.Texts = FindTextsCutShort(question);
                found.Highest = highest;
            }

            return found.Texts;
        }

        private static string[] FindTextsCutShort(Question question)
        {
            // FitOnScreen makes a text smaller until it lies inside its box, down to the smallest
            // letters; what does not fit in those is cut. So a text is whole in every window when it
            // fits its box, at the narrowest the box can be, in the smallest letters of every size.
            var cut = new List<string>();
            if (RowMayCut('t', OneLine(question.Topic), TopicWidth))
            {
                cut.Add("the topic");
            }

            for (int i = 0; i < Math.Min(question.Lines.Count, LineCount); i++)
            {
                if (RowMayCut('q', OneLine(question.Lines[i]), LineWidth))
                {
                    cut.Add("question line " + (i + 1));
                }
            }

            for (int i = 0; i < Math.Min(question.Choices.Count, ChoiceCount); i++)
            {
                if (BoxMayCut(OneLine(question.ChoiceLabel((AnswerChoice)i))))
                {
                    cut.Add("choice " + (char)('A' + i));
                }
            }

            return cut.ToArray();
        }

        private const int CutTextsKept = 1000;

        // What was found for a text, by its kind ('t' topic, 'q' line of the question, 'c' choice) and
        // the text: the files of a show are read again when it starts, and are then not measured
        // again. The newest thousand are always at hand: when that many are noted, they are kept
        // aside while the next thousand are noted, and only then forgotten.
        private static Dictionary<string, bool> _cutTexts = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static Dictionary<string, bool> _cutTextsBefore = new Dictionary<string, bool>(StringComparer.Ordinal);
        private static int _cutTextsHighest;

        private static bool Remembered(char kind, string text, Func<bool> find)
        {
            // What was found holds for the letters it was found with.
            int highest = LastResortLetters.HighestNow;
            if (highest != _cutTextsHighest)
            {
                _cutTexts.Clear();
                _cutTextsBefore.Clear();
                _cutTextsHighest = highest;
            }

            string key = kind + text;
            bool cut;
            if (_cutTexts.TryGetValue(key, out cut))
            {
                return cut;
            }

            if (!_cutTextsBefore.TryGetValue(key, out cut))
            {
                cut = find();
            }

            if (_cutTexts.Count >= CutTextsKept)
            {
                _cutTextsBefore = _cutTexts;
                _cutTexts = new Dictionary<string, bool>(StringComparer.Ordinal);
            }

            _cutTexts[key] = cut;
            return cut;
        }

        // The widths of lines in the smallest letters, as TextBlock.WidthOf measures them, added up
        // from the widths of their characters; and the heights of those letters' lines.
        private static readonly LineWidths RuleWidths = new LineWidths(TextBlock.WidthOf);
        private static readonly int[] RuleLineHeights = new int[LastResortLetters.HighestPixels + 1];

        /// <summary>True when the one row of a text (the topic, a line of the question) is too short for it in a window of some size.</summary>
        private static bool RowMayCut(char kind, string text, int designWidth)
        {
            return text.Length > 0 && Remembered(kind, text, () => !LastResortLetters.AtEverySize(
                (font, pixels, smallest, largest) => RuleWidths.Of(text, font, pixels) <= LastResortLetters.Least(designWidth, smallest)));
        }

        /// <summary>True when the box of a choice is too small for it in a window of some size.</summary>
        private static bool BoxMayCut(string text)
        {
            return text.Length > 0 && Remembered('c', text, () =>
            {
                // Too long for its box on the design surface itself.
                if (!LayOutChoice(text).Whole)
                {
                    return true;
                }

                string[] lines = null;
                return !LastResortLetters.AtEverySize((font, pixels, smallest, largest) =>
                {
                    // The room in the box of a choice, as TextBlock.Room finds it.
                    var room = new Size(
                        LastResortLetters.Least(ChoiceWidth, smallest) - (int)Math.Round(ChoiceIndent * largest) - TextBlock.FrameWidth,
                        LastResortLetters.Least(ChoiceHeight, smallest) - 2 * TextBlock.FrameWidth);
                    if (RuleLineHeights[pixels] == 0)
                    {
                        RuleLineHeights[pixels] = Math.Max(1, TextBlock.HeightOf(font));
                    }

                    return TextBlock.HasRoomFor(
                        text, room, MostChoiceLines, RuleLineHeights[pixels], line => RuleWidths.Of(line, font, pixels), ref lines);
                });
            });
        }

        /// <summary>
        /// <see cref="TextFit"/> works on the design surface. Windows draws text a few percent wider than
        /// that at some sizes, so the result is checked against the real boxes at the size of the window
        /// and made smaller in half point steps until every line is inside its box. Text far longer than a
        /// question file should hold ends in an ellipsis at the smallest size rather than run into its
        /// neighbour.
        /// </summary>
        private float FitOnScreen(float points, params TextBlock[] blocks)
        {
            while (points > LastResortPoints && !AllHold(blocks, Surface.FontFor(points)))
            {
                points -= TextFit.Step;
            }

            return Math.Max(points, LastResortPoints);
        }

        private static bool AllHold(TextBlock[] blocks, Font font)
        {
            for (int i = 0; i < blocks.Length; i++)
            {
                if (!blocks[i].Holds(font))
                {
                    return false;
                }
            }

            return true;
        }

        // ================================================================== what the host clicks

        private void OnMainButtonClick(object sender, EventArgs e)
        {
            if (Controller == null)
            {
                return;
            }

            if (_needsVotes)
            {
                AskForVotes(null);
            }
            else
            {
                Advance();
            }
        }

        private void OnCorrectVotesClick(object sender, EventArgs e)
        {
            if (Controller != null && _pollKnown)
            {
                AskForVotes((int[])_pollVotes.Clone());
            }
        }

        private void OnChoiceClick(object sender, MouseEventArgs e)
        {
            int index = Array.IndexOf(_choices, sender as TextBlock);
            ShowController controller = Controller;
            if (e.Button == MouseButtons.Left && controller != null && index >= 0 && _choiceLive[index])
            {
                controller.ChooseAnswer((AnswerChoice)index);
            }
        }

        private void OnLifelineClick(object sender, MouseEventArgs e)
        {
            int index = Array.IndexOf(_icons, sender as LifelineIcon);
            ShowController controller = Controller;
            if (e.Button != MouseButtons.Left || controller == null || index < 0 || !_iconLive[index])
            {
                return;
            }

            // One press is one step, here as on the main button. A second click on a picture carries
            // out the step that follows the lifeline: it restarts the clock after a Pass and after Ask
            // a Friend, and shows that the first answer of a Double Dip was wrong. The two clicks of a
            // double click during which the pointer moved a little arrive as two ordinary presses,
            // and would stop and restart the clock in one gesture - before the next player is seated
            // or the companion is ready. The time is kept for the pictures alone, so that a lifeline
            // asked for right after "Show Choices" is still taken; the four choices have no such
            // guard, so that a slip of the hand can be put right at once.
            if (_sincePicture.IsRunning)
            {
                if (_sincePicture.ElapsedMilliseconds >= Presses.LongestWaitMilliseconds)
                {
                    _sincePicture.Reset();
                }
                else if (Presses.Between(_pictureAt, Presses.MadeAt()) < SecondPressGuardMilliseconds)
                {
                    return;
                }
            }

            // Trust the Computer locks in an answer that the host cannot change, so one click on its
            // picture is not enough: the host is asked first. The clock runs on while the question is
            // open, as it does for every other question the program asks. Should it run out meanwhile,
            // "Yes" still uses the lifeline: the player asked for it in time.
            if (Lifelines[index] == Lifeline.TrustTheComputer)
            {
                if (_askingAboutComputer)
                {
                    return;
                }

                bool use;
                _askingAboutComputer = true;
                try
                {
                    use = ConfirmComputer();
                }
                finally
                {
                    _askingAboutComputer = false;
                }

                if (IsDisposed)
                {
                    return;
                }

                // Two quick taps on Enter answer the question and would then press the main button.
                OnStepDone();
                if (!use || !ReferenceEquals(controller, Controller))
                {
                    return;
                }
            }

            _sincePicture.Restart();
            _pictureAt = Environment.TickCount;
            controller.UseLifeline(Lifelines[index]);

            // The step is over only now (see HostPage.Advance): the time counts from here.
            _pictureAt = Environment.TickCount;
        }

        private bool ConfirmComputer()
        {
            Func<string, bool> ask = ConfirmTrustTheComputer;
            if (ask != null)
            {
                return ask(TrustTheComputerQuestion);
            }

            // "No" is the button under Enter and Space.
            DialogResult answer = MessageBox.Show(
                FindForm(),
                TrustTheComputerQuestion,
                TrustTheComputerTitle,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            return answer == DialogResult.Yes;
        }

        /// <summary>Opens the vote entry and hands the four numbers to the show when the host confirms them.</summary>
        private void AskForVotes(int[] current)
        {
            if (_askingForVotes)
            {
                return;
            }

            _askingForVotes = true;
            try
            {
                using (var dialog = new AudienceVotesDialog())
                {
                    if (current != null)
                    {
                        dialog.Votes = current;
                    }

                    Action<AudienceVotesDialog> opening = VotesDialogOpening;
                    if (opening != null)
                    {
                        opening(dialog);
                    }

                    // The press that opened the entry, made twice, must not press its OK as well: with the
                    // old numbers in the fields the entry would close again at once.
                    OnStepDone();
                    if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
                    {
                        return;
                    }

                    int[] votes = dialog.Votes;
                    ShowController controller = Controller;
                    if (controller != null && votes != null && votes.Length == ChoiceCount)
                    {
                        controller.SubmitAudienceVotes(votes[0], votes[1], votes[2], votes[3]);
                    }
                }
            }
            finally
            {
                _askingForVotes = false;
                if (!IsDisposed)
                {
                    // Two quick taps on Enter close the entry and would then press the button that
                    // opened it once more.
                    OnStepDone();
                }
            }
        }

        // ================================================================== the page's own controls

        /// <summary>How a <see cref="TextBlock"/> looks.</summary>
        private enum Look
        {
            /// <summary>Text on the page and nothing else: the topic, the question.</summary>
            Plain,

            /// <summary>A box with a thin frame, filled with the block's colour: a choice.</summary>
            Framed,

            /// <summary>
            /// One line whose colour lies behind the text only, as on a label that sizes itself; the rest
            /// of the box is room the text may grow into: a figure, a caption, the audience line.
            /// </summary>
            Snug
        }

        /// <summary>A brush of one colour, made when the colour is first asked for and kept until another is.</summary>
        private sealed class Filler : IDisposable
        {
            private SolidBrush _brush;
            private int _argb;

            /// <summary>The brush of a colour. It belongs to the filler.</summary>
            public Brush Of(Color color)
            {
                int argb = color.ToArgb();
                if (_brush == null || _argb != argb)
                {
                    Dispose();
                    _brush = new SolidBrush(color);
                    _argb = argb;
                }

                return _brush;
            }

            /// <summary>Releases the brush.</summary>
            public void Dispose()
            {
                if (_brush != null)
                {
                    _brush.Dispose();
                    _brush = null;
                }
            }
        }

        /// <summary>
        /// Text in a box of fixed size. It is drawn the way a label draws it, but the box never changes with
        /// the text: Windows makes letters in whole pixels, so a label that sizes itself comes out a pixel or
        /// two higher or wider than its share of the design at some window sizes and then lies on its
        /// neighbour. Windows never breaks the lines on its own account either: the lines are the ones the
        /// page hands over. The box cannot take the keyboard focus, so it never shows a focus rectangle,
        /// and a click anywhere inside counts.
        /// </summary>
        private sealed class TextBlock : Control
        {
            private const TextFormatFlags MeasureFlags =
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

            private const TextFormatFlags DrawFlags = MeasureFlags | TextFormatFlags.EndEllipsis;

            /// <summary>Pixels a framed box keeps free of text for its frame, on a side.</summary>
            public const int FrameWidth = 2;

            private static readonly string[] NoLines = new string[0];
            private static readonly Size Unlimited = new Size(int.MaxValue, int.MaxValue);

            private readonly Look _look;
            private readonly int _indent;
            private readonly int _pitch;
            private readonly Filler _filler = new Filler();
            private string[] _lines = NoLines;
            private bool _clickable;

            // What Windows said about the text when it was last asked, and for which font: it is asked
            // once, not at every paint.
            private Font _measured;
            private int _lineHeight;
            private int _textWidth;

            /// <summary>Creates an empty box.</summary>
            /// <param name="look">What is drawn besides the text.</param>
            /// <param name="indent">Design pixels left free before the text.</param>
            /// <param name="pitch">Design pixels from one row to the next, each line centred in its row
            /// from the top of the box down; 0 centres the lines as a block in the box.</param>
            public TextBlock(Look look, int indent, int pitch)
            {
                _look = look;
                _indent = indent;
                _pitch = pitch;
                SetStyle(
                    ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                    true);

                // No double clicks: a click that Windows hands over as the second half of a double
                // click - the one before it was held back, or went to a window that has just closed -
                // is a click on this box like any other.
                SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
                TabStop = false;
                AccessibleRole = AccessibleRole.StaticText;
                BackColor = Palette.Surface;
                ForeColor = Palette.Text;
            }

            /// <summary>True while a click does something: the pointer then turns into a hand.</summary>
            public bool Clickable
            {
                get
                {
                    return _clickable;
                }

                set
                {
                    if (_clickable != value)
                    {
                        _clickable = value;
                        Cursor = value ? Cursors.Hand : Cursors.Default;
                    }
                }
            }

            /// <summary>
            /// The width of the longest line in a font, in device pixels, with the room Windows keeps free
            /// around a text: the width a label that sizes itself would have.
            /// </summary>
            public int WidthIn(Font font)
            {
                int widest = 0;
                for (int i = 0; i < _lines.Length; i++)
                {
                    if (_lines[i].Length > 0)
                    {
                        widest = Math.Max(widest, TextRenderer.MeasureText(_lines[i], font, Unlimited, MeasureFlags).Width);
                    }
                }

                return widest;
            }

            /// <summary>The width of one line in a font, in pixels, as <see cref="WidthIn"/> measures it.</summary>
            public static int WidthOf(string line, Font font)
            {
                return string.IsNullOrEmpty(line) ? 0 : TextRenderer.MeasureText(line, font, Unlimited, MeasureFlags).Width;
            }

            /// <summary>
            /// The lines of a text as this box holds them in a font on this screen: broken between
            /// words, at most <paramref name="mostLines"/> of them and no more than the box is high,
            /// the last ending in three dots where text had to be left out.
            /// </summary>
            public string LinesThatFit(string text, Font font, int mostLines)
            {
                Size room = Room();
                int lines = Math.Max(1, Math.Min(mostLines, room.Height / Math.Max(1, HeightOf(font))));
                bool cut;
                string[] kept = TextFit.Clip(text, lines, line => WidthOf(line, font) <= room.Width, out cut);
                return string.Join("\r\n", kept);
            }

            /// <summary>
            /// True when a box with this room for its text holds the whole of a text in a font: on one
            /// line, or broken between words into at most <paramref name="mostLines"/> lines and no
            /// more than the room is high - as <see cref="LinesThatFit"/> breaks it in the box itself.
            /// </summary>
            /// <param name="text">The text.</param>
            /// <param name="room">The room for the text, in pixels.</param>
            /// <param name="mostLines">The most lines the box may show.</param>
            /// <param name="lineHeight">The height of a line in the font, as <see cref="HeightOf"/> finds it.</param>
            /// <param name="widthOf">The width of a line in the font, as <see cref="WidthOf"/> measures it.</param>
            /// <param name="lines">The lines the whole text was last broken into, for another font or
            /// room, or null; replaced when the text is broken anew here. Where each of those lines
            /// has room, so has the text: a line is broken at the last place that still fits, so no
            /// other way of breaking the text needs fewer lines.</param>
            public static bool HasRoomFor(string text, Size room, int mostLines, int lineHeight, Func<string, int> widthOf, ref string[] lines)
            {
                if (widthOf(text) <= room.Width)
                {
                    return true;
                }

                int most = Math.Max(1, Math.Min(mostLines, room.Height / Math.Max(1, lineHeight)));
                if (lines != null && lines.Length <= most && Array.TrueForAll(lines, line => widthOf(line) <= room.Width))
                {
                    return true;
                }

                bool cut;
                string[] broken = TextFit.Clip(text, most, line => widthOf(line) <= room.Width, out cut);
                if (cut)
                {
                    return false;
                }

                // Only a text that does not end in a blank is surely whole on such lines again.
                lines = text.Length > 0 && !char.IsWhiteSpace(text[text.Length - 1]) ? broken : null;
                return true;
            }

            /// <summary>True when every line, drawn in the font, lies inside the box as it is on screen now.</summary>
            public bool Holds(Font font)
            {
                Size room = Room();
                if (_pitch <= 0 && _lines.Length > 1 && HeightOf(font) * _lines.Length > room.Height)
                {
                    return false;
                }

                return WidthIn(font) <= room.Width;
            }

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                string text = Text;
                _lines = string.IsNullOrEmpty(text) ? NoLines : text.Replace("\r", string.Empty).Split('\n');
                _measured = null;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                if (_look == Look.Snug)
                {
                    // The colour belongs to the text; around it the page shows.
                    e.Graphics.Clear(Palette.Surface);
                }
                else
                {
                    base.OnPaintBackground(e);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Size client = ClientSize;
                if (_look == Look.Framed && client.Width > 1 && client.Height > 1)
                {
                    e.Graphics.DrawRectangle(SystemPens.ControlDark, 0, 0, client.Width - 1, client.Height - 1);
                }

                int count = _lines.Length;
                if (count == 0)
                {
                    return;
                }

                Font font = Font;
                if (!ReferenceEquals(font, _measured))
                {
                    _measured = font;
                    _lineHeight = HeightOf(font);
                    _textWidth = WidthIn(font);
                }

                int lineHeight = _lineHeight;
                float factor = Factor();
                int left = (int)Math.Round(_indent * factor);
                int width = Room().Width;
                Color back = BackColor;
                if (_look == Look.Snug && back.ToArgb() != Palette.Surface.ToArgb())
                {
                    e.Graphics.FillRectangle(_filler.Of(back), left, 0, Math.Min(width, _textWidth), client.Height);
                }

                int row = _pitch > 0 ? Math.Max(1, (int)Math.Round(_pitch * factor)) : lineHeight;
                int top = _pitch > 0 ? 0 : (client.Height - lineHeight * count) / 2;
                for (int i = 0; i < count; i++)
                {
                    if (_lines[i].Length == 0)
                    {
                        continue;
                    }

                    int y = _pitch > 0
                        ? (int)Math.Round(i * _pitch * factor) + (row - lineHeight) / 2
                        : top + i * lineHeight;
                    TextRenderer.DrawText(
                        e.Graphics,
                        _lines[i],
                        font,
                        new Rectangle(left, y, width, lineHeight),
                        ForeColor,
                        DrawFlags);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _filler.Dispose();
                }

                base.Dispose(disposing);
            }

            /// <summary>
            /// The height of a line as Windows draws it. At sizes that are not whole pixels this can be a
            /// pixel or two more than <see cref="Font.Height"/> says, and a line drawn into less would lose
            /// the feet of its g, p and y.
            /// </summary>
            internal static int HeightOf(Font font)
            {
                return Math.Max(font.Height, TextRenderer.MeasureText("Ag", font, Unlimited, MeasureFlags).Height);
            }

            /// <summary>The part of the box the text may use, in device pixels.</summary>
            private Size Room()
            {
                Size client = ClientSize;
                int frame = _look == Look.Framed ? FrameWidth : 0;
                int left = (int)Math.Round(_indent * Factor());
                return new Size(Math.Max(1, client.Width - left - frame), Math.Max(1, client.Height - 2 * frame));
            }

            private float Factor()
            {
                var surface = Parent as DesignSurface;
                return surface != null ? surface.Factor : 1f;
            }
        }

        /// <summary>
        /// The clock: seconds, point and tenths. The original builds it from three labels that lie partly on
        /// top of each other. Drawn as one control it looks the same - the digits in the same places, the
        /// same boxes when it is coloured - but does not depend on which label Windows happens to stack on
        /// top, and it never flickers.
        /// </summary>
        private sealed class ClockFace : Control
        {
            /// <summary>Width on the design surface: room for more digits than a clock of the show has.</summary>
            public const int DesignWidth = 150;

            // Where the point and the tenths begin, in design pixels from the left edge of the seconds
            // (510, 560 and 580 in the original window of Question 1).
            private const int PointLeft = 50;
            private const int TenthsLeft = 70;

            private const TextFormatFlags MeasureFlags =
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;

            private const TextFormatFlags DrawFlags = MeasureFlags | TextFormatFlags.NoClipping;

            private static readonly Size Unlimited = new Size(int.MaxValue, int.MaxValue);

            private readonly Filler _filler = new Filler();
            private string _seconds = string.Empty;
            private string _tenths = string.Empty;
            private bool _pointed;

            /// <summary>Creates a clock that shows nothing yet.</summary>
            public ClockFace()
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

            protected override void OnTextChanged(EventArgs e)
            {
                base.OnTextChanged(e);
                string text = Text ?? string.Empty;
                int dot = text.IndexOf('.');
                _pointed = dot >= 0;
                _seconds = _pointed ? text.Substring(0, dot) : text;
                _tenths = _pointed ? text.Substring(dot + 1) : string.Empty;
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                // The colour of the clock belongs to its boxes only; around them the page shows.
                e.Graphics.Clear(Palette.Surface);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Font font = Font;
                Size client = ClientSize;
                float factor = Factor();
                int pointLeft = (int)Math.Round(PointLeft * factor);
                int tenthsLeft = (int)Math.Round(TenthsLeft * factor);

                // Each part has the width its label had; the part that follows it covered the rest.
                int secondsWidth = _seconds.Length > 0 ? WidthOf(_seconds, font) : 0;
                int pointWidth = _pointed ? WidthOf(".", font) : 0;
                int tenthsWidth = _tenths.Length > 0 ? WidthOf(_tenths, font) : 0;
                if (_pointed)
                {
                    secondsWidth = Math.Min(secondsWidth, pointLeft);
                }

                if (tenthsWidth > 0)
                {
                    pointWidth = Math.Min(pointWidth, tenthsLeft - pointLeft);
                }

                Color back = BackColor;
                if (back.ToArgb() != Palette.Surface.ToArgb())
                {
                    Brush fill = _filler.Of(back);
                    e.Graphics.FillRectangle(fill, 0, 0, secondsWidth, client.Height);
                    e.Graphics.FillRectangle(fill, pointLeft, 0, pointWidth, client.Height);
                    e.Graphics.FillRectangle(fill, tenthsLeft, 0, tenthsWidth, client.Height);
                }

                Color ink = ForeColor;
                if (_seconds.Length > 0)
                {
                    TextRenderer.DrawText(e.Graphics, _seconds, font, new Rectangle(0, 0, client.Width, client.Height), ink, DrawFlags);
                }

                if (_pointed)
                {
                    TextRenderer.DrawText(e.Graphics, ".", font, new Rectangle(pointLeft, 0, client.Width, client.Height), ink, DrawFlags);
                }

                if (_tenths.Length > 0)
                {
                    TextRenderer.DrawText(e.Graphics, _tenths, font, new Rectangle(tenthsLeft, 0, client.Width, client.Height), ink, DrawFlags);
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _filler.Dispose();
                }

                base.Dispose(disposing);
            }

            /// <summary>The width a label gives a text: the text and the room Windows keeps around it.</summary>
            private static int WidthOf(string text, Font font)
            {
                return TextRenderer.MeasureText(text, font, Unlimited, MeasureFlags).Width;
            }

            private float Factor()
            {
                var surface = Parent as DesignSurface;
                return surface != null ? surface.Factor : 1f;
            }
        }

        /// <summary>
        /// A lifeline picture stretched to its box, as in the original, but scaled smoothly: the pictures are
        /// 800 x 600 and the box is a small fraction of that. The scaled picture is kept until the box
        /// changes size.
        /// </summary>
        private sealed class LifelineIcon : Control
        {
            private readonly Image _picture;
            private readonly string _name;
            private Bitmap _scaled;
            private Size _scaledFor;
            private bool _clickable;

            /// <summary>Creates the picture of one lifeline.</summary>
            /// <param name="picture">The picture; it belongs to the page. Null draws a labelled box.</param>
            /// <param name="name">Name of the lifeline, shown when there is no picture.</param>
            public LifelineIcon(Image picture, string name)
            {
                _picture = picture;
                _name = name;
                SetStyle(
                    ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                    true);

                // No double clicks, as for the choices: the second half of a double click is a click.
                SetStyle(ControlStyles.Selectable | ControlStyles.StandardDoubleClick, false);
                TabStop = false;
                BackColor = Palette.Surface;
                ForeColor = Palette.Text;
                AccessibleName = name;
            }

            /// <summary>True while a click does something: the pointer then turns into a hand.</summary>
            public bool Clickable
            {
                get
                {
                    return _clickable;
                }

                set
                {
                    if (_clickable != value)
                    {
                        _clickable = value;
                        Cursor = value ? Cursors.Hand : Cursors.Default;
                    }
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Size size = ClientSize;
                if (size.Width <= 0 || size.Height <= 0)
                {
                    return;
                }

                if (size != _scaledFor)
                {
                    DropScaled();
                    _scaled = Scale(size);
                    _scaledFor = size;
                }

                if (_scaled != null)
                {
                    e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    e.Graphics.DrawImage(
                        _scaled,
                        new Rectangle(Point.Empty, size),
                        0,
                        0,
                        size.Width,
                        size.Height,
                        GraphicsUnit.Pixel);
                    return;
                }

                // No picture: a plain box with the lifeline's name still shows where to click.
                e.Graphics.DrawRectangle(SystemPens.ControlDark, 0, 0, size.Width - 1, size.Height - 1);
                TextRenderer.DrawText(
                    e.Graphics,
                    _name,
                    Font,
                    new Rectangle(Point.Empty, size),
                    ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak
                    | TextFormatFlags.NoPrefix);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    DropScaled();
                }

                base.Dispose(disposing);
            }

            private Bitmap Scale(Size size)
            {
                if (_picture == null)
                {
                    return null;
                }

                Bitmap bitmap = null;
                try
                {
                    bitmap = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                    using (Graphics graphics = Graphics.FromImage(bitmap))
                    using (var attributes = new ImageAttributes())
                    {
                        // Without this the smooth scaling lets the background shine through at the edges.
                        attributes.SetWrapMode(WrapMode.TileFlipXY);
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.CompositingQuality = CompositingQuality.HighQuality;
                        graphics.Clear(BackColor);
                        graphics.DrawImage(
                            _picture,
                            new Rectangle(Point.Empty, size),
                            0,
                            0,
                            _picture.Width,
                            _picture.Height,
                            GraphicsUnit.Pixel,
                            attributes);
                    }

                    return bitmap;
                }
                catch (Exception ex) when (ex is ExternalException || ex is ArgumentException
                                           || ex is InvalidOperationException || ex is OutOfMemoryException)
                {
                    // A picture that cannot be drawn must not stop the show: the labelled box is drawn instead.
                    if (bitmap != null)
                    {
                        bitmap.Dispose();
                    }

                    return null;
                }
            }

            private void DropScaled()
            {
                if (_scaled != null)
                {
                    _scaled.Dispose();
                    _scaled = null;
                }

                _scaledFor = Size.Empty;
            }
        }
    }
}
