using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// Base class of the pages shown inside the host's window (welcome, opening, money tree, question,
    /// winnings). A page lays its controls out on a <see cref="DesignSurface"/>, so it keeps the proportions
    /// of the original 1264 x 681 windows at any window size.
    /// </summary>
    public class HostPage : UserControl
    {
        /// <summary>The shortest time for which a second press is ignored (see <see cref="SecondPressGuardMilliseconds"/>).</summary>
        public const int DoubleClickGuardMilliseconds = 400;

        /// <summary>
        /// A second press on the main button within this time is ignored: a double click must not skip a
        /// step (two steps at once would, for one, show the choices and start the clock before the host
        /// has read the question out). It is the time Windows itself allows between the two clicks of a
        /// double click on this computer - the host's own setting - but at least 400 ms and at most a second.
        /// </summary>
        public static int SecondPressGuardMilliseconds
        {
            get { return Math.Min(1000, Math.Max(DoubleClickGuardMilliseconds, SystemInformation.DoubleClickTime)); }
        }

        /// <summary>What was last asked of a control through <see cref="SetVisible"/> and <see cref="SetEnabled"/>.</summary>
        private sealed class Asked
        {
            public bool? Visible;
            public bool? Enabled;
        }

        private static readonly ConditionalWeakTable<Control, Asked> Requests = new ConditionalWeakTable<Control, Asked>();

        /// <summary>
        /// The smallest letters of the host's pages - 6 point on the design surface - as Windows draws
        /// them in windows of every size. Windows makes letters in whole pixels: a window a little
        /// larger than another gets letters a whole pixel higher, and letters this small are then up
        /// to a third wider than their share of the page. A text near the limit of its row is
        /// therefore whole in one window and cut in another. The import page asks here, with the
        /// letters themselves, whether a text is whole in every window that the displays of this
        /// computer leave room for; no factor for "wider letters" is guessed.
        /// </summary>
        protected static class LastResortLetters
        {
            /// <summary>The size on the design surface, in points.</summary>
            public const float Points = 6f;

            /// <summary>
            /// The smallest page counted with: half the design. The smallest window, with the tallest
            /// bar below the page, leaves a little more than that.
            /// </summary>
            private const float SmallestScale = 0.5f;

            /// <summary>The highest letters ever counted with, in pixels: a page eight times the design.</summary>
            public const int HighestPixels = 64;

            private static readonly Font[] Fonts = new Font[HighestPixels + 1];

            /// <summary>
            /// The largest a window can be: Windows lets none be larger than all displays together.
            /// (Asked through this so that a check can stand in for other displays.)
            /// </summary>
            internal static Func<Size> LargestWindow = () => SystemInformation.MaxWindowTrackSize;

            /// <summary>
            /// The highest the letters can be on the displays that are present, in pixels: those of a
            /// page in the largest window. Letters higher than that are not measured - on one
            /// ordinary display that leaves nine sizes of some sixty. What was found is found again
            /// when the displays change (see <see cref="WelcomePage.DisplaysChanged"/>).
            /// </summary>
            public static int HighestNow
            {
                get
                {
                    Size window = LargestWindow();
                    float scale = Math.Min(
                        window.Width / (float)DesignSurface.DesignWidth,
                        window.Height / (float)DesignSurface.DesignHeight);
                    float design = Points * DesignSurface.PixelsPerPoint;
                    int lowest = (int)Math.Floor(design * SmallestScale) + 1;
                    return Math.Max(lowest, Math.Min(HighestPixels, (int)Math.Floor(design * scale) + 1));
                }
            }

            /// <summary>
            /// How far under a whole number of pixels the fonts of this rule are made. Windows
            /// measures and draws a text in letters of the next whole number of pixels at or above
            /// the size of its font, and works that size out by way of points and the scaling of
            /// the main display. With a scaling of 125 or 175 percent the sum comes out a little
            /// above the whole number for many sizes: a font of exactly 12 pixels would be measured
            /// in letters of 13. A hair under the whole number, every scaling gives the number.
            /// </summary>
            internal const float Hair = 0.001f;

            private static Font FontOf(int pixels)
            {
                if (Fonts[pixels] == null)
                {
                    Fonts[pixels] = new Font(DesignSurface.FontName, pixels - Hair, FontStyle.Regular, GraphicsUnit.Pixel);
                }

                return Fonts[pixels];
            }

            /// <summary>
            /// Calls <paramref name="look"/> for every height the letters can have on the displays
            /// present, from the lowest on, until it answers false: with the font, its height in pixels, and the smallest
            /// and the largest scale of a page (device pixels for a design pixel) at which Windows
            /// uses that font. A box is at its narrowest at the smallest scale, so what fits there
            /// fits at every scale of the font. True when every answer was true.
            /// </summary>
            public static bool AtEverySize(Func<Font, int, float, float, bool> look)
            {
                // DesignSurface.FontFor asks for this many pixels times the scale, and Windows takes
                // the next whole number of pixels at or above what is asked for.
                float design = Points * DesignSurface.PixelsPerPoint;
                int highest = HighestNow;
                for (int pixels = (int)Math.Floor(design * SmallestScale) + 1; pixels <= highest; pixels++)
                {
                    if (!look(FontOf(pixels), pixels, Math.Max(SmallestScale, (pixels - 1) / design), pixels / design))
                    {
                        return false;
                    }
                }

                return true;
            }

            /// <summary>
            /// The least a length of the design surface is on screen at a scale or above, in whole
            /// pixels: the two edges of a box are rounded to whole pixels, each on its own.
            /// </summary>
            public static int Least(int designLength, float scale)
            {
                return Math.Max(1, (int)Math.Floor(designLength * scale) - 1);
            }
        }

        /// <summary>
        /// The widths of lines in the letters of <see cref="LastResortLetters"/>, as Windows measures
        /// them - without asking Windows about every line. The rule of very long texts measures each
        /// text in the letters of every size, whole and in parts, and Windows takes about a hundred
        /// times as long over a line of Japanese or Chinese (which it draws with the help of other
        /// fonts) as over a line of English: a set of files with long Japanese texts kept the window
        /// busy for many seconds. Windows adds up the widths of the characters of a line and a margin
        /// that depends on the font alone. So each character is measured once for each font, and the
        /// lines are added up here. That holds for the characters Windows draws in the same way
        /// wherever they stand: those the font itself has, the East Asian ones (which it takes from
        /// the fonts linked to this one) and the Korean syllables. It need not hold for a sign the
        /// font lacks (a star, a circled digit): a neighbour that takes it into its run changes the
        /// font Windows draws it from. Such a sign is tried out among neighbours of every kind first
        /// (<see cref="WidthOfSign"/>). A line with one that fails, or with one that comes after
        /// <see cref="MostSignsTried"/> others, as a line with any other
        /// character that does not stand on its own (an accent that joins the letter before it,
        /// Arabic, Thai, an emoji), is measured as a whole, as before.
        /// </summary>
        protected sealed class LineWidths
        {
            /// <summary>The most characters that are noted for one font; a line with others is measured whole.</summary>
            private const int MostCharacters = 4000;

            /// <summary>Noted in place of a width: the character is not added up, the font itself does not have it.</summary>
            private const int NotAddedUp = int.MinValue;

            /// <summary>The first of the East Asian characters; the ones before it are added up only where the font itself has them.</summary>
            private const char FirstEastAsian = '\u3000';

            private const char IdeographicSpace = '\u3000';

            /// <summary>The first of the signs that are tried out where the font lacks them; a line with a letter, a digit or a dash it lacks is measured whole.</summary>
            private const char FirstSign = '\u2100';

            /// <summary>One neighbour of every kind a sign can stand beside. No blank stands beside the ideographic space here.</summary>
            private const string Neighbours = "\u3000a\u3042\u6F22\uD55C\u3001\u2014 1";

            /// <summary>
            /// The most signs that are tried out for one height of the letters; a line with a further one
            /// is measured whole. A trial takes two measurings, a short line only one: texts made of
            /// hundreds of different signs would take many times as long with a trial for each of them
            /// as without any. No ordinary set of questions has more than a few dozen of them.
            /// </summary>
            private const int MostSignsTried = 50;

            private const uint MarkMissingGlyphs = 1;
            private const ushort MissingGlyph = 0xFFFF;
            private const uint GdiError = 0xFFFFFFFF;

            private readonly Func<string, Font, int> _measure;
            private readonly Func<string, Font, bool[]> _inTheFont;
            private readonly Dictionary<char, int>[] _advances = new Dictionary<char, int>[LastResortLetters.HighestPixels + 1];
            private readonly int[] _margins = new int[LastResortLetters.HighestPixels + 1];
            private readonly int[] _signsTried = new int[LastResortLetters.HighestPixels + 1];
            private readonly int[] _neighbourWidths = new int[LastResortLetters.HighestPixels + 1];
            private bool[] _fontHas;

            /// <summary>Creates the widths for one way of measuring.</summary>
            /// <param name="measure">The width of a whole line in a font, as Windows measures it.</param>
            public LineWidths(Func<string, Font, int> measure)
                : this(measure, InTheFont)
            {
            }

            /// <summary>Creates the widths for one way of measuring and one way of asking what a font has.</summary>
            /// <param name="measure">The width of a whole line in a font, as Windows measures it.</param>
            /// <param name="inTheFont">For each character of a text: does the font itself have it?</param>
            internal LineWidths(Func<string, Font, int> measure, Func<string, Font, bool[]> inTheFont)
            {
                if (measure == null)
                {
                    throw new ArgumentNullException(nameof(measure));
                }

                if (inTheFont == null)
                {
                    throw new ArgumentNullException(nameof(inTheFont));
                }

                _measure = measure;
                _inTheFont = inTheFont;
            }

            /// <summary>
            /// The width of a line in the font of <see cref="LastResortLetters"/> that is
            /// <paramref name="pixels"/> high: what the way of measuring says about the whole line.
            /// </summary>
            public int Of(string line, Font font, int pixels)
            {
                if (string.IsNullOrEmpty(line))
                {
                    return 0;
                }

                if (pixels < 0 || pixels >= _advances.Length || !StandAlone(line))
                {
                    return _measure(line, font);
                }

                Dictionary<char, int> advances = _advances[pixels];
                if (advances == null)
                {
                    // The margin: what one letter measures more than a second one adds.
                    int one = _measure("x", font);
                    _margins[pixels] = one - (_measure("xx", font) - one);
                    advances = new Dictionary<char, int>();
                    _advances[pixels] = advances;
                }

                int width = _margins[pixels];
                for (int i = 0; i < line.Length; i++)
                {
                    int advance;
                    if (!advances.TryGetValue(line[i], out advance))
                    {
                        if (advances.Count >= MostCharacters)
                        {
                            return _measure(line, font);
                        }

                        advance = MustBeInTheFont(line[i]) && !FontHas(line[i], font)
                            ? WidthOfSign(line[i], font, pixels)
                            : _measure(line[i].ToString(), font) - _margins[pixels];
                        advances[line[i]] = advance;
                    }

                    if (advance == NotAddedUp)
                    {
                        return _measure(line, font);
                    }

                    width += advance;
                }

                return width;
            }

            /// <summary>
            /// What a sign the font lacks adds to the width of a line - if it adds the same alone and
            /// behind each of the <see cref="Neighbours"/>, with the next of them behind it. If it
            /// does not, the font it is drawn from depends on where it stands: <see cref="NotAddedUp"/>.
            /// So it is for every further sign once <see cref="MostSignsTried"/> were tried out.
            /// </summary>
            private int WidthOfSign(char sign, Font font, int pixels)
            {
                if (sign < FirstSign || _signsTried[pixels] >= MostSignsTried)
                {
                    return NotAddedUp;
                }

                if (_signsTried[pixels] == 0)
                {
                    // The same for every sign, so it is measured only before the first of them.
                    _neighbourWidths[pixels] = _measure(Neighbours, font);
                }

                _signsTried[pixels]++;
                var among = new StringBuilder();
                foreach (char neighbour in Neighbours)
                {
                    among.Append(neighbour).Append(sign);
                }

                int alone = _measure(sign.ToString(), font) - _margins[pixels];
                int added = _measure(among.ToString(), font) - _neighbourWidths[pixels];
                return added == Neighbours.Length * alone ? alone : NotAddedUp;
            }

            /// <summary>
            /// True if the font itself has the character. Windows is asked once, about all the
            /// characters at a time: the letters of every size are of one font.
            /// </summary>
            private bool FontHas(char c, Font font)
            {
                if (_fontHas == null)
                {
                    var asked = new List<char>();
                    for (char each = '\0'; each < FirstEastAsian; each++)
                    {
                        if (StandsAlone(each))
                        {
                            asked.Add(each);
                        }
                    }

                    bool[] told = _inTheFont(new string(asked.ToArray()), font);
                    var fontHas = new bool[FirstEastAsian];
                    for (int i = 0; told != null && i < told.Length && i < asked.Count; i++)
                    {
                        fontHas[asked[i]] = told[i];
                    }

                    _fontHas = fontHas;
                }

                return c < _fontHas.Length && _fontHas[c];
            }

            /// <summary>
            /// For each character of a text: true if the font itself has a glyph for it - not one of
            /// the fonts Windows links to it or takes in its place. Where Windows cannot be asked,
            /// false for all of them: their lines are then measured whole.
            /// </summary>
            private static bool[] InTheFont(string characters, Font font)
            {
                var has = new bool[characters.Length];
                IntPtr screen = GetDC(IntPtr.Zero);
                if (screen == IntPtr.Zero)
                {
                    return has;
                }

                IntPtr handle = IntPtr.Zero;
                try
                {
                    handle = font.ToHfont();
                    IntPtr before = SelectObject(screen, handle);
                    var glyphs = new ushort[characters.Length];
                    uint told = GetGlyphIndices(screen, characters, characters.Length, glyphs, MarkMissingGlyphs);
                    SelectObject(screen, before);
                    for (int i = 0; told != GdiError && i < glyphs.Length; i++)
                    {
                        has[i] = glyphs[i] != MissingGlyph;
                    }
                }
                finally
                {
                    if (handle != IntPtr.Zero)
                    {
                        DeleteObject(handle);
                    }

                    ReleaseDC(IntPtr.Zero, screen);
                }

                return has;
            }

            [DllImport("user32.dll")]
            private static extern IntPtr GetDC(IntPtr window);

            [DllImport("user32.dll")]
            private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

            [DllImport("gdi32.dll")]
            private static extern IntPtr SelectObject(IntPtr deviceContext, IntPtr thing);

            [DllImport("gdi32.dll")]
            [return: MarshalAs(UnmanagedType.Bool)]
            private static extern bool DeleteObject(IntPtr thing);

            [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
            private static extern uint GetGlyphIndices(IntPtr deviceContext, string text, int count, [Out] ushort[] glyphs, uint flags);

            /// <summary>
            /// True for a line that can be added up: each of its characters stands on its own
            /// (<see cref="StandsAlone"/>), and so does each ideographic space beside a blank or a
            /// no-break space. Where blanks and ideographic spaces follow each other and an
            /// ideographic space is the first of them, all of them are as wide as alone. Where a
            /// blank is the first, Windows takes them into the run of the characters next to them
            /// and draws the ideographic spaces from the font of that run. Behind kana, a Chinese
            /// character or a letter that is the font they are drawn from alone; behind a Korean
            /// syllable, a dash or a sign it is another one, and they have another width. Behind a
            /// digit, a sign of the English keyboard or a no-break space, and at the beginning of a
            /// line, both sides can decide: then the nearest other character before them and the
            /// nearest one behind them must both be of the first kind. Two no-break spaces next to
            /// each other count as such a beginning wherever they stand.
            /// </summary>
            private static bool StandAlone(string line)
            {
                bool blankFirst = false;
                bool asAlone = true;
                bool settled = false;
                bool open = false;
                for (int i = 0; i < line.Length; i++)
                {
                    char c = line[i];
                    if (!StandsAlone(c))
                    {
                        return false;
                    }

                    if (c == IdeographicSpace || IsBlank(c))
                    {
                        if (i == 0 || (line[i - 1] != IdeographicSpace && !IsBlank(line[i - 1])))
                        {
                            blankFirst = c != IdeographicSpace;
                        }
                        else if (c == '\u00A0' && line[i - 1] == '\u00A0')
                        {
                            blankFirst = true;
                        }

                        settled &= c != '\u00A0';
                        if (c == IdeographicSpace && blankFirst)
                        {
                            if (!asAlone)
                            {
                                return false;
                            }

                            open |= !settled;
                        }
                    }
                    else if (IsKeyboardSign(c))
                    {
                        settled = false;
                    }
                    else
                    {
                        asAlone = LendsTheLinkedFonts(c);
                        settled = true;
                        if (open && !asAlone)
                        {
                            return false;
                        }

                        open = false;
                    }
                }

                return !open;
            }

            /// <summary>True for the digits and signs of the English keyboard, which Windows takes into the run of the characters next to them.</summary>
            private static bool IsKeyboardSign(char c)
            {
                return c <= '\u007E' && !((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));
            }

            /// <summary>
            /// True for a character behind which Windows draws an ideographic space from the font it
            /// draws it from alone, whatever blanks stand between the two: letters, kana, Chinese
            /// characters, their punctuation and the full-width forms. Not for Korean syllables, and
            /// not for dashes, quotation marks, currency signs and the signs that follow them.
            /// </summary>
            private static bool LendsTheLinkedFonts(char c)
            {
                return c < '\u2010' || (c >= FirstEastAsian && !(c >= '\uAC00' && c <= '\uD7A3'));
            }

            private static bool IsBlank(char c)
            {
                return c == ' ' || c == '\u00A0';
            }

            /// <summary>
            /// True for a character whose width in a line can be added up, because it does not
            /// depend on its neighbours: the letters, digits and signs of English and of the other
            /// languages written with Latin, Greek and Cyrillic letters (with their accents built
            /// in), dashes, quotation marks and common signs - these only where the font itself
            /// has them (<see cref="MustBeInTheFont"/>) -, Japanese kana, the Chinese characters,
            /// Korean syllables and the full-width and half-width forms. Not for anything else -
            /// accents on their own, marks without width, the scripts in which letters join, and
            /// the halves of characters beyond the first 65,536 (emoji). Not for the marks of
            /// repeated kana in vertical writing (U+3031 to U+3035), which take the character
            /// before them into their own run. And not for the wavy dash and the part alternation
            /// mark (U+3030, U+303D), which Windows can draw as pictures. The ideographic space
            /// (U+3000) is one of them, but not beside a blank in every line
            /// (<see cref="StandAlone"/>).
            /// </summary>
            internal static bool StandsAlone(char c)
            {
                if (c < '\u0250')
                {
                    // English; Latin letters with accents. No control characters, no soft hyphen.
                    return (c >= '\u0020' && c <= '\u007E') || (c >= '\u00A0' && c != '\u00AD');
                }

                return (c >= '\u0391' && c <= '\u03C9' && c != '\u03A2')
                       || (c >= '\u0400' && c <= '\u0482')
                       || (c >= '\u048A' && c <= '\u04FF')
                       || (c >= '\u2010' && c <= '\u2027')
                       || (c >= '\u2030' && c <= '\u205E' && c != '\u2044')
                       || (c >= '\u20A0' && c <= '\u20BF')
                       || (c >= '\u2100' && c <= '\u218B')
                       || (c >= '\u2190' && c <= '\u22FF')
                       || (c >= '\u2460' && c <= '\u24FF')
                       || (c >= '\u2500' && c <= '\u257F')
                       || (c >= '\u25A0' && c <= '\u25FF')
                       || (c >= '\u2600' && c <= '\u266F')
                       || (c >= IdeographicSpace && c <= '\u3029')
                       || (c >= '\u3036' && c <= '\u303C')
                       || (c >= '\u303E' && c <= '\u303F')
                       || (c >= '\u3041' && c <= '\u3096')
                       || (c >= '\u309B' && c <= '\u30FF')
                       || (c >= '\u3400' && c <= '\u4DBF')
                       || (c >= '\u4E00' && c <= '\u9FFF')
                       || (c >= '\uAC00' && c <= '\uD7A3')
                       || (c >= '\uFF01' && c <= '\uFF9F')
                       || (c >= '\uFFE0' && c <= '\uFFE6');
            }

            /// <summary>
            /// True for a character that is added up only where the font itself has it, or where it
            /// passes a trial (<see cref="WidthOfSign"/>): every one before the East Asian
            /// characters. Windows draws a character the font has from that
            /// font wherever it stands. One it lacks is drawn from another font, and which one
            /// depends on the run Windows puts it in - but for kana, the Chinese characters, their
            /// punctuation and the full-width forms, which always come from the fonts linked to
            /// this one, and for the Korean syllables, which always come from the Korean font.
            /// </summary>
            internal static bool MustBeInTheFont(char c)
            {
                return c < FirstEastAsian;
            }
        }

        private readonly Stopwatch _sinceAdvance = new Stopwatch();
        private int _advancedAt;

        /// <summary>
        /// Raised when the host has finished with something that is not a step of the main button - a
        /// question the page asked ("Second Chance?"), the vote entry - so that the window holds back a
        /// second press for a moment, as it does after a change of page: the key that closed the question
        /// must not, pressed twice, also press the button behind it.
        /// </summary>
        public event EventHandler StepDone;

        /// <summary>Creates an empty page with its design surface.</summary>
        public HostPage()
        {
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
            Surface = new DesignSurface { Dock = DockStyle.Fill };
            Controls.Add(Surface);
        }

        /// <summary>The scaled 1264 x 681 surface that carries the page's controls.</summary>
        protected DesignSurface Surface { get; private set; }

        /// <summary>The show this page works for. Null until a game has been started.</summary>
        public ShowController Controller { get; set; }

        /// <summary>
        /// The control the keyboard belongs on while this page is on screen: the button that carries out
        /// the next step of the show, so that the host can run the show with the Enter key or the space
        /// bar. The host's window puts the keyboard back there whenever Windows has taken it away (a
        /// button that is greyed out while a sound plays loses it). Null: the page looks after itself.
        /// </summary>
        public virtual Control KeyboardHome
        {
            get { return null; }
        }

        /// <summary>
        /// Brings the page up to date. The host's window calls it after every change while the page is the
        /// one on screen, with the controller's current <see cref="ShowController.Host"/> and
        /// <see cref="ShowController.Player"/>. It must be cheap when nothing changed: it runs many times a
        /// second while the clock is running.
        /// </summary>
        public virtual void Render(HostView host, PlayerView player)
        {
        }

        /// <summary>
        /// The host clicked the page's main button: carries out the controller's next step. Returns false
        /// when the click was ignored because it came too soon after the previous one.
        /// </summary>
        protected bool Advance()
        {
            if (Controller == null)
            {
                return false;
            }

            if (_sinceAdvance.IsRunning)
            {
                if (_sinceAdvance.ElapsedMilliseconds >= Presses.LongestWaitMilliseconds)
                {
                    _sinceAdvance.Reset();
                }
                else if (Presses.Between(_advancedAt, Presses.MadeAt()) < SecondPressGuardMilliseconds)
                {
                    // Made too soon after the step before it - whenever the window got round to it.
                    return false;
                }
            }

            _sinceAdvance.Restart();
            _advancedAt = Environment.TickCount;
            Controller.Advance();

            // The step is over only now. When it took a moment (a new page is drawn before this
            // returns), a press made meanwhile was made before the host could see what the first one
            // did: the time counts from here.
            _advancedAt = Environment.TickCount;
            return true;
        }

        /// <summary>Tells the window that the host has finished with a question of the page (see <see cref="StepDone"/>).</summary>
        protected void OnStepDone()
        {
            EventHandler handler = StepDone;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        /// <summary>Adds a label that sizes itself to its text, as nearly all labels of the original do.</summary>
        protected Label AddLabel(string text, int x, int y, float points, FontStyle style = FontStyle.Regular)
        {
            var label = new Label
            {
                AutoSize = true,
                UseMnemonic = false,
                Text = text ?? string.Empty,
                BackColor = Palette.Surface,
                ForeColor = Palette.Text
            };
            return Surface.Place(label, x, y, 0, 0, points, style);
        }

        /// <summary>Adds a label with a fixed size.</summary>
        protected Label AddBox(
            string text,
            int x,
            int y,
            int width,
            int height,
            float points,
            ContentAlignment alignment = ContentAlignment.MiddleLeft,
            FontStyle style = FontStyle.Regular)
        {
            var label = new Label
            {
                AutoSize = false,
                UseMnemonic = false,
                Text = text ?? string.Empty,
                TextAlign = alignment,
                BackColor = Palette.Surface,
                ForeColor = Palette.Text
            };
            return Surface.Place(label, x, y, width, height, points, style);
        }

        /// <summary>Adds a button.</summary>
        protected Button AddButton(string text, int x, int y, int width, int height, float points, EventHandler click = null)
        {
            var button = new Button
            {
                UseMnemonic = false,
                Text = text ?? string.Empty,
                UseVisualStyleBackColor = true
            };
            if (click != null)
            {
                button.Click += click;
            }

            return Surface.Place(button, x, y, width, height, points);
        }

        /// <summary>Adds a picture that is stretched to its box, as the logo and the lifeline icons of the original are.</summary>
        protected PictureBox AddPicture(Image image, int x, int y, int width, int height)
        {
            var picture = new PictureBox
            {
                Image = image,
                SizeMode = PictureBoxSizeMode.StretchImage,
                BackColor = Palette.Surface,
                TabStop = false
            };
            return Surface.Place(picture, x, y, width, height);
        }

        /// <summary>Gives a control the colours of a swatch (or the normal window colours).</summary>
        protected static void Colorize(Control control, Swatch swatch)
        {
            Color back = swatch.Filled ? swatch.Back : Palette.Surface;
            Color fore = swatch.Filled ? swatch.Fore : Palette.Text;
            if (control.BackColor != back)
            {
                control.BackColor = back;
            }

            if (control.ForeColor != fore)
            {
                control.ForeColor = fore;
            }
        }

        /// <summary>Sets a control's text only when it changed.</summary>
        protected static void SetText(Control control, string text)
        {
            text = text ?? string.Empty;
            if (!string.Equals(control.Text, text, StringComparison.Ordinal))
            {
                control.Text = text;
            }
        }

        /// <summary>
        /// Shows or hides a control only when that changed. What was asked is remembered for each control,
        /// because Control.Visible answers false for everything on a page that is itself out of sight: a
        /// request to hide made at such a moment must not be skipped, or the control would be there when the
        /// page comes up.
        /// </summary>
        protected static void SetVisible(Control control, bool visible)
        {
            Asked asked = Requests.GetOrCreateValue(control);
            bool askedBefore = asked.Visible == visible;
            if (visible)
            {
                // Shown already, or asked for before and only out of sight because its page is.
                if (control.Visible || (askedBefore && (control.Parent == null || !control.Parent.Visible)))
                {
                    asked.Visible = true;
                    return;
                }
            }
            else if (askedBefore && !control.Visible)
            {
                return;
            }

            asked.Visible = visible;
            control.Visible = visible;
        }

        /// <summary>
        /// Enables or disables a control only when that changed. What was asked is remembered for each
        /// control, because Control.Enabled answers false for everything on a page that is itself disabled.
        /// </summary>
        protected static void SetEnabled(Control control, bool enabled)
        {
            Asked asked = Requests.GetOrCreateValue(control);
            bool askedBefore = asked.Enabled == enabled;
            if (enabled)
            {
                if (control.Enabled || (askedBefore && control.Parent != null && !control.Parent.Enabled))
                {
                    asked.Enabled = true;
                    return;
                }
            }
            else if (askedBefore && !control.Enabled)
            {
                return;
            }

            asked.Enabled = enabled;
            control.Enabled = enabled;
        }
    }

    /// <summary>
    /// When the host pressed something. A press waits in the queue while the window is busy - drawing the
    /// logo for the first time takes half a second - so the moment the program gets round to a press says
    /// little about the moment the host made it. The guards against a second press therefore compare the
    /// moment a press was MADE, which Windows stamps on every mouse and key message, with the moment of
    /// the step before it. Both are readings of the clock of <see cref="Environment.TickCount"/>. That
    /// clock starts again from the bottom after 24.9 days, so only differences are used, and a guard is
    /// asked only for a short time (<see cref="LongestWaitMilliseconds"/>).
    /// </summary>
    internal static class Presses
    {
        /// <summary>A guard that was set this long ago is no longer asked: no press can still be waiting.</summary>
        public const int LongestWaitMilliseconds = 60000;

        /// <summary>A press the window took from its queue this short a time ago is the one being handled.</summary>
        private const int BeingHandledMilliseconds = 250;

        private static readonly Stopwatch SinceSeen = new Stopwatch();
        private static int _made;
        private static int _mouseWentDownAt;
        private static int _keyWentDownAt;
        private static bool _mouseDownSeen;
        private static bool _keyDownSeen;

        /// <summary>When the message that has just been taken from the queue was made.</summary>
        public static int TimeOfThisMessage()
        {
            return GetMessageTime();
        }

        /// <summary>The window has just taken a press of the left mouse button or of a key from its queue.</summary>
        /// <param name="mouse">True for the mouse button, false for a key.</param>
        /// <param name="repeat">True for a key that is held down and repeats: it was pressed when it first went down.</param>
        public static void WentDown(bool mouse, bool repeat)
        {
            if (repeat && !mouse && _keyDownSeen)
            {
                _made = _keyWentDownAt;
            }
            else
            {
                _made = GetMessageTime();
                if (mouse)
                {
                    _mouseWentDownAt = _made;
                    _mouseDownSeen = true;
                }
                else
                {
                    _keyWentDownAt = _made;
                    _keyDownSeen = true;
                }
            }

            SinceSeen.Restart();
        }

        /// <summary>
        /// The window has just taken the release of the left mouse button or of a key from its queue. A
        /// button is pressed at that moment (a click, the space bar), but the press was MADE when the
        /// mouse button or the key went down: the second click of a double click stays one however long
        /// the mouse button is held on it.
        /// </summary>
        /// <param name="mouse">True for the mouse button, false for a key.</param>
        public static void CameUp(bool mouse)
        {
            if (mouse ? _mouseDownSeen : _keyDownSeen)
            {
                _made = mouse ? _mouseWentDownAt : _keyWentDownAt;
            }
            else
            {
                _made = GetMessageTime();
            }

            SinceSeen.Restart();
        }

        /// <summary>
        /// When the press that is being handled was made: the moment the mouse button or the key went
        /// down. A step that comes without a press (a program that calls a button's own click) counts
        /// as made now.
        /// </summary>
        public static int MadeAt()
        {
            if (SinceSeen.IsRunning && SinceSeen.ElapsedMilliseconds < BeingHandledMilliseconds)
            {
                return _made;
            }

            return Environment.TickCount;
        }

        /// <summary>Milliseconds from one reading of the clock to another (negative when the other is the earlier one).</summary>
        public static int Between(int from, int to)
        {
            return unchecked(to - from);
        }

        /// <summary>The time Windows stamped on the message this thread took from its queue last.</summary>
        [DllImport("user32.dll")]
        private static extern int GetMessageTime();
    }

    /// <summary>
    /// Alt together with a letter that no menu of the window knows. Windows asks the window what to do
    /// with it (the message "menu character") and, left without an answer, sounds its warning tone -
    /// during a show that tone would come out of the loudspeakers. The answer given here is "close
    /// the menu", which is silent and changes nothing: there is no menu open to close.
    /// </summary>
    internal static class UnknownMenuKeys
    {
        private const int MenuCharMessage = 0x0120;
        private const int CloseTheMenu = 1;

        /// <summary>How many such questions were answered here.</summary>
        public static int Count { get; private set; }

        /// <summary>Call it after the window has dealt with a message in the usual way.</summary>
        public static void Answer(ref Message m)
        {
            if (m.Msg == MenuCharMessage && ((m.Result.ToInt64() >> 16) & 0xFFFF) == 0)
            {
                m.Result = new IntPtr(CloseTheMenu << 16);
                Count++;
            }
        }
    }

    /// <summary>
    /// A click on a window of the program while another of its windows waits for an answer in front of
    /// it: the vote entry, "Second Chance?", a message. Windows answers such a click with its warning
    /// tone - during a show that tone would come out of the loudspeakers - and flashes the title of the
    /// window that waits. Here that window is brought to the front and flashed without the tone.
    /// </summary>
    internal static class BlockedClicks
    {
        private const int SetCursorMessage = 0x0020;
        private const short HitError = -2;
        private const int LeftButtonDown = 0x0201;
        private const int RightButtonDown = 0x0204;
        private const int MiddleButtonDown = 0x0207;
        private const int ExtraButtonDown = 0x020B;
        private const uint EnabledPopup = 6;
        private const uint FlashCaption = 0x00000001;
        private const uint Flashes = 5;
        private const uint FlashMilliseconds = 70;

        /// <summary>How many such messages were dealt with here.</summary>
        public static int Count { get; private set; }

        /// <summary>
        /// Deals with the message when it is Windows asking which pointer to show over a window that
        /// takes no input at the moment (the question comes with every move of the mouse over such a
        /// window and with every click on it). True: the window must not hand the message on to
        /// Windows, which would sound the tone for a click.
        /// </summary>
        public static bool Handle(ref Message m)
        {
            if (m.Msg != SetCursorMessage)
            {
                return false;
            }

            long detail = m.LParam.ToInt64();
            if (unchecked((short)(detail & 0xFFFF)) != HitError)
            {
                return false;
            }

            Count++;
            int mouse = (int)((detail >> 16) & 0xFFFF);
            if (mouse == LeftButtonDown || mouse == RightButtonDown || mouse == MiddleButtonDown || mouse == ExtraButtonDown)
            {
                ShowWaitingWindow(m.HWnd);
            }
            else
            {
                // The pointer only moves over the window: the plain arrow, as Windows would show it.
                Cursor.Current = Cursors.Default;
            }

            m.Result = new IntPtr(1);
            return true;
        }

        private static void ShowWaitingWindow(IntPtr clicked)
        {
            try
            {
                IntPtr waiting = WaitingWindowOf(clicked);
                if (waiting == IntPtr.Zero)
                {
                    // The click was on a window the waiting one does not belong to (the Player Screen, the help).
                    foreach (Form form in Application.OpenForms)
                    {
                        if (form.IsHandleCreated && !form.IsDisposed)
                        {
                            waiting = WaitingWindowOf(form.Handle);
                            if (waiting != IntPtr.Zero)
                            {
                                break;
                            }
                        }
                    }
                }

                if (waiting == IntPtr.Zero)
                {
                    return;
                }

                SetForegroundWindow(waiting);
                var flash = new FlashInfo
                {
                    Size = (uint)Marshal.SizeOf(typeof(FlashInfo)),
                    Window = waiting,
                    Flags = FlashCaption,
                    Count = Flashes,
                    Milliseconds = FlashMilliseconds
                };
                FlashWindowEx(ref flash);
            }
            catch (InvalidOperationException)
            {
                // The list of windows changed meanwhile. The click is still answered without a sound.
            }
        }

        /// <summary>The window that waits for an answer in front of this one, or zero.</summary>
        private static IntPtr WaitingWindowOf(IntPtr window)
        {
            IntPtr popup = GetWindow(window, EnabledPopup);
            return popup != IntPtr.Zero && popup != window && IsWindowVisible(popup) && IsWindowEnabled(popup) ? popup : IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct FlashInfo
        {
            public uint Size;
            public IntPtr Window;
            public uint Flags;
            public uint Count;
            public uint Milliseconds;
        }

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
        private static extern bool FlashWindowEx(ref FlashInfo info);
    }
}
