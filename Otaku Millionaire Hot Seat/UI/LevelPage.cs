using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Show;
using Resources = Otaku_Millionaire_Hot_Seat.Properties.Resources;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The money tree screen shown before each of the four levels: the main button, the money tree or the
    /// topic list and the lifeline icons as the Player Screen shows them, the rules of the level and, on
    /// Level 4, the Second Chance button.
    /// </summary>
    /// <remarks>
    /// The original game had one window per level and the four are laid out differently. This page arranges
    /// itself like the window of the level in <see cref="HostView.Level"/>. It decides nothing about the
    /// game: it shows what the two views say and passes the clicks on to the <see cref="ShowController"/>.
    /// </remarks>
    public sealed class LevelPage : HostPage
    {
        /// <summary>Where the controls of one of the four original money tree windows are, in design pixels.</summary>
        private sealed class LevelLayout
        {
            /// <summary>The three places of the main button: first, middle and last button of the original.</summary>
            public readonly Point[] Buttons;
            public readonly Point PassIcon;
            public readonly Point AudienceIcon;
            public readonly Point FriendIcon;
            public readonly Point TrustIcon;
            public readonly Point DoubleDipIcon;

            /// <summary>The "Level 2:" caption above the rules.</summary>
            public readonly Point Caption;
            public readonly float CaptionPoints;
            public readonly Point Rules;
            public readonly float RulesPoints;

            /// <summary>The rules must end above this line.</summary>
            public readonly int RulesBottom;

            /// <summary>How far the whole money tree is moved from where it is on the Level 1 window.</summary>
            public readonly Size TreeShift;

            public LevelLayout(
                Point[] buttons,
                Point passIcon,
                Point audienceIcon,
                Point friendIcon,
                Point trustIcon,
                Point doubleDipIcon,
                Point caption,
                float captionPoints,
                Point rules,
                float rulesPoints,
                int rulesBottom,
                Size treeShift)
            {
                Buttons = buttons;
                PassIcon = passIcon;
                AudienceIcon = audienceIcon;
                FriendIcon = friendIcon;
                TrustIcon = trustIcon;
                DoubleDipIcon = doubleDipIcon;
                Caption = caption;
                CaptionPoints = captionPoints;
                Rules = rules;
                RulesPoints = rulesPoints;
                RulesBottom = rulesBottom;
                TreeShift = treeShift;
            }
        }

        private const int LevelCount = 4;
        private const int SecondChanceLevel = 4;
        private const int RowCount = 15;

        /// <summary>
        /// Height of a row of the money tree: a line of text of the original. The rows follow each other
        /// at this distance (at 36 between the tenth and the eleventh).
        /// </summary>
        private const int RowPitch = 33;

        /// <summary>Left edge of the money tree on the Level 1 window.</summary>
        private const int TreeLeft = 958;

        /// <summary>Topics end before this line, a little inside the right edge of the surface.</summary>
        private const int RightEdge = DesignSurface.DesignWidth - 8;

        /// <summary>Free space kept between the texts on the left and the money tree.</summary>
        private const int ColumnGap = 12;

        private const int ButtonHeight = 126;
        private const int IconWidth = 100;
        private const int IconHeight = 50;
        private const int DetailLeft = 67;
        private const int DetailTop = 230;
        private const int SecondChanceLeft = 128;
        private const int SecondChanceTop = 524;
        private const int SecondChanceWidth = 520;
        private const int SecondChanceHeight = 86;

        /// <summary>Amounts and topics, as in the original.</summary>
        private const float TreePoints = 21.75f;

        /// <summary>The smallest size a topic is shrunk to before it is broken into two lines.</summary>
        private const float SmallestTopicPoints = 9f;

        /// <summary>
        /// The smallest size of a topic that does not fit one line of 9 point: on two lines, as on the
        /// Player Screen's money tree. One that needs less ends in three dots instead.
        /// </summary>
        private const float SmallestWrappedPoints = 6f;

        private const string Dots = "...";

        /// <summary>The general rules of Level 1, as in the original.</summary>
        private const float DetailPoints = 21.75f;

        /// <summary>The buttons of the original money tree windows have no font of their own: 8.25 point.</summary>
        private const float ButtonPoints = 8.25f;

        /// <summary>No text is stepped down further than this to make it fit the real screen.</summary>
        private const float LowestPoints = 6f;

        /// <summary>The allowance <see cref="TextFit"/> itself makes when it compares a text with a width.</summary>
        private const float FitSafety = 1.04f;

        /// <summary>How a label of this page measures its own text (it never shows "&amp;" as an underline).</summary>
        private const TextFormatFlags LabelFlags =
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix;

        private const string SecondChanceTitle = "Second Chance";

        /// <summary>Widths of the first, the middle and the last button of the original windows.</summary>
        private static readonly int[] ButtonWidths = { 240, 238, 251 };

        /// <summary>Money01 to Money15 on the Level 1 window, bottom row first.</summary>
        private static readonly Point[] AmountPlaces =
        {
            new Point(959, 607), new Point(959, 574), new Point(959, 541), new Point(959, 508), new Point(958, 475),
            new Point(958, 442), new Point(962, 409), new Point(964, 376), new Point(961, 343), new Point(958, 310),
            new Point(961, 274), new Point(962, 241), new Point(962, 208), new Point(958, 175), new Point(958, 142)
        };

        /// <summary>Topic01 to Topic15 on the Level 1 window, bottom row first.</summary>
        private static readonly Point[] TopicPlaces =
        {
            new Point(958, 607), new Point(958, 574), new Point(965, 541), new Point(961, 508), new Point(965, 475),
            new Point(965, 442), new Point(964, 409), new Point(963, 376), new Point(965, 343), new Point(961, 310),
            new Point(964, 274), new Point(965, 241), new Point(963, 208), new Point(963, 175), new Point(963, 142)
        };

        private static readonly LevelLayout[] Layouts =
        {
            // The original Level 1 money tree window. Pass and Ask the Audience share one place.
            new LevelLayout(
                buttons: new[] { new Point(49, 72), new Point(295, 72), new Point(539, 72) },
                passIcon: new Point(825, 72),
                audienceIcon: new Point(825, 72),
                friendIcon: new Point(940, 72),
                trustIcon: new Point(1046, 72),
                doubleDipIcon: new Point(1152, 72),
                caption: new Point(74, 560),
                captionPoints: 18f,
                rules: new Point(74, 589),
                rulesPoints: 18f,
                rulesBottom: DesignSurface.DesignHeight,
                treeShift: new Size(0, 0)),

            // The original Level 2 money tree window. It has no Ask the Audience picture (that lifeline starts on
            // Level 3); should the view ever ask for it, it takes the place of Pass as on Level 1.
            new LevelLayout(
                buttons: new[] { new Point(40, 68), new Point(286, 68), new Point(530, 68) },
                passIcon: new Point(811, 68),
                audienceIcon: new Point(811, 68),
                friendIcon: new Point(926, 68),
                trustIcon: new Point(1032, 68),
                doubleDipIcon: new Point(1138, 68),
                caption: new Point(65, 236),
                captionPoints: 36f,
                rules: new Point(65, 308),
                rulesPoints: 36f,
                rulesBottom: DesignSurface.DesignHeight,
                treeShift: new Size(-27, -4)),

            // The original Level 3 money tree window. It has no Pass picture (the Pass ends with Level 2); should the
            // view ever ask for it, it takes the place of Ask the Audience.
            new LevelLayout(
                buttons: new[] { new Point(22, 64), new Point(268, 64), new Point(512, 64) },
                passIcon: new Point(802, 64),
                audienceIcon: new Point(802, 64),
                friendIcon: new Point(908, 64),
                trustIcon: new Point(1014, 64),
                doubleDipIcon: new Point(1120, 64),
                caption: new Point(12, 234),
                captionPoints: 36f,
                rules: new Point(12, 303),
                rulesPoints: 36f,
                rulesBottom: DesignSurface.DesignHeight,
                treeShift: new Size(-67, -7)),

            // The original Level 4 money tree window. The rules are smaller here and the Second Chance button sits
            // below them. It has no Pass and no Trust the Computer picture (neither can be used on
            // Question 15); should the view ever ask for them, Pass takes the place of Ask the Audience
            // and Trust the Computer the next free place after Double Dip.
            new LevelLayout(
                buttons: new[] { new Point(21, 43), new Point(267, 43), new Point(511, 43) },
                passIcon: new Point(802, 44),
                audienceIcon: new Point(802, 44),
                friendIcon: new Point(917, 44),
                trustIcon: new Point(1149, 44),
                doubleDipIcon: new Point(1033, 44),
                caption: new Point(11, 213),
                captionPoints: 36f,
                rules: new Point(14, 282),
                rulesPoints: 26.25f,
                rulesBottom: SecondChanceTop - 8,
                treeShift: new Size(-158, -15))
        };

        private static readonly HostView NoHost = new HostView();
        private static readonly PlayerView NoPlayer = new PlayerView();
        private static readonly RungView[] NoRungs = new RungView[0];

        /// <summary>Kept in <see cref="Control.Tag"/> of every control the page has made visible.</summary>
        private static readonly object ShownMark = new object();

        private readonly Image[] _images;
        private readonly Button _step;
        private readonly Button _secondChance;
        private readonly PictureBox _pass;
        private readonly PictureBox _audience;
        private readonly PictureBox _friend;
        private readonly PictureBox _trust;
        private readonly PictureBox _doubleDip;
        private readonly Label _caption;
        private readonly Label _rules;
        private readonly Label _detail;

        /// <summary>The fifteen rows of the money tree, bottom row first. A row shows its amount or its topic.</summary>
        private readonly Label[] _rows = new Label[RowCount];

        /// <summary>The level and the button place the controls are arranged for.</summary>
        private int _level = 1;
        private int _slot;
        private bool _stepEnabled = true;

        /// <summary>The views of the last <see cref="Render"/>, to show them again when the window is resized.</summary>
        private HostView _host;
        private PlayerView _player;

        /// <summary>Counts up when the level or the size of the window changes: every text is then fitted again.</summary>
        private int _fitVersion;
        private readonly string[] _rowText = new string[RowCount];
        private readonly bool[] _rowIsTopic = new bool[RowCount];
        private readonly bool[] _rowBold = new bool[RowCount];
        private readonly int[] _rowVersion = new int[RowCount];

        /// <summary>The largest size at which a line of text is no higher than a row, at the present size of the window.</summary>
        private float _rowPoints = TreePoints;
        private int _rowPointsVersion = -1;
        private string _captionText;
        private string _rulesText;
        private int _rulesVersion = -1;
        private string _detailText;
        private int _detailVersion = -1;

        /// <summary>What the Second Chance pays and what Question 15 pays without it, as last read from the hint.</summary>
        private string _offerPrize = string.Empty;
        private string _offerNormal = string.Empty;
        private bool _asking;

        /// <summary>Creates the page with nothing on it yet; <see cref="Render"/> fills it.</summary>
        public LevelPage()
        {
            _images = new Image[]
            {
                Resources.PassLifeline,
                Resources.AskTheAudienceLifeline,
                Resources.AskAFriendLifeline,
                Resources.TrustTheComputerLifeline,
                Resources.DoubleDipLifeline
            };

            LevelLayout layout = Layouts[0];

            // No two controls of the page ever share a pixel, so the order they are made in does not matter.
            _step = AddButton(
                string.Empty, layout.Buttons[0].X, layout.Buttons[0].Y, ButtonWidths[0], ButtonHeight, ButtonPoints, OnStepClick);
            _step.Name = "StepButton";
            _secondChance = AddButton(
                SecondChanceTitle, SecondChanceLeft, SecondChanceTop, SecondChanceWidth, SecondChanceHeight, ButtonPoints, OnSecondChanceClick);
            _secondChance.Name = "SecondChanceButton";

            _pass = AddIcon(_images[0], layout.PassIcon, "PassIcon");
            _audience = AddIcon(_images[1], layout.AudienceIcon, "AskTheAudienceIcon");
            _friend = AddIcon(_images[2], layout.FriendIcon, "AskAFriendIcon");
            _trust = AddIcon(_images[3], layout.TrustIcon, "TrustTheComputerIcon");
            _doubleDip = AddIcon(_images[4], layout.DoubleDipIcon, "DoubleDipIcon");

            _detail = AddLabel(string.Empty, DetailLeft, DetailTop, DetailPoints);
            _detail.Name = "GeneralRules";
            _caption = AddLabel(string.Empty, layout.Caption.X, layout.Caption.Y, layout.CaptionPoints);
            _caption.Name = "LevelLabel";
            _rules = AddLabel(string.Empty, layout.Rules.X, layout.Rules.Y, layout.RulesPoints);
            _rules.Name = "LevelRules";

            // The money tree. The original has a label for the amount and one for the topic of every row
            // and shows one or the other; here one label per row shows either. Its box is set by the page
            // (see PlaceRow), so it does not size itself.
            for (int row = 0; row < RowCount; row++)
            {
                _rows[row] = AddBox(
                    string.Empty, AmountPlaces[row].X, AmountPlaces[row].Y, 1, RowPitch, TreePoints, ContentAlignment.TopLeft);
                _rows[row].Name = "Row" + (row + 1).ToString("00");
            }

            // Nothing is on screen before the first Render.
            foreach (Control control in Surface.Controls)
            {
                control.Visible = false;
            }

            Surface.FactorChanged += OnFactorChanged;
        }

        /// <summary>
        /// Asks the host whether the Second Chance is really taken, given the question to ask. Null (the
        /// default) asks with a Yes/No box. A test or a preview program can answer here instead, so that no
        /// box waits for a click.
        /// </summary>
        internal Func<string, bool> ConfirmSecondChance { get; set; }

        /// <summary>The keyboard belongs on the button of the next step.</summary>
        public override Control KeyboardHome
        {
            get { return _step; }
        }

        /// <summary>
        /// Shows the money tree screen as the two views describe it. Only what changed since the last call
        /// is touched, so it can be called many times a second.
        /// </summary>
        /// <param name="host">What the host's screen shows; null is treated as an empty view.</param>
        /// <param name="player">What the Player Screen shows (money tree, topics, lifeline icons); null is
        /// treated as an empty view.</param>
        public override void Render(HostView host, PlayerView player)
        {
            if (IsDisposed)
            {
                return;
            }

            host = host ?? NoHost;
            player = player ?? NoPlayer;
            _host = host;
            _player = player;

            int level = Math.Max(1, Math.Min(LevelCount, host.Level));
            int slot = Math.Max(0, Math.Min(ButtonWidths.Length - 1, host.StepSlot));
            Arrange(level, slot);
            LevelLayout layout = Layouts[level - 1];

            RememberOffer(host);
            RenderButtons(host, level);
            RenderIcons(player);
            RenderTree(player, layout);
            RenderTexts(host, level, layout);
        }

        /// <summary>Releases the lifeline pictures.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Surface.FactorChanged -= OnFactorChanged;
            }

            base.Dispose(disposing);

            if (disposing)
            {
                foreach (Image image in _images)
                {
                    if (image != null)
                    {
                        image.Dispose();
                    }
                }
            }
        }

        private PictureBox AddIcon(Image image, Point place, string name)
        {
            PictureBox icon = AddPicture(image, place.X, place.Y, IconWidth, IconHeight);
            icon.Name = name;
            return icon;
        }

        // ------------------------------------------------------------------ the layout of the level

        /// <summary>Moves the controls to where the window of the level has them. Does nothing when they are there.</summary>
        private void Arrange(int level, int slot)
        {
            if (level == _level && slot == _slot)
            {
                return;
            }

            LevelLayout layout = Layouts[level - 1];
            Surface.SuspendLayout();
            try
            {
                Point button = layout.Buttons[slot];
                Surface.Place(_step, button.X, button.Y, ButtonWidths[slot], ButtonHeight);

                if (level != _level)
                {
                    Surface.MoveTo(_pass, layout.PassIcon.X, layout.PassIcon.Y);
                    Surface.MoveTo(_audience, layout.AudienceIcon.X, layout.AudienceIcon.Y);
                    Surface.MoveTo(_friend, layout.FriendIcon.X, layout.FriendIcon.Y);
                    Surface.MoveTo(_trust, layout.TrustIcon.X, layout.TrustIcon.Y);
                    Surface.MoveTo(_doubleDip, layout.DoubleDipIcon.X, layout.DoubleDipIcon.Y);
                    Surface.MoveTo(_caption, layout.Caption.X, layout.Caption.Y);
                    Surface.MoveTo(_rules, layout.Rules.X, layout.Rules.Y);

                    // The money tree stands elsewhere and the room for the texts differs from level to
                    // level: every row and every text is fitted and placed again.
                    _fitVersion++;
                }
            }
            finally
            {
                Surface.ResumeLayout(true);
            }

            _level = level;
            _slot = slot;
        }

        private void OnFactorChanged(object sender, EventArgs e)
        {
            // Fonts are whole pixels on the screen, so a text that fitted at the old size of the window
            // need not fit at the new one.
            _fitVersion++;
            if (_host != null)
            {
                Render(_host, _player);
            }
        }

        // ------------------------------------------------------------------ the buttons

        private void RenderButtons(HostView host, int level)
        {
            string caption = host.StepCaption ?? string.Empty;
            SetText(_step, caption);
            if (host.StepEnabled != _stepEnabled)
            {
                _stepEnabled = host.StepEnabled;
                _step.Enabled = _stepEnabled;
            }

            SetShown(_step, caption.Length > 0);

            bool offered = level == SecondChanceLevel && host.SecondChanceVisible;
            if (offered)
            {
                SetText(_secondChance, string.IsNullOrEmpty(host.SecondChanceCaption) ? SecondChanceTitle : host.SecondChanceCaption);
            }

            SetShown(_secondChance, offered);
        }

        private void OnStepClick(object sender, EventArgs e)
        {
            Advance();
        }

        private void OnSecondChanceClick(object sender, EventArgs e)
        {
            ShowController controller = Controller;
            if (controller == null || _asking || _host == null || !_host.SecondChanceVisible)
            {
                return;
            }

            bool taken;
            _asking = true;
            try
            {
                taken = Confirm(SecondChanceQuestion());
            }
            finally
            {
                _asking = false;
            }

            if (IsDisposed)
            {
                // The page was closed while the question was open: nothing is taken.
                return;
            }

            // Two quick taps on Enter answer the question and would then press the main button, which
            // has the keyboard again: "Start Level 4" would skip the Level 4 rules.
            OnStepDone();
            if (taken)
            {
                controller.TakeSecondChance();
            }
        }

        private bool Confirm(string question)
        {
            Func<string, bool> ask = ConfirmSecondChance;
            if (ask != null)
            {
                return ask(question);
            }

            // "No" is the button under Enter and Space: the step cannot be taken back.
            DialogResult answer = MessageBox.Show(
                FindForm(),
                question,
                SecondChanceTitle,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);
            return answer == DialogResult.Yes;
        }

        private string SecondChanceQuestion()
        {
            string stake = _offerPrize.Length > 0 && _offerNormal.Length > 0
                ? "Question 15 will be played for " + _offerPrize + " instead of " + _offerNormal + ", with no lifelines."
                : "Question 15 will be played for the Second Chance prize, with no lifelines.";
            return "Take the Second Chance?" + Environment.NewLine + Environment.NewLine
                   + stake + Environment.NewLine + Environment.NewLine
                   + "This cannot be undone.";
        }

        /// <summary>
        /// Keeps the two amounts of the Second Chance (what Question 15 is played for with and without it) as
        /// the view states them while the Second Chance is offered.
        /// </summary>
        private void RememberOffer(HostView host)
        {
            bool offered = host.Level == SecondChanceLevel && host.SecondChanceVisible;
            _offerPrize = offered ? host.SecondChancePrize ?? string.Empty : string.Empty;
            _offerNormal = offered ? host.SecondChanceNormalPrize ?? string.Empty : string.Empty;
        }

        // ------------------------------------------------------------------ lifeline icons and money tree

        private void RenderIcons(PlayerView player)
        {
            // Pass and Ask the Audience share one place; the game never hands out both at once.
            SetShown(_pass, player.PassIcon && !player.AskTheAudienceIcon);
            SetShown(_audience, player.AskTheAudienceIcon);
            SetShown(_friend, player.AskAFriendIcon);
            SetShown(_trust, player.TrustTheComputerIcon);
            SetShown(_doubleDip, player.DoubleDipIcon);
        }

        private void RenderTree(PlayerView player, LevelLayout layout)
        {
            RungView[] rungs = player.Rungs ?? NoRungs;
            bool topics = player.TreeVisible && player.TopicsVisible;
            bool amounts = player.TreeVisible && !player.TopicsVisible;

            for (int row = 0; row < RowCount; row++)
            {
                RungView rung = row < rungs.Length ? rungs[row] : null;
                Label label = _rows[row];
                bool shown = false;
                if (rung != null && topics && !string.IsNullOrEmpty(rung.Topic))
                {
                    RenderRow(row, label, rung.Topic, true, false, layout);
                    Colorize(label, Palette.Of(rung.TopicColor));
                    shown = true;
                }
                else if (rung != null && amounts && rung.AmountVisible && !string.IsNullOrEmpty(rung.Amount))
                {
                    RenderRow(row, label, rung.Amount, false, rung.Bold, layout);
                    Colorize(label, Palette.Of(rung.Color));
                    shown = true;
                }

                SetShown(label, shown);
            }
        }

        /// <summary>Gives a row its text, the size of the text and its box. Does nothing when the row has them.</summary>
        private void RenderRow(int row, Label label, string text, bool topic, bool bold, LevelLayout layout)
        {
            if (_rowVersion[row] == _fitVersion
                && _rowIsTopic[row] == topic
                && _rowBold[row] == bold
                && string.Equals(_rowText[row], text, StringComparison.Ordinal))
            {
                return;
            }

            _rowText[row] = text;
            _rowIsTopic[row] = topic;
            _rowBold[row] = bold;
            _rowVersion[row] = _fitVersion;

            Rectangle room = RowRoom(topic ? TopicPlaces[row] : AmountPlaces[row], layout);
            Size limit = RowLimit(room);
            FontStyle style = bold ? FontStyle.Bold : FontStyle.Regular;
            float points;
            if (topic)
            {
                points = FitTopic(label, text, room, limit);
            }
            else
            {
                SetText(label, text);
                points = FitOnScreen(label, RowPoints(limit.Height), style, LowestPoints, limit);
            }

            PlaceRow(label, room, points, style, !topic);
        }

        /// <summary>
        /// The room of a row of the money tree: from the place of its label to the right edge of the
        /// surface, and as high as a line of text of the original.
        /// </summary>
        /// <remarks>
        /// An amount or a topic never leaves its row, not even by a pixel. In the original a line of text is
        /// exactly as high as a row. At other window sizes Windows makes it a pixel or two higher than its
        /// share of the screen; rows that kept their size would then cover each other's edges, and a letter
        /// with an accent, which reaches the very top of its line, would lose the accent to the row above.
        /// </remarks>
        private static Rectangle RowRoom(Point place, LevelLayout layout)
        {
            int left = place.X + layout.TreeShift.Width;
            int top = place.Y + layout.TreeShift.Height;
            return Rectangle.FromLTRB(left, top, RightEdge, top + RowPitch);
        }

        /// <summary>
        /// The room of a row in pixels of the screen. A row of, say, 23.5 pixels is 23 or 24 high there;
        /// every row is taken as the lower of the two, so that all rows get the same size of text.
        /// </summary>
        private Size RowLimit(Rectangle room)
        {
            return new Size(Surface.ToDevice(room).Width, Math.Max(1, (int)Math.Floor(RowPitch * Surface.Factor)));
        }

        /// <summary>
        /// The size of the original, or the largest size below it at which a line of text is no higher than
        /// a row is on this screen. Found once for every size of the window.
        /// </summary>
        private float RowPoints(int rowHeight)
        {
            if (_rowPointsVersion != _fitVersion)
            {
                float points = TreePoints;
                while (points > LowestPoints && Measure("0", points, FontStyle.Regular).Height > rowHeight)
                {
                    points = Smaller(points, LowestPoints);
                }

                _rowPoints = points;
                _rowPointsVersion = _fitVersion;
            }

            return _rowPoints;
        }

        /// <summary>Gives the label a topic in the largest form that stays inside its row; returns the size of the text.</summary>
        private float FitTopic(Label label, string topic, Rectangle room, Size limit)
        {
            // On one line, shrunk as far as 9 point.
            SetText(label, topic);
            float wanted = Math.Min(TextFit.Shrink(topic, TreePoints, SmallestTopicPoints, room.Width), RowPoints(limit.Height));
            float points = FitOnScreen(label, wanted, FontStyle.Regular, SmallestTopicPoints, limit);
            if (Fits(label.PreferredSize, limit))
            {
                return points;
            }

            // Too long for that: broken between words into two lines, in letters as small as 6 point -
            // or, a single long word, on one line of such letters. (Also a topic that the design
            // surface holds on one line of 9 point and this screen does not: its letters get
            // smaller step by step from there, not all at once.)
            FittedText wrapped = TextFit.Layout(topic, TreePoints, SmallestWrappedPoints, room.Width, room.Height, 2, TreePoints);
            SetText(label, wrapped.Text);
            points = FitOnScreen(label, wrapped.Points, FontStyle.Regular, SmallestWrappedPoints, limit);
            if (Fits(label.PreferredSize, limit))
            {
                return points;
            }

            // Too long even for that, or for the letters as Windows makes them at this size of the
            // window: as much of it as the row holds in the smallest letters, ending in three dots.
            if (ClipOnScreen(label, topic, limit))
            {
                return SmallestWrappedPoints;
            }

            // Not even that: its beginning and three dots on one line, so that the edge of the window
            // never cuts a topic off in the middle of a letter.
            ShortenOnScreen(label, topic, room.Width, limit);
            return SmallestTopicPoints;
        }

        /// <summary>
        /// Shows as much of a topic as its row holds in the smallest letters, on up to two lines, the
        /// last ending in three dots. Broken and measured with the letters as they are on this screen.
        /// False when the row does not even hold that.
        /// </summary>
        private bool ClipOnScreen(Label label, string topic, Size limit)
        {
            int lineHeight = Math.Max(1, Measure("Ag", SmallestWrappedPoints, FontStyle.Regular).Height);
            for (int lines = Math.Max(1, Math.Min(2, limit.Height / lineHeight)); lines >= 1; lines--)
            {
                bool cut;
                string[] kept = TextFit.Clip(
                    topic,
                    lines,
                    line => Measure(line, SmallestWrappedPoints, FontStyle.Regular).Width <= limit.Width,
                    out cut);
                SetText(label, string.Join("\r\n", kept));
                Surface.SetFont(label, SmallestWrappedPoints);
                if (Fits(label.PreferredSize, limit))
                {
                    return true;
                }
            }

            return false;
        }

        private const int CutTopicsKept = 200;

        private static readonly Dictionary<string, bool> CutTopics = new Dictionary<string, bool>(StringComparer.Ordinal);

        // The letters the remembered answers were found with (LastResortLetters.HighestNow).
        private static int _cutTopicsHighest;

        // The height of a line of a label in the smallest letters of every size, by their height in pixels.
        private static readonly int[] LineHeights = new int[LastResortLetters.HighestPixels + 1];

        // The widths of lines in those letters, as a label measures them, added up from the widths
        // of their characters.
        private static readonly LineWidths TopicWidths = new LineWidths((line, font) => MeasureLabel(line, font).Width);

        /// <summary>
        /// True when the money tree of this page may show only the beginning of a topic: in a window
        /// of some size it is too long for two lines of the smallest letters in the narrowest row of
        /// the tree (see <see cref="HostPage.LastResortLetters"/>). The import page warns the host
        /// with it. Remembered: the import page asks at every change of its list.
        /// </summary>
        internal static bool MayCutTopic(string topic)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                return false;
            }

            int highestNow = LastResortLetters.HighestNow;
            if (highestNow != _cutTopicsHighest)
            {
                CutTopics.Clear();
                _cutTopicsHighest = highestNow;
            }

            bool cut;
            if (CutTopics.TryGetValue(topic, out cut))
            {
                return cut;
            }

            // The tree of Level 1 stands furthest to the right; its rows begin at slightly different places.
            int left = 0;
            for (int row = 0; row < TopicPlaces.Length; row++)
            {
                left = Math.Max(left, TopicPlaces[row].X);
            }

            int shift = int.MinValue;
            for (int i = 0; i < Layouts.Length; i++)
            {
                shift = Math.Max(shift, Layouts[i].TreeShift.Width);
            }

            // FitTopic shows a topic whole whenever its row holds it in two lines of the smallest
            // letters, broken as ClipOnScreen breaks it. So it is whole in every window when it fits
            // the row, at the smallest the row can be, in the smallest letters of every size.
            int width = RightEdge - left - shift;
            bool endsInBlank = char.IsWhiteSpace(topic[topic.Length - 1]);
            string[] lines = null;
            cut = !LastResortLetters.AtEverySize((font, pixels, smallest, largest) =>
            {
                var limit = new Size(LastResortLetters.Least(width, smallest), Math.Max(1, (int)Math.Floor(RowPitch * smallest)));
                if (LineHeights[pixels] == 0)
                {
                    LineHeights[pixels] = Math.Max(1, MeasureLabel("Ag", font).Height);
                }

                int lineHeight = LineHeights[pixels];

                // On one line.
                if (lineHeight <= limit.Height && TopicWidths.Of(topic, font, pixels) <= limit.Width)
                {
                    return true;
                }

                // On the lines it was broken into in other letters. A line is broken at the last
                // place that still fits, so no other way of breaking the topic needs fewer lines.
                int most = Math.Max(1, Math.Min(2, limit.Height / lineHeight));
                if (lines != null && lines.Length <= most
                    && Array.TrueForAll(lines, line => TopicWidths.Of(line, font, pixels) <= limit.Width))
                {
                    return true;
                }

                bool shortened;
                string[] kept = TextFit.Clip(topic, most, line => TopicWidths.Of(line, font, pixels) <= limit.Width, out shortened);
                if (shortened || !Fits(MeasureLabel(string.Join("\r\n", kept), font), limit))
                {
                    return false;
                }

                lines = endsInBlank ? null : kept;
                return true;
            });

            if (CutTopics.Count >= CutTopicsKept)
            {
                CutTopics.Clear();
            }

            CutTopics[topic] = cut;
            return cut;
        }

        /// <summary>Shows as much of a topic as one line holds at the smallest size, followed by three dots.</summary>
        private void ShortenOnScreen(Label label, string topic, int designWidth, Size limit)
        {
            // The estimate comes from the design surface, the next from the screen without the label ...
            int kept = KeptLength(topic, designWidth);
            while (kept > 0 && !Fits(Measure(WithDots(topic, kept), SmallestTopicPoints, FontStyle.Regular), limit))
            {
                kept--;
            }

            // ... and the label itself has the last word.
            SetText(label, WithDots(topic, kept));
            Surface.SetFont(label, SmallestTopicPoints);
            while (kept > 0 && !Fits(label.PreferredSize, limit))
            {
                kept--;
                SetText(label, WithDots(topic, kept));
            }
        }

        /// <summary>How many characters of the text can stay when three dots follow them, measured on the design surface.</summary>
        private static int KeptLength(string text, float width)
        {
            int low = 0;
            int high = text.Length;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (TextFit.Measure(WithDots(text, middle), SmallestTopicPoints).Width * FitSafety <= width)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return low;
        }

        private static string WithDots(string text, int kept)
        {
            // Never half of a character that takes two places in the string.
            if (kept > 0 && char.IsHighSurrogate(text[kept - 1]))
            {
                kept--;
            }

            return text.Substring(0, kept).TrimEnd() + Dots;
        }

        /// <summary>
        /// Gives the label of a row its box: as wide as its text and as high as the row, so that the
        /// coloured boxes of neighbouring rows touch as in the original, where a line of text is exactly as
        /// high as a row. (At other window sizes the line is a pixel or two lower; those pixels are below
        /// the text.) A topic that had to be made clearly smaller gets a box the size of its text instead,
        /// in the middle of its row, unless <paramref name="fill"/> is set.
        /// </summary>
        private void PlaceRow(Label label, Rectangle room, float points, FontStyle style, bool fill)
        {
            Size text = label.PreferredSize;
            int rowHeight = Surface.ToDevice(room).Height;
            int top = room.Top;
            int height = room.Height;
            if (!fill && (rowHeight - text.Height) * 8 > rowHeight)
            {
                height = Math.Min(room.Height, Math.Max(1, (int)Math.Ceiling(text.Height / Surface.Factor)));
                top = room.Top + (room.Height - height) / 2;

                // Both edges of the box are rounded to whole pixels, which can cost the text one.
                while (height < room.Height && Surface.ToDevice(new Rectangle(room.Left, top, 1, height)).Height < text.Height)
                {
                    height++;
                    top = Math.Min(top, room.Bottom - height);
                }
            }

            int width = Math.Min(room.Width, Math.Max(1, (int)Math.Ceiling(text.Width / Surface.Factor)));
            while (width < room.Width && Surface.ToDevice(new Rectangle(room.Left, top, width, height)).Width < text.Width)
            {
                width++;
            }

            Surface.Place(label, room.Left, top, width, height, points, style);
        }

        // ------------------------------------------------------------------ the rules

        private void RenderTexts(HostView host, int level, LevelLayout layout)
        {
            int right = TreeLeft + layout.TreeShift.Width - ColumnGap;

            string caption = host.LevelLabel ?? string.Empty;
            string rules = host.LevelRules ?? string.Empty;
            bool showRules = host.RulesVisible;
            if (showRules)
            {
                FitRules(caption, rules, layout, right);
            }

            SetShown(_caption, showRules && caption.Length > 0);
            SetShown(_rules, showRules && rules.Length > 0);

            // The general rules exist on the Level 1 window only; they end where "Level 1:" begins.
            string detail = host.Detail ?? string.Empty;
            bool showDetail = level == 1 && host.DetailVisible && detail.Length > 0;
            if (showDetail && (_detailVersion != _fitVersion || !string.Equals(_detailText, detail, StringComparison.Ordinal)))
            {
                _detailText = detail;
                _detailVersion = _fitVersion;
                SetText(_detail, detail);
                FitOnScreen(
                    _detail,
                    DetailPoints,
                    FontStyle.Regular,
                    LowestPoints,
                    Surface.ToDevice(Rectangle.FromLTRB(DetailLeft, DetailTop, right, layout.Caption.Y)).Size);
            }

            SetShown(_detail, showDetail);
        }

        /// <summary>
        /// Shows "Level 2:" and the rules below it at their sizes in the original, smaller where they would
        /// leave their room: the caption ends where the rules begin, the rules end above the lower edge of
        /// the window (on Level 4 above the Second Chance button), and both end before the money tree.
        /// </summary>
        private void FitRules(string caption, string rules, LevelLayout layout, int right)
        {
            if (_rulesVersion == _fitVersion
                && string.Equals(_captionText, caption, StringComparison.Ordinal)
                && string.Equals(_rulesText, rules, StringComparison.Ordinal))
            {
                return;
            }

            _captionText = caption;
            _rulesText = rules;
            _rulesVersion = _fitVersion;

            SetText(_caption, caption);
            SetText(_rules, rules);
            float captionPoints = FitOnScreen(
                _caption,
                layout.CaptionPoints,
                FontStyle.Regular,
                LowestPoints,
                Surface.ToDevice(Rectangle.FromLTRB(layout.Caption.X, layout.Caption.Y, right, layout.Rules.Y)).Size);
            float rulesPoints = FitOnScreen(
                _rules,
                layout.RulesPoints,
                FontStyle.Regular,
                LowestPoints,
                Surface.ToDevice(Rectangle.FromLTRB(layout.Rules.X, layout.Rules.Y, right, layout.RulesBottom)).Size);

            // Where the original gives both the same size they are one block of text and stay one.
            if (layout.CaptionPoints == layout.RulesPoints && captionPoints != rulesPoints)
            {
                float common = Math.Min(captionPoints, rulesPoints);
                Surface.SetFont(_caption, common);
                Surface.SetFont(_rules, common);
            }
        }

        /// <summary>
        /// Gives a label the largest size of text, from <paramref name="points"/> down to
        /// <paramref name="lowest"/>, at which the label needs no more room than <paramref name="limit"/>
        /// (in pixels of the screen). Returns that size.
        /// </summary>
        /// <remarks>
        /// On the 1264 x 681 surface of the original the texts of the original fit as designed. At other
        /// window sizes Windows rounds fonts to whole pixels and gives them line heights of its own, so a
        /// text can be a little wider or taller than its share of the screen; and <see cref="TextFit"/>
        /// measures a text a little narrower than a label draws it at small sizes. So the size is tried
        /// against the real screen: first on paper, because every change of a label's font is a change to
        /// a window and those are slow, then on the label itself, which has the last word.
        /// </remarks>
        private float FitOnScreen(Label label, float points, FontStyle style, float lowest, Size limit)
        {
            string text = label.Text;
            while (points > lowest && !Fits(Measure(text, points, style), limit))
            {
                points = Smaller(points, lowest);
            }

            Surface.SetFont(label, points, style);
            while (points > lowest && !Fits(label.PreferredSize, limit))
            {
                points = Smaller(points, lowest);
                Surface.SetFont(label, points, style);
            }

            return points;
        }

        /// <summary>The next size to try: never more than about a pixel of the font on the screen below the last one.</summary>
        private float Smaller(float points, float lowest)
        {
            float step = (points > 14f ? 0.5f : 0.25f) / Math.Max(1f, Surface.Factor);
            return Math.Max(lowest, points - step);
        }

        /// <summary>The room a label needs for a text at a size, measured the way the label measures itself.</summary>
        private Size Measure(string text, float points, FontStyle style)
        {
            return MeasureLabel(text, Surface.FontFor(points, style));
        }

        /// <summary>The room a label needs for a text in a font.</summary>
        private static Size MeasureLabel(string text, Font font)
        {
            return string.IsNullOrEmpty(text)
                ? Size.Empty
                : TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), LabelFlags);
        }

        private static bool Fits(Size wanted, Size limit)
        {
            return wanted.Width <= limit.Width && wanted.Height <= limit.Height;
        }

        /// <summary>
        /// Shows or hides a control only when that changed. The page keeps its own record instead of asking
        /// the control: <see cref="Control.Visible"/> also answers false while the page itself is not on
        /// screen, and a control hidden or shown at such a moment would be left in the wrong state.
        /// </summary>
        private static void SetShown(Control control, bool visible)
        {
            if (ReferenceEquals(control.Tag, ShownMark) != visible)
            {
                control.Tag = visible ? ShownMark : null;
                control.Visible = visible;
            }
        }
    }
}
