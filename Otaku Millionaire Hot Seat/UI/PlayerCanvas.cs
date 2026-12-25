using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Game;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The picture on the Player Screen. It is painted from a <see cref="PlayerView"/> on the 1264 x 681
    /// surface of the original game's Player Screen, with the positions, sizes and fonts of that window, and
    /// is scaled as a whole to the size it is shown at.
    /// </summary>
    /// <remarks>
    /// The canvas decides nothing about the game: it shows what the view says, and a choice is green only
    /// when its view says that it is the correct one. <see cref="Draw"/> paints the same picture into any
    /// rectangle, for example a small preview on another window.
    /// </remarks>
    public sealed class PlayerCanvas : Control
    {
        // ------------------------------------------------------------------ the original layout
        //
        // Positions, sizes and fonts are those of the original Player Screen window, whose client area is 1264 x 681.
        // Every text there is an AutoSize label. Such a label begins a few pixels to the left of its text and
        // ends a few pixels after it, and a BackColor fills exactly that box: 8 and 12 pixels around a 30
        // point text in a label 46 pixels high, 6 and 9 around a 21.75 point text in a label 33 pixels high.

        private const float BigPoints = 30f;
        private const float BigRow = 46f;
        private const float BigLeft = 8f;
        private const float BigRight = 12f;
        private const float TreePoints = 21.75f;
        private const float TreeRow = 33f;
        private const float TreeLeft = 6f;
        private const float TreeRight = 9f;

        /// <summary>Room that is kept free at the right edge of the screen.</summary>
        private const float Edge = 12f;

        private static readonly RectangleF LogoBox = new RectangleF(73f, 31f, 1121f, 619f);       // ShowLogo
        private static readonly RectangleF EndLogoBox = new RectangleF(238f, 64f, 788f, 418f);    // EndShowLogo
        private static readonly PointF PrizeAt = new PointF(531f, 504f);                          // Prize
        private static readonly PointF AmountWonAt = new PointF(531f, 570f);                      // AmountWon
        private static readonly PointF ValueAt = new PointF(65f, 64f);                            // QuestionValue
        private static readonly PointF TopicAt = new PointF(54f, 250f);                           // Topic
        private static readonly PointF ClockAt = new PointF(518f, 250f);                          // Seconds
        private static readonly PointF ClockPointAt = new PointF(568f, 250f);                     // Placeholder, the "."
        private static readonly PointF ClockTenthsAt = new PointF(588f, 250f);                    // Tenths

        // Question1, Question2, Question3
        private static readonly PointF[] LineAt =
        {
            new PointF(95f, 363f), new PointF(95f, 409f), new PointF(95f, 455f)
        };

        // ChoiceA, ChoiceB, ChoiceC, ChoiceD
        private static readonly PointF[] ChoiceAt =
        {
            new PointF(54f, 531f), new PointF(633f, 531f), new PointF(54f, 601f), new PointF(633f, 601f)
        };

        // The audience poll: A, B, C, D; Result1 to Result4; PercentA to PercentD
        private static readonly PointF[] PollLetterAt =
        {
            new PointF(280f, 28f), new PointF(518f, 28f), new PointF(278f, 88f), new PointF(516f, 88f)
        };

        private static readonly PointF[] PollValueAt =
        {
            new PointF(359f, 28f), new PointF(613f, 28f), new PointF(359f, 88f), new PointF(613f, 88f)
        };

        private static readonly PointF[] PollPercentAt =
        {
            new PointF(442f, 28f), new PointF(715f, 28f), new PointF(442f, 88f), new PointF(715f, 88f)
        };

        // The lifeline pictures, 100 x 50 each. PassPic and AskPic share one place.
        private static readonly RectangleF PassBox = new RectangleF(825f, 41f, 100f, 50f);
        private static readonly RectangleF AskAFriendBox = new RectangleF(940f, 41f, 100f, 50f);
        private static readonly RectangleF TrustBox = new RectangleF(1046f, 41f, 100f, 50f);
        private static readonly RectangleF DoubleDipBox = new RectangleF(1152f, 41f, 100f, 50f);

        // Money01 to Money15 and Topic01 to Topic15, bottom row first, exactly as they were placed by hand.
        private static readonly float[] RowTop =
        {
            580f, 547f, 514f, 481f, 448f, 415f, 382f, 349f, 316f, 283f, 247f, 214f, 181f, 148f, 115f
        };

        private static readonly float[] AmountLeft =
        {
            946f, 946f, 946f, 946f, 945f, 945f, 949f, 951f, 948f, 945f, 948f, 949f, 949f, 945f, 945f
        };

        private static readonly float[] TopicLeft =
        {
            945f, 945f, 952f, 948f, 952f, 952f, 951f, 950f, 952f, 948f, 951f, 952f, 950f, 950f, 950f
        };

        // The part of the screen that only the clock uses: from just before the Seconds label to the right
        // edge. When nothing but the clock changed, nothing but this strip is painted again.
        private const float ClockStripLeft = 516f;
        private const float ClockStripTop = 248f;
        private const float ClockStripBottom = 298f;

        // ------------------------------------------------------------------ how texts are fitted

        /// <summary>How one kind of text is fitted into its place and drawn as a label.</summary>
        private sealed class Rule
        {
            /// <summary>Tells the kinds apart where fitted texts are remembered.</summary>
            public int Id;

            /// <summary>The size of the original label, in points.</summary>
            public float MaxPoints;

            /// <summary>The smallest size a text is normally shrunk to.</summary>
            public float MinPoints;

            /// <summary>Room for the text, in design pixels.</summary>
            public float Width;

            /// <summary>Room for the lines of a text that is broken into lines.</summary>
            public float Height;

            /// <summary>Lines a text may normally have.</summary>
            public int Lines = 1;

            /// <summary>A single line that would have to be smaller than this is broken into lines instead.</summary>
            public float WrapBelow;

            /// <summary>Lines allowed for a text that is too long even at the smallest size.</summary>
            public int SpareLines = 1;

            /// <summary>True for bold text.</summary>
            public bool Bold;

            /// <summary>From the left edge of the label to its text.</summary>
            public float Left;

            /// <summary>From the end of the text to the right edge of the label.</summary>
            public float Right;

            /// <summary>Height of the label; 0 for a label that is as high as its lines (a choice).</summary>
            public float Row;

            /// <summary>True: a smaller text sits in the middle of the row. False: it keeps the row's baseline.</summary>
            public bool Centred;
        }

        /// <summary>A text as it is drawn: its lines, and the largest size at which they fit their place.</summary>
        private sealed class Fit
        {
            public static readonly Fit Nothing = new Fit(new string[0], float.MaxValue, false);

            public readonly string[] Lines;
            public readonly float Points;

            /// <summary>
            /// True when not even the shortened text fits its place (a place too narrow for three dots):
            /// it is then cut off at the end of its place. A text that is merely too long is shortened and
            /// ends in three dots (see <see cref="Compute"/>), and this is false.
            /// </summary>
            public readonly bool Tight;

            /// <summary>True when only the beginning of the text is shown, ending in three dots.</summary>
            public readonly bool Cut;

            public Fit(string[] lines, float points, bool tight, bool cut = false)
            {
                Lines = lines;
                Points = points;
                Tight = tight;
                Cut = cut;
            }
        }

        /// <summary>A text together with the font or the rule it was measured for.</summary>
        private struct TextKey
        {
            public readonly string Text;
            public readonly int Tag;

            public TextKey(string text, int tag)
            {
                Text = text;
                Tag = tag;
            }
        }

        private sealed class TextKeyComparer : IEqualityComparer<TextKey>
        {
            public bool Equals(TextKey x, TextKey y)
            {
                return x.Tag == y.Tag && string.Equals(x.Text, y.Text, StringComparison.Ordinal);
            }

            public int GetHashCode(TextKey key)
            {
                return ((key.Text == null ? 0 : key.Text.GetHashCode()) * 397) ^ key.Tag;
            }
        }

        // The topic ends where the clock begins; the question lines and the texts of the last screen end
        // before the right edge; choices A and C end before B and D begin (B and D use the same width, so
        // that a text gets the same size wherever it stands); a topic of the money tree ends before the
        // right edge.
        private static readonly Rule ValueRule = BigRule(1, 210f, 1);
        private static readonly Rule TopicRule = BigRule(2, ClockAt.X - (TopicAt.X + BigLeft) - BigRight, 2);
        private static readonly Rule ClockRule = BigRule(3, DesignSurface.DesignWidth - Edge - BigRight - (ClockAt.X + BigLeft), 1);
        private static readonly Rule LineRule = BigRule(4, DesignSurface.DesignWidth - Edge - BigRight - (LineAt[0].X + BigLeft), 2);
        private static readonly Rule PollRule = BigRule(5, PollPercentAt[0].X - PollValueAt[0].X - 6f, 1);
        private static readonly Rule EndRule = BigRule(6, DesignSurface.DesignWidth - Edge - BigRight - (PrizeAt.X + BigLeft), 2);

        private static readonly Rule ChoiceRule = new Rule
        {
            Id = 7,
            MaxPoints = BigPoints,
            MinPoints = 10f,
            Width = ChoiceAt[1].X - (ChoiceAt[0].X + BigLeft) - BigRight - 8f,
            Height = 64f,
            Lines = 2,
            WrapBelow = 16f,
            SpareLines = 4,
            Left = BigLeft,
            Right = BigRight
        };

        private static readonly Rule AmountRule = TreeRule(8, false, 1);
        private static readonly Rule BoldAmountRule = TreeRule(9, true, 1);
        private static readonly Rule TreeTopicRule = TreeRule(10, false, 2);

        /// <summary>Smallest size tried when a text is broken into spare lines.</summary>
        private const float SpareMinPoints = 6f;

        /// <summary>
        /// Smaller than this nobody in the room can read; of a text that is too long even at this size
        /// only the beginning is shown, ending in three dots.
        /// </summary>
        private const float LeastPoints = 6f;

        private const int FitsKept = 600;
        private const int ThickeningsKept = 400;
        private const int WidthsKept = 3000;
        private const int FontsKept = 300;
        private const int BrushesKept = 64;

        private const char FirstLetter = ' ';
        private const char LastLetter = '~';
        private const int LetterCount = LastLetter - FirstLetter + 1;

        // ------------------------------------------------------------------ what is kept between paints

        private static readonly object Gate = new object();
        private static readonly PlayerView Blank = new PlayerView();
        private static readonly StringFormat Format = CreateFormat();
        private static readonly Bitmap MeterCanvas = new Bitmap(1, 1);
        private static readonly Graphics Meter = CreateMeter();
        private static readonly ImageAttributes Mirrored = CreateMirrored();
        private static readonly Dictionary<int, Font> FontCache = new Dictionary<int, Font>();
        private static readonly Dictionary<int, SolidBrush> BrushCache = new Dictionary<int, SolidBrush>();
        private static readonly Dictionary<int, float[]> CellCache = new Dictionary<int, float[]>();
        private static readonly Dictionary<TextKey, float> WidthCache = new Dictionary<TextKey, float>(new TextKeyComparer());
        private static readonly Dictionary<TextKey, Fit> FitCache = new Dictionary<TextKey, Fit>(new TextKeyComparer());
        private static readonly Dictionary<long, float> ThickeningCache = new Dictionary<long, float>();
        private static readonly float[] AscentCache = new float[2];
        private static readonly PointF[] Corners = new PointF[3];
        private static readonly string[] Letters = CreateLetters();
        private static readonly string[] Numbers = CreateNumbers();
        private static readonly string[] PollLetters = { "A", "B", "C", "D" };

        private static readonly Picture LogoPicture = new Picture(() => global::Otaku_Millionaire_Hot_Seat.Properties.Resources.Logo);
        private static readonly Picture PassPicture = new Picture(() => global::Otaku_Millionaire_Hot_Seat.Properties.Resources.PassLifeline);
        private static readonly Picture AskTheAudiencePicture = new Picture(() => global::Otaku_Millionaire_Hot_Seat.Properties.Resources.AskTheAudienceLifeline);
        private static readonly Picture AskAFriendPicture = new Picture(() => global::Otaku_Millionaire_Hot_Seat.Properties.Resources.AskAFriendLifeline);
        private static readonly Picture TrustPicture = new Picture(() => global::Otaku_Millionaire_Hot_Seat.Properties.Resources.TrustTheComputerLifeline);
        private static readonly Picture DoubleDipPicture = new Picture(() => global::Otaku_Millionaire_Hot_Seat.Properties.Resources.DoubleDipLifeline);

        /// <summary>The part that is being painted, in design pixels. Only valid inside <see cref="Draw"/>.</summary>
        private static RectangleF _painted;

        /// <summary>How many pixels of the device one design pixel is. Only valid inside <see cref="Draw"/>.</summary>
        private static float _zoom = 1f;

        /// <summary>
        /// True while a canvas is painted whose window is being resized by hand: every size is new then and
        /// gone a moment later. Only valid inside <see cref="Draw"/>.
        /// </summary>
        private static bool _quick;

        /// <summary>True when a picture was drawn roughly because of <see cref="_quick"/>.</summary>
        private static bool _roughly;

        /// <summary>True when Windows refused to draw a picture of the view that is being drawn.</summary>
        private static bool _pictureMissing;

        /// <summary>A canvas tries this many times in a row to draw a picture that Windows refused.</summary>
        private const int MostPaintsAgain = 8;

        // ------------------------------------------------------------------ the control

        private const int SetCursorMessage = 0x0020;
        private const int ClientAreaHit = 1;

        private PlayerView _view;
        private PlayerView _shown = Copy(Blank);
        private bool _pointerHidden;
        private bool _hurried;
        private bool _rough;
        private Timer _paintAgain;
        private int _paintsAgain;

        static PlayerCanvas()
        {
            // What is kept between paints belongs to every canvas, so it is given back when the program ends.
            Application.ApplicationExit += ReleaseEverything;
        }

        /// <summary>Creates an empty canvas; it shows the logo until a view is given to it.</summary>
        public PlayerCanvas()
        {
            SetStyle(
                ControlStyles.UserPaint
                | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.Opaque,
                true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }

        /// <summary>
        /// What the canvas shows. Setting it repaints the canvas, but only when something that is on screen
        /// really changed, and only the clock when nothing but the clock changed; it can be set many times a
        /// second. A null view shows the logo, as a new <see cref="PlayerView"/> does.
        /// </summary>
        public PlayerView View
        {
            get
            {
                return _view;
            }

            set
            {
                _view = value;
                PlayerView next = value ?? Blank;
                switch (Compare(_shown, next))
                {
                    case Change.None:
                        break;

                    case Change.Clock:
                        _shown.Clock = next.Clock ?? string.Empty;
                        _shown.ClockColor = next.ClockColor;
                        if (_shown.Scene == PlayerScene.Question)
                        {
                            InvalidateClock();
                        }

                        break;

                    default:
                        // The canvas keeps its own copy, so that a view that is changed and handed over
                        // again is still seen as changed.
                        _shown = Copy(next);

                        // A new view: a picture that Windows refuses is tried a few times again.
                        _paintsAgain = 0;
                        Invalidate();
                        break;
                }
            }
        }

        /// <summary>True while the mouse pointer is not shown over the canvas (the window is full screen).</summary>
        internal bool PointerHidden
        {
            get
            {
                return _pointerHidden;
            }

            set
            {
                if (_pointerHidden == value)
                {
                    return;
                }

                _pointerHidden = value;
                if (IsHandleCreated && Visible)
                {
                    // Windows asks a window which pointer to show whenever the mouse moves. Moving it to
                    // where it already is makes Windows ask again now.
                    CursorPoint point;
                    if (GetCursorPos(out point))
                    {
                        SetCursorPos(point.X, point.Y);
                    }
                }
            }
        }

        /// <summary>
        /// True while the window around the canvas is being resized by hand. A large picture is then put on
        /// screen quickly and roughly at each new size, and drawn with care as soon as this is false again.
        /// </summary>
        internal bool Hurried
        {
            get
            {
                return _hurried;
            }

            set
            {
                if (_hurried == value)
                {
                    return;
                }

                _hurried = value;
                if (!value && _rough)
                {
                    _rough = false;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Draws the Player Screen for a view into a rectangle of any size: the 1264 x 681 picture is scaled
        /// to fit, keeping its proportions, and centred; the rest of the rectangle is filled with the window
        /// colour. A null view is drawn as a new <see cref="PlayerView"/> (the logo).
        /// </summary>
        /// <param name="graphics">Where to draw. Its settings are left as they were.</param>
        /// <param name="bounds">The rectangle to fill, in the units of <paramref name="graphics"/>.</param>
        /// <param name="view">What to show.</param>
        public static void Draw(Graphics graphics, Rectangle bounds, PlayerView view)
        {
            bool pictureMissing;
            DrawView(graphics, bounds, view, false, out pictureMissing);
        }

        /// <summary>
        /// Draws a view; with <paramref name="quick"/> a large picture that has no copy of the right size
        /// yet is drawn roughly. True when that happened, so that it can be drawn again with care later.
        /// </summary>
        private static bool DrawView(Graphics graphics, Rectangle bounds, PlayerView view, bool quick, out bool pictureMissing)
        {
            pictureMissing = false;
            if (graphics == null)
            {
                throw new ArgumentNullException(nameof(graphics));
            }

            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return false;
            }

            // Fonts, brushes and scaled pictures are shared by every canvas and kept between paints.
            lock (Gate)
            {
                GraphicsState before = graphics.Save();
                _quick = quick;
                _roughly = false;
                _pictureMissing = false;
                try
                {
                    PaintSurface(graphics, bounds, view ?? Blank);
                    pictureMissing = _pictureMissing;
                    return _roughly;
                }
                finally
                {
                    _quick = false;
                    graphics.Restore(before);
                }
            }
        }

        /// <inheritdoc />
        protected override Size DefaultSize
        {
            get { return new Size(DesignSurface.DesignWidth, DesignSurface.DesignHeight); }
        }

        /// <inheritdoc />
        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                bool pictureMissing;
                if (DrawView(e.Graphics, ClientRectangle, _shown, _hurried, out pictureMissing))
                {
                    _rough = true;
                }

                // The texts are there, but a picture (the logo, a lifeline) is not: Windows refused to
                // draw it. It is tried again a moment later, a few times - not for ever, in case the
                // picture itself cannot be drawn. Only a paint of the whole canvas says that every
                // picture is there: a paint of the clock alone draws no picture, and must not start
                // the count again while one is still missing.
                if (!pictureMissing)
                {
                    if (e.ClipRectangle.Contains(ClientRectangle))
                    {
                        _paintsAgain = 0;
                    }
                }
                else if (_paintsAgain < MostPaintsAgain)
                {
                    _paintsAgain++;
                    PaintAgainSoon();
                }
            }
            catch (Exception ex) when (IsDrawingProblem(ex))
            {
                // Windows can refuse to draw for a moment (a display that is being switched, for example).
                // The audience must never get an error message for that. The canvas is painted again a
                // moment later - all of it: the next change of the show may repaint the clock only.
                PaintAgainSoon();
            }

            base.OnPaint(e);
        }

        private void PaintAgainSoon()
        {
            if (IsDisposed || Disposing)
            {
                return;
            }

            if (_paintAgain == null)
            {
                _paintAgain = new Timer { Interval = 250 };
                _paintAgain.Tick += OnPaintAgain;
            }

            _paintAgain.Start();
        }

        private void OnPaintAgain(object sender, EventArgs e)
        {
            _paintAgain.Stop();
            if (IsHandleCreated && !IsDisposed)
            {
                Invalidate();
            }
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing && _paintAgain != null)
            {
                _paintAgain.Stop();
                _paintAgain.Dispose();
                _paintAgain = null;
            }

            base.Dispose(disposing);
        }

        /// <inheritdoc />
        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // OnPaint covers the whole canvas; painting a background first would only flicker.
        }

        /// <inheritdoc />
        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            Invalidate();
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            // Windows asks which pointer to show while the mouse is over the canvas itself: none.
            if (m.Msg == SetCursorMessage
                && _pointerHidden
                && m.WParam == m.HWnd
                && (unchecked((int)(long)m.LParam) & 0xFFFF) == ClientAreaHit)
            {
                Cursor.Current = null;
                m.Result = (IntPtr)1;
                return;
            }

            base.WndProc(ref m);
        }

        private void InvalidateClock()
        {
            if (!IsHandleCreated)
            {
                return;
            }

            Rectangle client = ClientRectangle;
            if (client.Width <= 0 || client.Height <= 0)
            {
                return;
            }

            float factor, left, top;
            FitSurface(client, out factor, out left, out top);
            Invalidate(Rectangle.FromLTRB(
                (int)Math.Floor(left + ClockStripLeft * factor) - 2,
                (int)Math.Floor(top + ClockStripTop * factor) - 2,
                (int)Math.Ceiling(left + DesignSurface.DesignWidth * factor) + 2,
                (int)Math.Ceiling(top + ClockStripBottom * factor) + 2));
        }

        // ------------------------------------------------------------------ comparing and copying views

        private enum Change
        {
            None,
            Clock,
            Everything
        }

        private static Change Compare(PlayerView shown, PlayerView next)
        {
            if (shown.Scene != next.Scene
                || shown.TreeVisible != next.TreeVisible
                || shown.TopicsVisible != next.TopicsVisible
                || shown.PassIcon != next.PassIcon
                || shown.AskTheAudienceIcon != next.AskTheAudienceIcon
                || shown.AskAFriendIcon != next.AskAFriendIcon
                || shown.TrustTheComputerIcon != next.TrustTheComputerIcon
                || shown.DoubleDipIcon != next.DoubleDipIcon
                || shown.QuestionVisible != next.QuestionVisible
                || shown.PollVisible != next.PollVisible
                || !Same(shown.QuestionValue, next.QuestionValue)
                || !Same(shown.Topic, next.Topic)
                || !Same(shown.PrizeCaption, next.PrizeCaption)
                || !Same(shown.AmountWon, next.AmountWon)
                || !SameLines(shown.QuestionLines, next.QuestionLines)
                || !SameChoices(shown.Choices, next.Choices)
                || !SamePoll(shown.PollPercentages, next.PollPercentages)
                || !SameRungs(shown.Rungs, next.Rungs))
            {
                return Change.Everything;
            }

            return Same(shown.Clock, next.Clock) && shown.ClockColor == next.ClockColor ? Change.None : Change.Clock;
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.Ordinal);
        }

        private static bool SameLines(string[] a, string[] b)
        {
            int count = a == null ? 0 : a.Length;
            if (count != (b == null ? 0 : b.Length))
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!Same(a[i], b[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameChoices(ChoiceView[] a, ChoiceView[] b)
        {
            int count = a == null ? 0 : a.Length;
            if (count != (b == null ? 0 : b.Length))
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                ChoiceView x = a[i];
                ChoiceView y = b[i];
                if (x == null || y == null)
                {
                    if (x != y)
                    {
                        return false;
                    }
                }
                else if (x.Visible != y.Visible || x.State != y.State || !Same(x.Text, y.Text))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SamePoll(int[] a, int[] b)
        {
            int count = a == null ? 0 : a.Length;
            if (count != (b == null ? 0 : b.Length))
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static bool SameRungs(RungView[] a, RungView[] b)
        {
            int count = a == null ? 0 : a.Length;
            if (count != (b == null ? 0 : b.Length))
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                RungView x = a[i];
                RungView y = b[i];
                if (x == null || y == null)
                {
                    if (x != y)
                    {
                        return false;
                    }
                }
                else if (x.AmountVisible != y.AmountVisible
                         || x.Bold != y.Bold
                         || x.Color != y.Color
                         || x.TopicColor != y.TopicColor
                         || !Same(x.Amount, y.Amount)
                         || !Same(x.Topic, y.Topic))
                {
                    return false;
                }
            }

            return true;
        }

        private static PlayerView Copy(PlayerView view)
        {
            var copy = new PlayerView
            {
                Scene = view.Scene,
                TreeVisible = view.TreeVisible,
                TopicsVisible = view.TopicsVisible,
                PassIcon = view.PassIcon,
                AskTheAudienceIcon = view.AskTheAudienceIcon,
                AskAFriendIcon = view.AskAFriendIcon,
                TrustTheComputerIcon = view.TrustTheComputerIcon,
                DoubleDipIcon = view.DoubleDipIcon,
                QuestionValue = view.QuestionValue ?? string.Empty,
                Topic = view.Topic ?? string.Empty,
                Clock = view.Clock ?? string.Empty,
                ClockColor = view.ClockColor,
                QuestionVisible = view.QuestionVisible,
                PollVisible = view.PollVisible,
                PrizeCaption = view.PrizeCaption ?? string.Empty,
                AmountWon = view.AmountWon ?? string.Empty
            };

            if (view.QuestionLines != null)
            {
                copy.QuestionLines = (string[])view.QuestionLines.Clone();
            }

            if (view.PollPercentages != null)
            {
                copy.PollPercentages = (int[])view.PollPercentages.Clone();
            }

            if (view.Choices != null)
            {
                copy.Choices = new ChoiceView[view.Choices.Length];
                for (int i = 0; i < copy.Choices.Length; i++)
                {
                    ChoiceView choice = view.Choices[i];
                    if (choice != null)
                    {
                        copy.Choices[i] = new ChoiceView { Text = choice.Text, Visible = choice.Visible, State = choice.State };
                    }
                }
            }

            if (view.Rungs != null)
            {
                copy.Rungs = new RungView[view.Rungs.Length];
                for (int i = 0; i < copy.Rungs.Length; i++)
                {
                    RungView rung = view.Rungs[i];
                    if (rung != null)
                    {
                        copy.Rungs[i] = new RungView
                        {
                            Level = rung.Level,
                            Amount = rung.Amount,
                            AmountVisible = rung.AmountVisible,
                            Bold = rung.Bold,
                            Color = rung.Color,
                            Topic = rung.Topic,
                            TopicColor = rung.TopicColor
                        };
                    }
                }
            }

            return copy;
        }

        // ------------------------------------------------------------------ painting

        /// <summary>Where the 1264 x 681 surface lies in a rectangle: its scale and its top left corner.</summary>
        private static void FitSurface(Rectangle bounds, out float factor, out float left, out float top)
        {
            factor = Math.Min(
                bounds.Width / (float)DesignSurface.DesignWidth,
                bounds.Height / (float)DesignSurface.DesignHeight);
            left = bounds.X + (float)Math.Round((bounds.Width - DesignSurface.DesignWidth * factor) / 2f);
            top = bounds.Y + (float)Math.Round((bounds.Height - DesignSurface.DesignHeight * factor) / 2f);
        }

        /// <summary>The length, in pixels of the device, that one design pixel has under the transform in use.</summary>
        private static float ZoomOf(Graphics g)
        {
            Corners[0] = new PointF(0f, 0f);
            Corners[1] = new PointF(1f, 0f);
            Corners[2] = new PointF(0f, 1f);
            g.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, Corners);
            float x = Corners[1].X - Corners[0].X;
            float y = Corners[1].Y - Corners[0].Y;
            float zoom = (float)Math.Sqrt(x * x + y * y);
            return zoom > 0f && !float.IsNaN(zoom) && !float.IsInfinity(zoom) ? zoom : 1f;
        }

        private static void PaintSurface(Graphics g, Rectangle bounds, PlayerView view)
        {
            g.IntersectClip(bounds);
            if (g.IsVisibleClipEmpty)
            {
                return;
            }

            TidyCaches();
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.FillRectangle(BrushFor(Palette.Surface), bounds);

            // One transform puts the whole design surface into the rectangle.
            float factor, left, top;
            FitSurface(bounds, out factor, out left, out top);
            g.TranslateTransform(left, top);
            g.ScaleTransform(factor, factor);

            _painted = g.ClipBounds;
            _painted.Inflate(2f, 2f);
            _zoom = ZoomOf(g);

            switch (view.Scene)
            {
                case PlayerScene.Logo:
                    LogoPicture.Draw(g, LogoBox);
                    break;

                case PlayerScene.MoneyTree:
                    // Nothing but the background until the tree is shown.
                    if (view.TreeVisible)
                    {
                        PaintIcons(g, view);
                        PaintTree(g, view);
                    }

                    break;

                case PlayerScene.Question:
                    PaintIcons(g, view);
                    PaintQuestion(g, view);
                    break;

                case PlayerScene.Winnings:
                    LogoPicture.Draw(g, EndLogoBox);
                    DrawLabel(g, FitText(view.PrizeCaption, EndRule), EndRule, PrizeAt, Palette.Plain);
                    DrawLabel(g, FitText(view.AmountWon, EndRule), EndRule, AmountWonAt, Palette.Plain);
                    break;
            }
        }

        private static void PaintIcons(Graphics g, PlayerView view)
        {
            // Pass and Ask the Audience share one place; Ask the Audience wins if both are ever asked for.
            if (view.AskTheAudienceIcon)
            {
                AskTheAudiencePicture.Draw(g, PassBox);
            }
            else if (view.PassIcon)
            {
                PassPicture.Draw(g, PassBox);
            }

            if (view.AskAFriendIcon)
            {
                AskAFriendPicture.Draw(g, AskAFriendBox);
            }

            if (view.TrustTheComputerIcon)
            {
                TrustPicture.Draw(g, TrustBox);
            }

            if (view.DoubleDipIcon)
            {
                DoubleDipPicture.Draw(g, DoubleDipBox);
            }
        }

        private static void PaintTree(Graphics g, PlayerView view)
        {
            RungView[] rungs = view.Rungs;
            if (rungs == null)
            {
                return;
            }

            int count = Math.Min(rungs.Length, RowTop.Length);
            for (int i = 0; i < count; i++)
            {
                RungView rung = rungs[i];
                if (rung == null)
                {
                    continue;
                }

                if (view.TopicsVisible)
                {
                    DrawLabel(
                        g,
                        FitText(rung.Topic, TreeTopicRule),
                        TreeTopicRule,
                        new PointF(TopicLeft[i], RowTop[i]),
                        Palette.Of(rung.TopicColor));
                }
                else if (rung.AmountVisible)
                {
                    Rule rule = rung.Bold ? BoldAmountRule : AmountRule;
                    DrawLabel(
                        g,
                        FitText(rung.Amount, rule),
                        rule,
                        new PointF(AmountLeft[i], RowTop[i]),
                        Palette.Of(rung.Color));
                }
            }
        }

        private static void PaintQuestion(Graphics g, PlayerView view)
        {
            DrawLabel(g, FitText(view.QuestionValue, ValueRule), ValueRule, ValueAt, Palette.Plain);
            DrawLabel(g, FitText(view.Topic, TopicRule), TopicRule, TopicAt, Palette.Plain);
            PaintClock(g, view.Clock, Palette.Of(view.ClockColor));

            if (view.QuestionVisible && view.QuestionLines != null)
            {
                // The lines of a question share one size: that of the line that needs the smallest.
                string[] lines = view.QuestionLines;
                int count = Math.Min(lines.Length, LineAt.Length);
                float points = LineRule.MaxPoints;
                for (int i = 0; i < count; i++)
                {
                    points = Math.Min(points, FitText(lines[i], LineRule).Points);
                }

                for (int i = 0; i < count; i++)
                {
                    DrawLabel(g, FitText(lines[i], LineRule), points, LineRule, LineAt[i], Palette.Plain);
                }
            }

            if (view.Choices != null)
            {
                // So do the four choices, whether they are on screen at the moment or not: a choice that
                // is taken away must not change the size of the others.
                ChoiceView[] choices = view.Choices;
                int count = Math.Min(choices.Length, ChoiceAt.Length);
                float points = ChoiceRule.MaxPoints;
                for (int i = 0; i < count; i++)
                {
                    if (choices[i] != null)
                    {
                        points = Math.Min(points, FitText(choices[i].Text, ChoiceRule).Points);
                    }
                }

                for (int i = 0; i < count; i++)
                {
                    ChoiceView choice = choices[i];
                    if (choice != null && choice.Visible)
                    {
                        DrawLabel(g, FitText(choice.Text, ChoiceRule), points, ChoiceRule, ChoiceAt[i], Palette.Of(choice.State));
                    }
                }
            }

            if (view.PollVisible && view.PollPercentages != null)
            {
                int[] poll = view.PollPercentages;
                int count = Math.Min(poll.Length, PollLetterAt.Length);
                for (int i = 0; i < count; i++)
                {
                    DrawLabel(g, FitText(PollLetters[i], PollRule), PollRule, PollLetterAt[i], Palette.Plain);
                    DrawLabel(g, FitText(NumberText(poll[i]), PollRule), PollRule, PollValueAt[i], Palette.Plain);
                    DrawLabel(g, FitText("%", PollRule), PollRule, PollPercentAt[i], Palette.Plain);
                }
            }
        }

        /// <summary>
        /// Draws the clock where the original has it: the seconds begin where the Seconds label begins, the
        /// decimal point stands where the label with the "." stands and the tenths where the Tenths label
        /// stands. The original colours those three labels; here one box lies behind all of them.
        /// </summary>
        /// <remarks>
        /// Every digit gets a place of the same width, and neither the point nor the tenths nor the box
        /// depend on how many digits the seconds have: nothing moves sideways while the clock runs, not even
        /// from 10.0 to 9.9.
        /// </remarks>
        private static void PaintClock(Graphics g, string text, Swatch swatch)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (!IsClockText(text))
            {
                // Not a clock the show produces: treat it like any other text.
                DrawLabel(g, FitText(text, ClockRule), ClockRule, ClockAt, swatch);
                return;
            }

            float[] cells = CellsFor(BigPoints);
            float secondsLeft = ClockAt.X + BigLeft;
            float pointLeft = 0f;
            float tenthsLeft = 0f;
            float end;      // where the last letter ends

            // "15.0" has its point in the middle; a text without one, or with several, is written in one piece.
            int point = text.IndexOf('.');
            if (point >= 0 && text.IndexOf('.', point + 1) >= 0)
            {
                point = -1;
            }

            if (point < 0)
            {
                end = secondsLeft + Span(cells, text, 0, text.Length);
            }
            else
            {
                // The original has room for two digits before the point. More digits push the point and
                // the tenths along instead of running into them.
                float push = Math.Max(0f, Span(cells, text, 0, point) - 2f * cells[LetterCount]);
                pointLeft = ClockPointAt.X + BigLeft + push;
                tenthsLeft = ClockTenthsAt.X + BigLeft + push;
                end = point + 1 < text.Length
                    ? tenthsLeft + Span(cells, text, point + 1, text.Length)
                    : pointLeft + cells['.' - FirstLetter];
            }

            var box = new RectangleF(ClockAt.X, ClockAt.Y, end + BigRight - ClockAt.X, BigRow);
            if (!box.IntersectsWith(_painted))
            {
                return;
            }

            if (swatch.Filled)
            {
                g.FillRectangle(BrushFor(swatch.Back), box);
            }

            Font font = FontFor(BigPoints, false);
            Brush ink = BrushFor(swatch.Fore);
            if (point < 0)
            {
                DrawCells(g, text, 0, text.Length, secondsLeft, cells, font, ink);
                return;
            }

            DrawCells(g, text, 0, point, secondsLeft, cells, font, ink);
            DrawCells(g, text, point, point + 1, pointLeft, cells, font, ink);
            DrawCells(g, text, point + 1, text.Length, tenthsLeft, cells, font, ink);
        }

        /// <summary>The room a part of a clock text takes when every digit gets a place of the same width.</summary>
        private static float Span(float[] cells, string text, int from, int to)
        {
            float width = 0f;
            for (int i = from; i < to; i++)
            {
                width += CellOf(cells, text[i]);
            }

            return width;
        }

        /// <summary>Draws a part of a clock text letter by letter, each letter in the middle of its place.</summary>
        private static void DrawCells(Graphics g, string text, int from, int to, float x, float[] cells, Font font, Brush ink)
        {
            for (int i = from; i < to; i++)
            {
                char letter = text[i];
                float cell = CellOf(cells, letter);
                if (letter != ' ')
                {
                    float own = cells[letter - FirstLetter];
                    g.DrawString(Letters[letter - FirstLetter], font, ink, x + (cell - own) / 2f, ClockAt.Y, Format);
                }

                x += cell;
            }
        }

        /// <summary>True for a short text of plain letters, digits and punctuation with something to show.</summary>
        private static bool IsClockText(string text)
        {
            if (text.Length > 8)
            {
                return false;
            }

            bool anything = false;
            for (int i = 0; i < text.Length; i++)
            {
                char letter = text[i];
                if (letter < FirstLetter || letter > LastLetter)
                {
                    return false;
                }

                anything |= letter != ' ';
            }

            return anything;
        }

        private static float CellOf(float[] cells, char letter)
        {
            return letter >= '0' && letter <= '9' ? cells[LetterCount] : cells[letter - FirstLetter];
        }

        /// <summary>
        /// Widths of the letters ' ' to '~' at a size, followed by the width of the widest digit.
        /// </summary>
        private static float[] CellsFor(float points)
        {
            int key = FontKey(points, false);
            float[] cells;
            if (!CellCache.TryGetValue(key, out cells))
            {
                Font font = FontFor(points, false);
                cells = new float[LetterCount + 1];
                for (int i = 0; i < LetterCount; i++)
                {
                    cells[i] = Meter.MeasureString(Letters[i], font, PointF.Empty, Format).Width;
                }

                for (int i = '0' - FirstLetter; i <= '9' - FirstLetter; i++)
                {
                    cells[LetterCount] = Math.Max(cells[LetterCount], cells[i]);
                }

                CellCache[key] = cells;
            }

            return cells;
        }

        private static void DrawLabel(Graphics g, Fit fit, Rule rule, PointF at, Swatch swatch)
        {
            DrawLabel(g, fit, fit.Points, rule, at, swatch);
        }

        /// <summary>
        /// Draws a fitted text the way the original draws an AutoSize label whose Location is
        /// <paramref name="at"/>: the text a little to the right of that point and, when the swatch is
        /// filled, a box in its background colour around it.
        /// </summary>
        private static void DrawLabel(Graphics g, Fit fit, float points, Rule rule, PointF at, Swatch swatch)
        {
            string[] lines = fit.Lines;
            if (lines.Length == 0)
            {
                return;
            }

            float pitch = TextFit.LineHeight(points);
            float height = rule.Row > 0f ? rule.Row : lines.Length * pitch;
            var box = new RectangleF(at.X, at.Y, rule.Left + Widest(lines, points, rule.Bold) + rule.Right, height);
            if (!box.IntersectsWith(_painted))
            {
                return;
            }

            float top;
            if (rule.Row <= 0f)
            {
                top = at.Y;
            }
            else if (lines.Length > 1)
            {
                top = at.Y + (rule.Row - lines.Length * pitch) / 2f;
            }
            else if (rule.Centred)
            {
                top = at.Y + rule.Row * (1f - points / rule.MaxPoints) / 2f;
            }
            else
            {
                // A smaller text stands on the line the full size would stand on (next to the clock, say).
                top = at.Y + Ascent(rule.Bold) * (rule.MaxPoints - points) * DesignSurface.PixelsPerPoint;
            }

            // Longer than anything a show would use: rather cut it off where a text that fits ends at the
            // latest than let it run into its neighbour.
            float roomHeight = rule.Row > 0f ? rule.Row : rule.Height;
            if (fit.Tight)
            {
                box.Intersect(new RectangleF(at.X, at.Y, rule.Left + rule.Width + rule.Right, roomHeight));
            }

            if (swatch.Filled)
            {
                g.FillRectangle(BrushFor(swatch.Back), box);
            }

            Font font = FontFor(points, rule.Bold);
            Brush ink = BrushFor(swatch.Fore);
            float shift = rule.Bold ? BoldShift(points) : 0f;
            if (!fit.Tight)
            {
                DrawLines(g, lines, font, ink, at.X + rule.Left, top, pitch, shift);
                return;
            }

            GraphicsState whole = g.Save();
            try
            {
                g.IntersectClip(new RectangleF(at.X, at.Y, rule.Left + rule.Width, roomHeight));
                DrawLines(g, lines, font, ink, at.X + rule.Left, top, pitch, shift);
            }
            finally
            {
                g.Restore(whole);
            }
        }

        private static void DrawLines(Graphics g, string[] lines, Font font, Brush ink, float x, float top, float pitch, float shift)
        {
            for (int i = 0; i < lines.Length; i++)
            {
                DrawLine(g, lines[i], font, ink, x, top + i * pitch);
                if (shift > 0f)
                {
                    // A second copy, a fraction of a pixel to the right: see BoldShift.
                    DrawLine(g, lines[i], font, ink, x + shift, top + i * pitch);
                }
            }
        }

        private static void DrawLine(Graphics g, string line, Font font, Brush ink, float x, float y)
        {
            if (GlyphRuns.IsPlain(line))
            {
                g.DrawString(line, font, ink, x, y, Format);
            }
            else
            {
                // Emoji and the like are not in the game's font and would be drawn as empty boxes.
                GlyphRuns.Draw(g, Meter, line, font, ink, x, y, Format);
            }
        }

        // ------------------------------------------------------------------ bold text at every size
        //
        // The font of the original has no bold face. Windows makes it bold by thickening the strokes by a
        // whole number of pixels: one pixel at the sizes of the original window, and still only one pixel
        // on a screen one and a half times as large, where the bold amounts of the money tree would hardly
        // stand out any more. Drawing such a text a second time, shifted to the right by what is missing,
        // makes bold as bold at every size as it is at the original one.

        /// <summary>
        /// How far to the right, in design pixels, the second copy of a bold text of a size is drawn;
        /// 0 when no second copy is needed.
        /// </summary>
        private static float BoldShift(float points)
        {
            if (_zoom < 1.05f || _zoom > 16f)
            {
                return 0f;
            }

            float original = Thickening(points, 1f);
            float now = Thickening(points, _zoom);
            if (original <= 0f || now < 0f)
            {
                return 0f;
            }

            // Less than a tenth of a pixel is not worth a second drawing.
            float missing = original * _zoom - now;
            return missing >= 0.1f ? missing / _zoom : 0f;
        }

        /// <summary>
        /// By how many pixels the strokes of bold text are thicker than those of plain text when a design
        /// pixel is <paramref name="zoom"/> pixels wide; negative when that cannot be found out. Remembered.
        /// </summary>
        private static float Thickening(float points, float zoom)
        {
            long key = ((long)FontKey(points, true) << 32) | (uint)Math.Round(zoom * 64f);
            float thickening;
            if (!ThickeningCache.TryGetValue(key, out thickening))
            {
                thickening = MeasureThickening(points, (float)Math.Round(zoom * 64f) / 64f);
                if (ThickeningCache.Count >= ThickeningsKept)
                {
                    ThickeningCache.Clear();
                }

                ThickeningCache[key] = thickening;
            }

            return thickening;
        }

        /// <summary>Draws the stem of a letter plain and bold, as large as on the device, and compares the two.</summary>
        private static float MeasureThickening(float points, float zoom)
        {
            float size = points * DesignSurface.PixelsPerPoint * zoom;
            if (size < 4f || size > 600f)
            {
                return -1f;
            }

            try
            {
                FontFamily family = FontFor(points, true).FontFamily;
                int width = (int)Math.Ceiling(size) + 8;
                int height = (int)Math.Ceiling(size * 1.5f) + 8;
                using (var probe = new Bitmap(width, height, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(probe))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    float plain = StemOf(g, probe, family, size, FontStyle.Regular);
                    float bold = StemOf(g, probe, family, size, FontStyle.Bold);
                    return Math.Max(0f, bold - plain);
                }
            }
            catch (Exception ex) when (IsDrawingProblem(ex))
            {
                return -1f;
            }
        }

        /// <summary>How many pixels wide the stem of an "l" is, counted across its middle.</summary>
        private static float StemOf(Graphics g, Bitmap probe, FontFamily family, float size, FontStyle style)
        {
            g.Clear(Color.White);
            using (var font = new Font(family, size, style, GraphicsUnit.Pixel))
            {
                g.DrawString("l", font, Brushes.Black, 4f, 4f, Format);
            }

            g.Flush();
            int row = Math.Min(probe.Height - 1, 4 + (int)(size * 0.55f));
            float stem = 0f;
            for (int x = 0; x < probe.Width; x++)
            {
                stem += (255 - probe.GetPixel(x, row).R) / 255f;
            }

            return stem;
        }

        // ------------------------------------------------------------------ fitting texts

        private static Rule BigRule(int id, float width, int spareLines)
        {
            return new Rule
            {
                Id = id,
                MaxPoints = BigPoints,
                MinPoints = 12f,
                Width = width,
                Height = BigRow,
                SpareLines = spareLines,
                Left = BigLeft,
                Right = BigRight,
                Row = BigRow
            };
        }

        private static Rule TreeRule(int id, bool bold, int spareLines)
        {
            return new Rule
            {
                Id = id,
                MaxPoints = TreePoints,
                MinPoints = 9f,
                Width = DesignSurface.DesignWidth - Edge - TreeRight - (952f + TreeLeft),
                Height = TreeRow,
                SpareLines = spareLines,
                Bold = bold,
                Left = TreeLeft,
                Right = TreeRight,
                Row = TreeRow,
                Centred = true
            };
        }

        /// <summary>The lines and the size at which a text fits the place of its kind. Remembered.</summary>
        private static Fit FitText(string text, Rule rule)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Fit.Nothing;
            }

            var key = new TextKey(text, rule.Id);
            Fit fit;
            if (!FitCache.TryGetValue(key, out fit))
            {
                fit = Compute(text, rule);
                if (FitCache.Count >= FitsKept)
                {
                    FitCache.Clear();
                }

                FitCache[key] = fit;
            }

            return fit;
        }

        private static Fit Compute(string raw, Rule rule)
        {
            string text = Clean(raw);
            if (text.Length == 0)
            {
                return Fit.Nothing;
            }

            FontStyle style = rule.Bold ? FontStyle.Bold : FontStyle.Regular;

            // The rule of the build brief: shrink a single line, or break a choice into two lines.
            FittedText fitted = TextFit.Layout(text, rule.MaxPoints, rule.MinPoints, rule.Width, rule.Height, rule.Lines, rule.WrapBelow, style);
            string[] lines = LinesOf(fitted);
            float points = fitted.Points;
            if (Fits(lines, points, rule))
            {
                return new Fit(lines, points, false);
            }

            // A text longer than that rule allows for must still not be cut off or run into its neighbour:
            // break it into more lines at a smaller size ...
            if (rule.SpareLines > 1 && rule.MinPoints > SpareMinPoints)
            {
                fitted = TextFit.Layout(text, rule.MinPoints, SpareMinPoints, rule.Width, rule.Height, rule.SpareLines, float.MaxValue, style);
                lines = LinesOf(fitted);
                points = fitted.Points;
                if (Fits(lines, points, rule))
                {
                    return new Fit(lines, points, false);
                }
            }

            // ... and if that is not enough either, make it as small as it takes. (A line so wide
            // that it comes out at the smallest size whatever its width is not measured to its end.)
            float scale = 1f;
            float widest = Widest(lines, points, rule.Bold, rule.Width * Math.Max(1f, points / LeastPoints));
            if (widest > rule.Width)
            {
                scale = rule.Width / widest;
            }

            float tall = lines.Length * TextFit.LineHeight(points);
            if (lines.Length > 1 && tall > rule.Height)
            {
                scale = Math.Min(scale, rule.Height / tall);
            }

            points = Math.Max(LeastPoints, (float)Math.Floor(points * scale * 4f) / 4f);
            if (Fits(lines, points, rule))
            {
                return new Fit(lines, points, false);
            }

            // Longer than anything a show would use, and too long at the smallest size anyone can read:
            // its beginning, in as many lines as its place holds, ending in three dots - so that nobody
            // takes the part that fits for the whole text, and no letter is cut in half at the edge.
            int room = Math.Min(Math.Max(rule.Lines, rule.SpareLines), (int)((rule.Height + 0.5f) / TextFit.LineHeight(points)));
            float size = points;
            float width = rule.Width + 0.5f;
            bool bold = rule.Bold;
            bool cut;
            lines = TextFit.Clip(text, Math.Max(1, room), line => WidthOf(line, size, bold) <= width, out cut);
            bool tight = !Fits(lines, points, rule);
            return new Fit(lines, points, tight, cut || tight);
        }

        /// <summary>
        /// The texts of a question of which this screen can show only the beginning, because they are too
        /// long for their places even at the smallest size: "the topic", "question line 2", "choice C".
        /// Empty for a question that is shown whole. The import page warns the host with it; it says
        /// nothing about which choice is correct.
        /// </summary>
        public static IList<string> TextsCutShort(Question question)
        {
            var cut = new List<string>();
            if (question == null)
            {
                return cut;
            }

            lock (Gate)
            {
                // The topic stands on the question page and in the money tree.
                if (FitText(question.Topic, TopicRule).Cut || FitText(question.Topic, TreeTopicRule).Cut)
                {
                    cut.Add("the topic");
                }

                for (int i = 0; i < question.Lines.Count; i++)
                {
                    if (FitText(question.Lines[i], LineRule).Cut)
                    {
                        cut.Add("question line " + (i + 1));
                    }
                }

                for (int i = 0; i < question.Choices.Count; i++)
                {
                    if (FitText(question.ChoiceLabel((AnswerChoice)i), ChoiceRule).Cut)
                    {
                        cut.Add("choice " + (char)('A' + i));
                    }
                }
            }

            return cut;
        }

        private static string[] LinesOf(FittedText fitted)
        {
            return fitted.LineCount > 1
                ? fitted.Text.Split(new[] { "\r\n" }, StringSplitOptions.None)
                : new[] { fitted.Text };
        }

        private static bool Fits(string[] lines, float points, Rule rule)
        {
            if (lines.Length > 1 && lines.Length * TextFit.LineHeight(points) > rule.Height + 0.5f)
            {
                return false;
            }

            return Widest(lines, points, rule.Bold, rule.Width + 0.5f) <= rule.Width + 0.5f;
        }

        /// <summary>
        /// The text without line breaks, tabs and other control characters (they would start new lines where
        /// there is no room for them); nothing at all for a text of blanks only.
        /// </summary>
        private static string Clean(string text)
        {
            char[] changed = null;
            for (int i = 0; i < text.Length; i++)
            {
                char letter = text[i];
                if (char.IsControl(letter) || letter == '\u2028' || letter == '\u2029')
                {
                    if (changed == null)
                    {
                        changed = text.ToCharArray();
                    }

                    changed[i] = ' ';
                }
            }

            string clean = changed == null ? text : new string(changed);
            return clean.Trim().Length == 0 ? string.Empty : clean;
        }

        private static string NumberText(int value)
        {
            return value >= 0 && value < Numbers.Length
                ? Numbers[value]
                : value.ToString(CultureInfo.InvariantCulture);
        }

        private static float Widest(string[] lines, float points, bool bold)
        {
            float widest = 0f;
            for (int i = 0; i < lines.Length; i++)
            {
                widest = Math.Max(widest, WidthOf(lines[i], points, bold));
            }

            return widest;
        }

        /// <summary>
        /// The width of the widest line for comparing it with a ceiling: of a line far wider than
        /// that, only a beginning is measured (see <see cref="TextFit.WidthUpTo"/>).
        /// </summary>
        private static float Widest(string[] lines, float points, bool bold, float ceiling)
        {
            float widest = 0f;
            for (int i = 0; i < lines.Length; i++)
            {
                widest = Math.Max(widest, TextFit.WidthUpTo(lines[i], ceiling, part => WidthOf(part, points, bold)));
            }

            return widest;
        }

        /// <summary>Width of a line of text in design pixels. Remembered.</summary>
        private static float WidthOf(string text, float points, bool bold)
        {
            var key = new TextKey(text, FontKey(points, bold));
            float width;
            if (!WidthCache.TryGetValue(key, out width))
            {
                width = GlyphRuns.IsPlain(text)
                    ? Meter.MeasureString(text, FontFor(points, bold), PointF.Empty, Format).Width
                    : GlyphRuns.Measure(Meter, text, FontFor(points, bold), Format).Width;
                if (WidthCache.Count >= WidthsKept)
                {
                    WidthCache.Clear();
                }

                WidthCache[key] = width;
            }

            return width;
        }

        // ------------------------------------------------------------------ fonts, brushes and other tools

        private static int FontKey(float points, bool bold)
        {
            // Sizes are kept in quarter points.
            return (int)Math.Round(points * 4f) * 2 + (bold ? 1 : 0);
        }

        private static Font FontFor(float points, bool bold)
        {
            int key = FontKey(points, bold);
            Font font;
            if (!FontCache.TryGetValue(key, out font))
            {
                // Pixel units: the picture must not depend on the resolution of the display.
                float size = Math.Max(1f, key / 2 / 4f * DesignSurface.PixelsPerPoint);
                try
                {
                    font = new Font(DesignSurface.FontName, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                }
                catch (ArgumentException)
                {
                    font = new Font(FontFamily.GenericSansSerif, size, FontStyle.Regular, GraphicsUnit.Pixel);
                }

                FontCache[key] = font;
            }

            return font;
        }

        private static SolidBrush BrushFor(Color color)
        {
            int key = color.ToArgb();
            SolidBrush brush;
            if (!BrushCache.TryGetValue(key, out brush))
            {
                brush = new SolidBrush(Color.FromArgb(key));
                BrushCache[key] = brush;
            }

            return brush;
        }

        /// <summary>How far below the top of a line its baseline lies, as a part of the font size.</summary>
        private static float Ascent(bool bold)
        {
            int index = bold ? 1 : 0;
            if (AscentCache[index] <= 0f)
            {
                Font font = FontFor(BigPoints, bold);
                FontFamily family = font.FontFamily;
                int em = family.GetEmHeight(font.Style);
                AscentCache[index] = em > 0 ? family.GetCellAscent(font.Style) / (float)em : 0.92f;
            }

            return AscentCache[index];
        }

        /// <summary>
        /// Throws away fonts and brushes when unusually many have gathered. Called before anything is drawn,
        /// so that nothing in use is thrown away.
        /// </summary>
        private static void TidyCaches()
        {
            if (FontCache.Count > FontsKept)
            {
                ReleaseFonts();
            }

            if (BrushCache.Count > BrushesKept)
            {
                ReleaseBrushes();
            }
        }

        private static void ReleaseFonts()
        {
            foreach (Font font in FontCache.Values)
            {
                font.Dispose();
            }

            FontCache.Clear();
        }

        private static void ReleaseBrushes()
        {
            foreach (SolidBrush brush in BrushCache.Values)
            {
                brush.Dispose();
            }

            BrushCache.Clear();
        }

        /// <summary>
        /// Gives back the fonts, the brushes and the pictures that are kept between paints, when the program
        /// ends. Whatever is needed after that is simply made again.
        /// </summary>
        private static void ReleaseEverything(object sender, EventArgs e)
        {
            lock (Gate)
            {
                ReleaseFonts();
                ReleaseBrushes();
                LogoPicture.Release();
                PassPicture.Release();
                AskTheAudiencePicture.Release();
                AskAFriendPicture.Release();
                TrustPicture.Release();
                DoubleDipPicture.Release();
            }
        }

        private static bool IsDrawingProblem(Exception problem)
        {
            return problem is ArgumentException
                   || problem is ExternalException
                   || problem is InvalidOperationException
                   || problem is OutOfMemoryException;
        }

        private static StringFormat CreateFormat()
        {
            // The same way of measuring as TextFit, so that a text takes the room TextFit said it would.
            // An ampersand is shown as it is written.
            var format = new StringFormat(StringFormat.GenericTypographic);
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            format.HotkeyPrefix = HotkeyPrefix.None;
            return format;
        }

        private static Graphics CreateMeter()
        {
            Graphics meter = Graphics.FromImage(MeterCanvas);
            meter.PageUnit = GraphicsUnit.Pixel;
            meter.TextRenderingHint = TextRenderingHint.AntiAlias;
            return meter;
        }

        private static ImageAttributes CreateMirrored()
        {
            // Lets a scaled picture continue past its edges, which keeps the edges clean.
            var attributes = new ImageAttributes();
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            return attributes;
        }

        private static string[] CreateLetters()
        {
            var letters = new string[LetterCount];
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i] = ((char)(FirstLetter + i)).ToString();
            }

            return letters;
        }

        private static string[] CreateNumbers()
        {
            var numbers = new string[101];
            for (int i = 0; i < numbers.Length; i++)
            {
                numbers[i] = i.ToString(CultureInfo.InvariantCulture);
            }

            return numbers;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CursorPoint
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out CursorPoint point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);

        // ------------------------------------------------------------------ pictures

        /// <summary>
        /// One of the program's pictures. It is fetched once and kept, together with copies scaled exactly
        /// to the sizes it is shown at, so that painting it again costs next to nothing. A picture that
        /// could not be fetched is asked for again when it is drawn again, a few times.
        /// </summary>
        private sealed class Picture
        {
            // The Player Screen and a small view of it on the host's window show a picture at two sizes
            // each (the logo is larger at the start than at the end of a show).
            private const int CopiesKept = 4;
            private const long PixelsKept = 16L * 1000 * 1000;
            private const long LargestCopy = 64L * 1000 * 1000;

            // Scaling with care costs about a tenth of a second for a picture that fills a display, and
            // next to nothing for the small pictures: only larger ones than this are ever drawn roughly.
            private const long RoughAbove = 200L * 1000;

            // A picture that could not be fetched is asked for again this many times at most: every
            // try costs the reading of a picture, and one that is spoiled for good must not cost that
            // at every paint.
            private const int MostFetches = 8;

            private readonly Func<Bitmap> _fetch;
            private readonly List<Bitmap> _sizes = new List<Bitmap>();              // the picture, then half of it, a quarter ...
            private readonly List<ScaledCopy> _copies = new List<ScaledCopy>();     // the one used last comes first
            private bool _fetched;
            private int _fetches;

            public Picture(Func<Bitmap> fetch)
            {
                _fetch = fetch;
            }

            /// <summary>Draws the picture stretched over a box that is given in design pixels.</summary>
            public void Draw(Graphics g, RectangleF box)
            {
                if (!box.IntersectsWith(_painted))
                {
                    return;
                }

                Fetch();
                if (_sizes.Count == 0)
                {
                    return;
                }

                try
                {
                    Rectangle pixels;
                    SizeF size;
                    if (PixelsOf(g, box, out pixels, out size))
                    {
                        if (pixels.Width < 1 || pixels.Height < 1)
                        {
                            return;
                        }

                        // A window that is being resized shows every size for a moment only: making a
                        // careful copy for each would make it follow the mouse in jerks.
                        bool rough = _quick && (long)pixels.Width * pixels.Height > RoughAbove;
                        ScaledCopy copy = CopyFor(pixels.Width, pixels.Height, !rough);
                        if (copy != null)
                        {
                            Stamp(g, copy.Pixels, pixels);
                            return;
                        }

                        if (rough)
                        {
                            Stretch(g, SizeFor(pixels.Width, pixels.Height), box, InterpolationMode.NearestNeighbor);
                            _roughly = true;
                            return;
                        }
                    }

                    Stretch(
                        g,
                        SizeFor((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height)),
                        box,
                        InterpolationMode.HighQualityBicubic);
                }
                catch (Exception ex) when (IsDrawingProblem(ex))
                {
                    // A picture that cannot be drawn must not take the texts of the screen with it.
                    // The canvas hears of it and paints again a moment later (see OnPaint).
                    _pictureMissing = true;
                }
            }

            /// <summary>
            /// Finds the pixels a box covers on the device. False when the box is not an upright rectangle
            /// there (a rotated drawing, a printer with units of its own): then GDI+ has to do the scaling.
            /// </summary>
            private static bool PixelsOf(Graphics g, RectangleF box, out Rectangle pixels, out SizeF size)
            {
                pixels = Rectangle.Empty;

                Corners[0] = box.Location;
                Corners[1] = new PointF(box.Right, box.Top);
                Corners[2] = new PointF(box.Left, box.Bottom);
                g.TransformPoints(CoordinateSpace.Device, CoordinateSpace.World, Corners);
                PointF corner = Corners[0];
                PointF right = Corners[1];
                PointF bottom = Corners[2];
                size = new SizeF(Distance(corner, right), Distance(corner, bottom));

                Corners[0] = new PointF(0f, 0f);
                Corners[1] = new PointF(1f, 0f);
                Corners[2] = new PointF(0f, 1f);
                g.TransformPoints(CoordinateSpace.Device, CoordinateSpace.Page, Corners);
                bool plainPage = Distance(Corners[0], new PointF(0f, 0f)) < 0.001f
                                 && Distance(Corners[1], new PointF(1f, 0f)) < 0.001f
                                 && Distance(Corners[2], new PointF(0f, 1f)) < 0.001f;
                bool upright = Math.Abs(right.Y - corner.Y) < 0.01f
                               && Math.Abs(bottom.X - corner.X) < 0.01f
                               && right.X > corner.X
                               && bottom.Y > corner.Y;
                if (!plainPage || !upright)
                {
                    return false;
                }

                pixels = Rectangle.FromLTRB(
                    (int)Math.Round(corner.X),
                    (int)Math.Round(corner.Y),
                    (int)Math.Round(right.X),
                    (int)Math.Round(bottom.Y));
                return true;
            }

            private static float Distance(PointF a, PointF b)
            {
                float x = a.X - b.X;
                float y = a.Y - b.Y;
                return (float)Math.Sqrt(x * x + y * y);
            }

            /// <summary>Puts a copy of exactly the right size onto its pixels, without any scaling.</summary>
            private static void Stamp(Graphics g, Bitmap copy, Rectangle pixels)
            {
                GraphicsState before = g.Save();
                try
                {
                    g.ResetTransform();
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(copy, pixels, 0, 0, pixels.Width, pixels.Height, GraphicsUnit.Pixel);
                }
                finally
                {
                    g.Restore(before);
                }
            }

            private static void Stretch(Graphics g, Bitmap source, RectangleF box, InterpolationMode mode)
            {
                GraphicsState before = g.Save();
                try
                {
                    g.InterpolationMode = mode;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    Corners[0] = box.Location;
                    Corners[1] = new PointF(box.Right, box.Top);
                    Corners[2] = new PointF(box.Left, box.Bottom);
                    g.DrawImage(source, Corners, new RectangleF(0f, 0f, source.Width, source.Height), GraphicsUnit.Pixel, Mirrored);
                }
                finally
                {
                    g.Restore(before);
                }
            }

            /// <summary>Gives back the picture and its copies. It is fetched again when it is drawn again.</summary>
            public void Release()
            {
                foreach (ScaledCopy copy in _copies)
                {
                    copy.Pixels.Dispose();
                }

                foreach (Bitmap size in _sizes)
                {
                    size.Dispose();
                }

                _copies.Clear();
                _sizes.Clear();
                _fetched = false;
                _fetches = 0;
            }

            private void Fetch()
            {
                if (_fetched || _fetches >= MostFetches)
                {
                    return;
                }

                // Asked for once only when all goes well: the program's resources hand out a new copy
                // of a picture every time.
                _fetches++;
                Bitmap original = null;
                try
                {
                    original = _fetch();
                    if (original != null)
                    {
                        // A picture whose data cannot be read says so only when it is used.
                        if (original.Width < 1 || original.Height < 1)
                        {
                            throw new ArgumentException("The picture is empty.");
                        }

                        _sizes.Add(original);
                    }

                    _fetched = true;
                }
                catch (Exception)
                {
                    // Whatever is wrong with a picture, the show goes on without it: every text is
                    // still drawn. The canvas hears of it and paints again a moment later (see
                    // OnPaint); the picture is then asked for once more.
                    if (original != null)
                    {
                        try
                        {
                            original.Dispose();
                        }
                        catch (Exception)
                        {
                            // Nothing more can be done about a picture that cannot even be given back.
                        }
                    }

                    _pictureMissing = true;
                }
            }

            /// <summary>
            /// The kept copy of a size in pixels. If there is none it is made now when
            /// <paramref name="make"/> says so; null if there is none and none is or can be made.
            /// </summary>
            private ScaledCopy CopyFor(int width, int height, bool make)
            {
                for (int i = 0; i < _copies.Count; i++)
                {
                    ScaledCopy copy = _copies[i];
                    if (copy.Width == width && copy.Height == height)
                    {
                        if (i > 0)
                        {
                            _copies.RemoveAt(i);
                            _copies.Insert(0, copy);
                        }

                        return copy;
                    }
                }

                if (!make || (long)width * height > LargestCopy)
                {
                    return null;
                }

                Bitmap pixels = Scaled(SizeFor(width, height), width, height);
                if (pixels == null)
                {
                    return null;
                }

                var made = new ScaledCopy(pixels, width, height);
                _copies.Insert(0, made);

                long kept = 0;
                for (int i = 0; i < _copies.Count; i++)
                {
                    kept += (long)_copies[i].Width * _copies[i].Height;
                    if (i > 0 && (i >= CopiesKept || kept > PixelsKept))
                    {
                        for (int old = _copies.Count - 1; old >= i; old--)
                        {
                            _copies[old].Pixels.Dispose();
                            _copies.RemoveAt(old);
                        }

                        break;
                    }
                }

                return made;
            }

            /// <summary>
            /// The smallest kept size of the picture that is not smaller than what is asked for. Scaling
            /// down from a size close to the wanted one is quick and loses nothing.
            /// </summary>
            private Bitmap SizeFor(int width, int height)
            {
                int index = 0;
                while (true)
                {
                    Bitmap current = _sizes[index];
                    int halfWidth = (current.Width + 1) / 2;
                    int halfHeight = (current.Height + 1) / 2;
                    if (halfWidth < width || halfHeight < height || halfWidth < 16 || halfHeight < 16)
                    {
                        break;
                    }

                    if (index + 1 == _sizes.Count)
                    {
                        Bitmap half = Scaled(current, halfWidth, halfHeight);
                        if (half == null)
                        {
                            break;
                        }

                        _sizes.Add(half);
                    }

                    index++;
                }

                return _sizes[index];
            }

            /// <summary>A copy of a picture at a size in pixels, scaled with care; null if it cannot be made.</summary>
            private static Bitmap Scaled(Bitmap source, int width, int height)
            {
                Bitmap result = null;
                try
                {
                    int sourceWidth = source.Width;
                    int sourceHeight = source.Height;
                    result = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
                    using (Graphics g = Graphics.FromImage(result))
                    {
                        bool sameSize = sourceWidth == width && sourceHeight == height;
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.SmoothingMode = SmoothingMode.None;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.InterpolationMode = sameSize ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                        g.DrawImage(source, new Rectangle(0, 0, width, height), 0, 0, sourceWidth, sourceHeight, GraphicsUnit.Pixel, Mirrored);
                    }

                    return result;
                }
                catch (Exception ex) when (IsDrawingProblem(ex))
                {
                    if (result != null)
                    {
                        result.Dispose();
                    }

                    return null;
                }
            }
        }

        /// <summary>A picture scaled to a size in pixels.</summary>
        private sealed class ScaledCopy
        {
            public readonly Bitmap Pixels;
            public readonly int Width;
            public readonly int Height;

            public ScaledCopy(Bitmap pixels, int width, int height)
            {
                Pixels = pixels;
                Width = width;
                Height = height;
            }
        }
    }
}
