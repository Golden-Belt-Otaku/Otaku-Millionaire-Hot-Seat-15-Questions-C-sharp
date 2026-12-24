using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>A text fitted into a box: the size to draw it at and, when it was broken into lines, where.</summary>
    public struct FittedText
    {
        /// <summary>The text to draw; lines are separated by line breaks.</summary>
        public readonly string Text;

        /// <summary>Font size in points on the design surface.</summary>
        public readonly float Points;

        /// <summary>Number of lines in <see cref="Text"/>.</summary>
        public readonly int LineCount;

        /// <summary>Creates the result of fitting a text.</summary>
        public FittedText(string text, float points, int lineCount)
        {
            Text = text;
            Points = points;
            LineCount = lineCount;
        }
    }

    /// <summary>
    /// Measures text on the 1264 x 681 design surface and finds the font size at which a text fits its place.
    /// The original game was told the length of every choice by the question file and picked 30, 18 or 12
    /// point from it; this measures the text itself, so a question file no longer needs those numbers.
    /// </summary>
    public static class TextFit
    {
        /// <summary>Sizes are tried in steps of this many points.</summary>
        public const float Step = 0.5f;

        /// <summary>What stands at the end of a text that had to be cut (see <see cref="Clip"/>).</summary>
        public const string Dots = "...";

        /// <summary>Allowance for the small differences between the ways Windows draws text.</summary>
        private const float Safety = 1.04f;

        private const int CacheLimit = 2000;

        private static readonly Bitmap Canvas = new Bitmap(1, 1);
        private static readonly Graphics Meter = CreateMeter();
        private static readonly StringFormat Format = CreateFormat();
        private static readonly Dictionary<string, float> Cache = new Dictionary<string, float>();

        /// <summary>
        /// Size of a single line of text in design pixels, drawn in the game's font at the given point size.
        /// </summary>
        public static SizeF Measure(string text, float points, FontStyle style = FontStyle.Regular)
        {
            if (string.IsNullOrEmpty(text) || points <= 0f)
            {
                return SizeF.Empty;
            }

            // The font of a size is kept: a text is measured many times, most often a few letters of it.
            long key = FontKey(points, style);
            Font kept;
            if (Fonts.TryGetValue(key, out kept))
            {
                return MeasureIn(text, kept);
            }

            var font = new Font(DesignSurface.FontName, points * DesignSurface.PixelsPerPoint, style, GraphicsUnit.Pixel);
            if (Fonts.Count < FontsKept)
            {
                Fonts[key] = font;
                return MeasureIn(text, font);
            }

            using (font)
            {
                return MeasureIn(text, font);
            }
        }

        private static SizeF MeasureIn(string text, Font font)
        {
            // Emoji and the like are not in the game's font: see GlyphRuns.
            return GlyphRuns.IsPlain(text)
                ? Meter.MeasureString(text, font, PointF.Empty, Format)
                : GlyphRuns.Measure(Meter, text, font, Format);
        }

        /// <summary>Tells the sizes and styles apart where fonts and widths are kept.</summary>
        private static long FontKey(float points, FontStyle style)
        {
            return ((long)points.GetHashCode() << 8) | (long)((int)style & 0xFF);
        }

        /// <summary>
        /// The width of a line for comparing it with a ceiling: the width itself or, for a line far
        /// wider than the ceiling, the width of a beginning of it that is wider than the ceiling
        /// already. Windows takes long over a long line of Japanese or Chinese, and a line that is
        /// much too wide for its place need not be measured to its end to know that. (The beginning
        /// must be over the ceiling by a tenth: a text is never narrower than a beginning of it by
        /// anything like that.)
        /// </summary>
        /// <param name="text">The line.</param>
        /// <param name="ceiling">The width the line is compared with.</param>
        /// <param name="widthOf">Measures a line.</param>
        internal static float WidthUpTo(string text, float ceiling, Func<string, float> widthOf)
        {
            if (text != null)
            {
                for (long length = FirstBeginning; length < text.Length; length *= 2)
                {
                    // Not between the two halves of a character.
                    int end = char.IsLowSurrogate(text[(int)length]) ? (int)length - 1 : (int)length;
                    float width = widthOf(text.Substring(0, end));
                    if (width > ceiling * WellOver)
                    {
                        return width;
                    }
                }
            }

            return widthOf(text);
        }

        /// <summary>
        /// The largest font size, from <paramref name="maxPoints"/> down to <paramref name="minPoints"/> in
        /// half point steps, at which the text is no wider than <paramref name="designWidth"/> design pixels.
        /// Returns <paramref name="minPoints"/> when even that is too wide. Results are remembered, so this
        /// can be called every time a screen is refreshed.
        /// </summary>
        public static float Shrink(string text, float maxPoints, float minPoints, float designWidth, FontStyle style = FontStyle.Regular)
        {
            if (string.IsNullOrEmpty(text) || designWidth <= 0f || maxPoints <= minPoints)
            {
                return maxPoints;
            }

            string key = ((int)style) + "|" + maxPoints + "|" + minPoints + "|" + designWidth + "|" + text;
            float points;
            if (Cache.TryGetValue(key, out points))
            {
                return points;
            }

            // (A text far too wide even for the smallest size is not measured to its end.)
            float farTooWide = minPoints > 0f ? designWidth * (maxPoints / minPoints) * FarTooLong / Safety : float.PositiveInfinity;
            float atMax = WidthUpTo(text, farTooWide, part => Measure(part, maxPoints, style).Width);
            float widthAtMax = atMax * Safety;
            if (widthAtMax <= designWidth)
            {
                points = maxPoints;
            }
            else if (atMax > farTooWide)
            {
                // No size from the largest to the smallest can make it fit.
                points = minPoints;
            }
            else
            {
                // Width grows in proportion to the size, so start from the estimate and step down from there.
                points = (float)Math.Floor(maxPoints * designWidth / widthAtMax / Step) * Step + Step;
                points = Math.Min(maxPoints, Math.Max(minPoints, points));
                while (points > minPoints && Measure(text, points, style).Width * Safety > designWidth)
                {
                    points -= Step;
                }

                points = Math.Max(minPoints, points);
            }

            if (Cache.Count >= CacheLimit)
            {
                Cache.Clear();
            }

            Cache[key] = points;
            return points;
        }

        /// <summary>
        /// The largest font size at which every one of the texts fits the width: use it to give lines that
        /// belong together (the three lines of a question, the four choices) one common size.
        /// </summary>
        public static float ShrinkAll(IEnumerable<string> texts, float maxPoints, float minPoints, float designWidth, FontStyle style = FontStyle.Regular)
        {
            float points = maxPoints;
            if (texts != null)
            {
                foreach (string text in texts)
                {
                    points = Math.Min(points, Shrink(text, maxPoints, minPoints, designWidth, style));
                }
            }

            return points;
        }

        /// <summary>
        /// True when a line of text, at a point size, is no wider than a width on the design surface -
        /// with the allowance that <see cref="Shrink"/> and <see cref="Layout"/> make for the ways
        /// Windows draws text.
        /// </summary>
        public static bool FitsWidth(string line, float points, float designWidth, FontStyle style = FontStyle.Regular)
        {
            // (A line far too wide is not measured to its end.)
            return WidthUpTo(line, designWidth / Safety, part => Measure(part, points, style).Width) * Safety <= designWidth;
        }

        /// <summary>Height of one line of text in design pixels at a point size (line spacing of the game's font).</summary>
        public static float LineHeight(float points)
        {
            return points * DesignSurface.PixelsPerPoint * 1.15f;
        }

        /// <summary>
        /// Fits a text into a box on the design surface. It stays on one line while that needs no less than
        /// <paramref name="wrapBelowPoints"/>; a longer text is broken between words into up to
        /// <paramref name="maxLines"/> lines at the largest size at which the lines fit the box. Japanese
        /// and Chinese text, which has no blanks between its words, is broken between its characters
        /// (see <see cref="MayBreakBetween"/>). A text that is too wide for one line even at
        /// <paramref name="minPoints"/> is broken into lines at that size when they fit the box.
        /// Use the returned <see cref="FittedText.Text"/> (lines joined with line breaks) and
        /// <see cref="FittedText.Points"/> on both screens, so that they show the text the same way.
        /// </summary>
        public static FittedText Layout(
            string text,
            float maxPoints,
            float minPoints,
            float designWidth,
            float designHeight,
            int maxLines = 2,
            float wrapBelowPoints = 16f,
            FontStyle style = FontStyle.Regular)
        {
            text = text ?? string.Empty;
            float single = Shrink(text, maxPoints, minPoints, designWidth, style);
            if (maxLines <= 1 || single >= wrapBelowPoints || (text.IndexOf(' ') < 0 && !HasWide(text)))
            {
                return new FittedText(text, single, 1);
            }

            string key = "L" + ((int)style) + "|" + maxPoints + "|" + minPoints + "|" + designWidth + "|" + designHeight
                         + "|" + maxLines + "|" + wrapBelowPoints + "|" + text;
            FittedText fitted;
            if (LayoutCache.TryGetValue(key, out fitted))
            {
                return fitted;
            }

            fitted = new FittedText(text, single, 1);
            List<Piece> pieces = PiecesOf(text);
            if (pieces.Count > 1)
            {
                // The width of every piece at the largest size. At another size it is that in proportion,
                // near enough to say how many pieces a line takes; the line itself is then measured.
                // (A piece is measured once: in Japanese and Chinese every character is a piece, and
                // most of them come again.)
                var widths = new float[pieces.Count];
                var gaps = new float[pieces.Count];
                Dictionary<string, float> measured = PieceWidthsAt(maxPoints, style);
                float sum = 0f;
                for (int i = 0; i < pieces.Count; i++)
                {
                    widths[i] = PieceWidth(pieces[i].Text, maxPoints, style, measured);
                    gaps[i] = PieceWidth(pieces[i].Gap, maxPoints, style, measured);
                    sum += widths[i];
                }

                bool broken = false;
                for (float points = maxPoints; points > single; points -= Step)
                {
                    float scale = points / maxPoints;
                    if (sum * scale > maxLines * designWidth * Slack)
                    {
                        // More text than the lines can hold at this size, however it is broken.
                        continue;
                    }

                    List<string> lines = Wrap(pieces, widths, gaps, scale, points, designWidth, maxLines, style);
                    if (lines != null && lines.Count * LineHeight(points) <= designHeight)
                    {
                        fitted = new FittedText(string.Join("\r\n", lines), points, lines.Count);
                        broken = true;
                        break;
                    }
                }

                // Too wide for one line even at the smallest size: broken into lines at that size it may
                // still fit, and is then shown whole instead of cut off. (Not a text with far more in
                // it than the lines can hold: no way of breaking that would fit.)
                if (!broken
                    && sum * (single / maxPoints) <= maxLines * designWidth * Slack * FarTooLong
                    && !FitsWidth(text, single, designWidth, style))
                {
                    List<string> lines = Wrap(pieces, widths, gaps, single / maxPoints, single, designWidth, maxLines, style);
                    if (lines != null && lines.Count > 1 && lines.Count * LineHeight(single) <= designHeight)
                    {
                        fitted = new FittedText(string.Join("\r\n", lines), single, lines.Count);
                    }
                }
            }

            if (LayoutCache.Count >= CacheLimit)
            {
                LayoutCache.Clear();
            }

            LayoutCache[key] = fitted;
            return fitted;
        }

        /// <summary>The widths of pieces of texts at a size that were measured before (see <see cref="PieceWidth"/>).</summary>
        private static Dictionary<string, float> PieceWidthsAt(float points, FontStyle style)
        {
            long key = FontKey(points, style);
            Dictionary<string, float> widths;
            if (!PieceWidths.TryGetValue(key, out widths))
            {
                if (PieceWidths.Count >= PieceSizesKept)
                {
                    PieceWidths.Clear();
                }

                widths = new Dictionary<string, float>(StringComparer.Ordinal);
                PieceWidths[key] = widths;
            }
            else if (widths.Count >= PieceWidthsKept)
            {
                widths.Clear();
            }

            return widths;
        }

        /// <summary>The width of a piece of a text at a size; a short piece is measured the first time it is asked for.</summary>
        private static float PieceWidth(string piece, float points, FontStyle style, Dictionary<string, float> measured)
        {
            if (string.IsNullOrEmpty(piece))
            {
                return 0f;
            }

            if (piece.Length > LongestPieceKept)
            {
                return Measure(piece, points, style).Width;
            }

            float width;
            if (!measured.TryGetValue(piece, out width))
            {
                width = Measure(piece, points, style).Width;
                if (measured.Count < PieceWidthsKept)
                {
                    measured[piece] = width;
                }
            }

            return width;
        }

        /// <summary>
        /// Breaks a text into lines no wider than the width, each holding as many pieces as fit. Null
        /// when a single piece is too wide or when more than <paramref name="maxLines"/> lines are needed.
        /// </summary>
        private static List<string> Wrap(
            List<Piece> pieces, float[] widths, float[] gaps, float scale, float points, float designWidth, int maxLines, FontStyle style)
        {
            var lines = new List<string>();
            int next = 0;
            while (next < pieces.Count)
            {
                if (lines.Count >= maxLines)
                {
                    return null;
                }

                // As many pieces as the widths in proportion let in ...
                int first = next;
                float width = widths[next] * scale;
                next++;
                while (next < pieces.Count && (width + (gaps[next] + widths[next]) * scale) * Safety <= designWidth)
                {
                    width += (gaps[next] + widths[next]) * scale;
                    next++;
                }

                // ... and the measured line has the last word: fewer pieces when it is too wide after all,
                // more while another one fits.
                string line = Join(pieces, first, next);
                if (Measure(line, points, style).Width * Safety > designWidth)
                {
                    do
                    {
                        if (next - first <= 1)
                        {
                            return null;
                        }

                        next--;
                        line = Join(pieces, first, next);
                    }
                    while (Measure(line, points, style).Width * Safety > designWidth);
                }
                else
                {
                    while (next < pieces.Count)
                    {
                        string longer = line + pieces[next].Gap + pieces[next].Text;
                        if (Measure(longer, points, style).Width * Safety > designWidth)
                        {
                            break;
                        }

                        line = longer;
                        next++;
                    }
                }

                lines.Add(line);
            }

            return lines;
        }

        private static string Join(List<Piece> pieces, int first, int end)
        {
            if (end - first == 1)
            {
                return pieces[first].Text;
            }

            var line = new StringBuilder(pieces[first].Text);
            for (int i = first + 1; i < end; i++)
            {
                line.Append(pieces[i].Gap).Append(pieces[i].Text);
            }

            return line.ToString();
        }

        /// <summary>
        /// The beginning of a text that is too long for its place at every size: at most
        /// <paramref name="maxLines"/> lines that <paramref name="fits"/> accepts, the last of them ending
        /// in three dots where text had to be left out. Lines end between words (or characters of Japanese
        /// and Chinese) where that is possible and inside a word where it is not, and never in the middle
        /// of a character.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="maxLines">The number of lines the place holds.</param>
        /// <param name="fits">Says whether a line fits the place; a longer line must not fit where a
        /// shorter one does not. It is asked about lines as they are shown: without the white space
        /// at their end, which takes no room.</param>
        /// <param name="cut">True when text was left out.</param>
        public static string[] Clip(string text, int maxLines, Func<string, bool> fits, out bool cut)
        {
            if (fits == null)
            {
                throw new ArgumentNullException(nameof(fits));
            }

            cut = false;
            text = text ?? string.Empty;
            maxLines = Math.Max(1, maxLines);
            int[] starts = StringInfo.ParseCombiningCharacters(text);
            int count = starts.Length;
            var lines = new List<string>();
            int at = 0;
            int before = 0;
            while (at < count && lines.Count < maxLines)
            {
                // A line does not begin with the blank it was broken at.
                while (lines.Count > 0 && at < count && IsBlank(Slice(text, starts, at, at + 1)))
                {
                    at++;
                }

                if (at >= count)
                {
                    break;
                }

                // White space at the end of a line takes no room: the line is shown without it. (A
                // no-break space in front of a blank would otherwise have to fit - no line may end
                // before it - and the line would be broken a word too early.)
                // (The first line is looked for from a few characters on; each line after it near
                // the length of the line before.)
                int from = at;
                int end = lines.Count == 0
                    ? Longest(from, count, from + FirstGuess, FirstGuess, e => fits(Slice(text, starts, from, e).TrimEnd()))
                    : Longest(from, count, from + before, 1, e => fits(Slice(text, starts, from, e).TrimEnd()));
                before = Math.Max(1, end - from);
                if (end >= count)
                {
                    lines.Add(Slice(text, starts, from, count).TrimEnd());
                    break;
                }

                if (lines.Count == maxLines - 1)
                {
                    // The last line the place holds, and not the end of the text.
                    int kept = Longest(from, end, end - 1, 1, e => fits(Slice(text, starts, from, e).TrimEnd() + Dots));
                    lines.Add(Slice(text, starts, from, kept).TrimEnd() + Dots);
                    cut = true;
                    break;
                }

                // Not right after the letter of a choice: it would stand alone, with its choice below it.
                int lead = from == 0 ? LeadInLength(text) : 0;
                int stop = Math.Max(end, from + 1);
                int broken = stop;
                for (int b = stop; b > from; b--)
                {
                    if (b < count && starts[b] > lead && MayEndLineBefore(text, starts, b))
                    {
                        broken = b;
                        break;
                    }
                }

                lines.Add(Slice(text, starts, from, broken).TrimEnd());
                at = broken;
            }

            return lines.ToArray();
        }

        /// <summary>
        /// The largest number from <paramref name="low"/> to <paramref name="high"/> that is accepted
        /// (<paramref name="low"/> itself is not asked about); a larger number must not be accepted
        /// where a smaller one is not. <paramref name="guess"/> is asked about first, then numbers
        /// further and further from it, beginning <paramref name="step"/> away, and what is left
        /// between an accepted and a refused number is halved. So nothing much longer than the
        /// answer is asked about, however much text follows: a long line takes long to measure.
        /// </summary>
        private static int Longest(int low, int high, int guess, int step, Func<int, bool> accepted)
        {
            if (low >= high)
            {
                return low;
            }

            step = Math.Max(1, step);
            int ask = Math.Min(high, Math.Max(low + 1, guess));
            if (accepted(ask))
            {
                low = ask;
                while (low < high)
                {
                    ask = (int)Math.Min(high, (long)low + step);
                    if (!accepted(ask))
                    {
                        high = ask - 1;
                        break;
                    }

                    low = ask;
                    step = step > int.MaxValue / 2 ? step : step * 2;
                }
            }
            else
            {
                high = ask - 1;
                while (low < high)
                {
                    ask = (int)Math.Max(low + 1, (long)high - step + 1);
                    if (accepted(ask))
                    {
                        low = ask;
                        break;
                    }

                    high = ask - 1;
                    step = step > int.MaxValue / 2 ? step : step * 2;
                }
            }

            while (low < high)
            {
                int middle = low + (high - low + 1) / 2;
                if (accepted(middle))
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

        /// <summary>The text elements (characters as a reader sees them) from one index to before another.</summary>
        private static string Slice(string text, int[] starts, int from, int end)
        {
            if (from >= end || from >= starts.Length)
            {
                return string.Empty;
            }

            int last = end < starts.Length ? starts[end] : text.Length;
            return text.Substring(starts[from], last - starts[from]);
        }

        private static bool MayEndLineBefore(string text, int[] starts, int index)
        {
            string before = Slice(text, starts, index - 1, index);
            string after = Slice(text, starts, index, index + 1);
            return IsBlank(after) || IsBlank(before)
                   || MayBreakBetween(before, after, index >= starts.Length || CommaInsideNumber(text, starts[index]));
        }

        // ------------------------------------------------------------------ where a line may be broken

        // The letter of a choice with its separator, as the game or the question file puts it in front
        // of a choice: "A: ", "b) ", "C - ", "D.".
        private static readonly Regex LeadIn = new Regex(
            @"^\s*[A-D]\s*[:.)\-\u2013\u2014]\s*(?=\S)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>
        /// The number of characters at the beginning of a text that are the letter of a choice and its
        /// separator ("A: ", "b) ", "C - "); 0 for a text that begins another way. No line ends right
        /// after them: the letter would stand alone on its line, with the choice below it.
        /// </summary>
        internal static int LeadInLength(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            Match match = LeadIn.Match(text);
            return match.Success ? match.Length : 0;
        }

        /// <summary>A piece of a text that stays on one line, and the blank in front of it inside a line.</summary>
        private struct Piece
        {
            public readonly string Text;

            /// <summary>Nothing, a blank or an ideographic space; left out where the line is broken.</summary>
            public readonly string Gap;

            public Piece(string text, string gap)
            {
                Text = text;
                Gap = gap;
            }
        }

        private const string IdeographicSpace = "\u3000";

        /// <summary>How far the widths in proportion may be off before a size is given up without measuring.</summary>
        private const float Slack = 1.05f;

        /// <summary>
        /// A text this many times too long for its place at the smallest size is not looked at more
        /// closely: nothing by which one way of measuring differs from another comes near it.
        /// </summary>
        private const float FarTooLong = 1.3f;

        /// <summary>How far over its ceiling the beginning of a line must be to stand for the whole line in <see cref="WidthUpTo"/>.</summary>
        private const float WellOver = 1.1f;

        /// <summary>The length of the first beginning that <see cref="WidthUpTo"/> measures, in characters.</summary>
        private const int FirstBeginning = 128;

        /// <summary>The length at which <see cref="Clip"/> first looks for the end of the first line, in characters.</summary>
        private const int FirstGuess = 16;

        private const int FontsKept = 256;
        private const int PieceSizesKept = 32;
        private const int PieceWidthsKept = 8000;
        private const int LongestPieceKept = 16;

        private static readonly Dictionary<long, Font> Fonts = new Dictionary<long, Font>();
        private static readonly Dictionary<long, Dictionary<string, float>> PieceWidths =
            new Dictionary<long, Dictionary<string, float>>();

        // What does not begin a line: closing brackets and quotation marks, full stops, commas and the
        // like, the long vowel mark, iteration marks and the small kana - in their ordinary, full-width
        // and half-width forms.
        private const string StaysWithTheOneBefore =
            "!%),.:;?]}\u00A2\u00B0\u00BB\u2019\u201D\u2025\u2026\u2030\u203C\u2047\u2048\u2049\u2103"
            + "\u3001\u3002\u3005\u3009\u300B\u300D\u300F\u3011\u3015\u3017\u3019\u301C\u301F\u303B"
            + "\u3041\u3043\u3045\u3047\u3049\u3063\u3083\u3085\u3087\u308E\u3095\u3096\u309B\u309C\u309D\u309E"
            + "\u30A0\u30A1\u30A3\u30A5\u30A7\u30A9\u30C3\u30E3\u30E5\u30E7\u30EE\u30F5\u30F6\u30FB\u30FC\u30FD\u30FE"
            + "\uFF01\uFF05\uFF09\uFF0C\uFF0E\uFF1A\uFF1B\uFF1F\uFF3D\uFF5D\uFF5E\uFF60"
            + "\uFF61\uFF63\uFF64\uFF65\uFF67\uFF68\uFF69\uFF6A\uFF6B\uFF6C\uFF6D\uFF6E\uFF6F\uFF70\uFF9E\uFF9F"
            + "\uFFE0";

        // What does not end a line: opening brackets and quotation marks, and the signs in front of an amount.
        private const string StaysWithTheOneAfter =
            "#$([{\u00A3\u00A5\u00AB\u2018\u201C\u20AC"
            + "\u3008\u300A\u300C\u300E\u3010\u3014\u3016\u3018\u301D"
            + "\uFF03\uFF04\uFF08\uFF3B\uFF5B\uFF5F\uFF62\uFFE1\uFFE5";

        /// <summary>
        /// True when a line may end between two characters although there is no blank: one of them is a
        /// character of Japanese or Chinese writing (kana, an ideograph, a full-width form). Not between
        /// two letters or digits of a word or number ("ＦＦ７"), not behind the comma, point or colon
        /// inside a number ("１，０００，０００"), not before what must not begin a line and not after what
        /// must not end one. Korean is written with blanks and is broken at those.
        /// </summary>
        internal static bool MayBreakBetween(string before, string after)
        {
            // Without the text around them, a comma before a digit is taken to stand inside a number.
            return MayBreakBetween(before, after, true);
        }

        /// <summary>
        /// True when the comma in front of the character at <paramref name="at"/> stands inside a
        /// number: a digit before it and exactly three digits behind it, as in "１，０００，０００". The
        /// comma between two numbers of a list ("１９９５，１９９７，２００１") does not, and a line may
        /// end behind it.
        /// </summary>
        private static bool CommaInsideNumber(string text, int at)
        {
            if (at < 2 || at > text.Length || !IsDigit(text[at - 2]))
            {
                return false;
            }

            int digits = 0;
            while (at + digits < text.Length && IsDigit(text[at + digits]))
            {
                digits++;
            }

            return digits == 3;
        }

        /// <param name="before">The character before the place.</param>
        /// <param name="after">The character behind it.</param>
        /// <param name="commaInsideNumber">False when a comma before the place is known to stand
        /// between two numbers of a list (see <see cref="CommaInsideNumber"/>).</param>
        private static bool MayBreakBetween(string before, string after, bool commaInsideNumber)
        {
            if (string.IsNullOrEmpty(before) || string.IsNullOrEmpty(after))
            {
                return false;
            }

            int a = FirstCharacter(before);
            int b = FirstCharacter(after);
            if (!IsWide(a) && !IsWide(b))
            {
                return false;
            }

            if (IsOfAWord(a) && IsOfAWord(b))
            {
                return false;
            }

            // An amount stays whole: "１，０００，０００円" is one number, not two. So does a number with
            // a point or a colon in it ("３．５", "１２：３０").
            if (IsDigit(b) && (a == '.' || a == ':' || a == 0xFF0E || a == 0xFF1A))
            {
                return false;
            }

            if (IsDigit(b) && (a == ',' || a == 0xFF0C) && commaInsideNumber)
            {
                return false;
            }

            return (b > char.MaxValue || StaysWithTheOneBefore.IndexOf((char)b) < 0)
                   && (a > char.MaxValue || StaysWithTheOneAfter.IndexOf((char)a) < 0);
        }

        /// <summary>
        /// The character a text element begins with. Half of a character beyond the first 65,536 that
        /// stands without its other half (a file cannot bring one, a name typed or pasted into its box
        /// can) counts as a character of its own.
        /// </summary>
        private static int FirstCharacter(string element)
        {
            return char.IsSurrogatePair(element, 0)
                ? char.ConvertToUtf32(element, 0)
                : element[0];
        }

        private static bool IsBlank(string element)
        {
            return element == " " || element == IdeographicSpace;
        }

        /// <summary>True when the text holds a character between which and its neighbour a line may end.</summary>
        private static bool HasWide(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u2E80' && (char.IsSurrogate(c) ? i + 1 < text.Length && char.IsSurrogatePair(c, text[i + 1]) && IsWide(char.ConvertToUtf32(c, text[i + 1])) : IsWide(c)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Kana, ideographs, their punctuation and the full-width and half-width forms.</summary>
        private static bool IsWide(int c)
        {
            return (c >= 0x2E80 && c <= 0x312F)
                   || (c >= 0x3190 && c <= 0x4DBF)
                   || (c >= 0x4E00 && c <= 0x9FFF)
                   || (c >= 0xF900 && c <= 0xFAFF)
                   || (c >= 0xFE30 && c <= 0xFE4F)
                   || (c >= 0xFF00 && c <= 0xFF9F)
                   || (c >= 0xFFE0 && c <= 0xFFEF)
                   || (c >= 0x20000 && c <= 0x3FFFD);
        }

        /// <summary>A digit in its ordinary or its full-width form.</summary>
        private static bool IsDigit(int c)
        {
            return (c >= '0' && c <= '9') || (c >= 0xFF10 && c <= 0xFF19);
        }

        /// <summary>A letter or digit of a word or number written in Latin letters, in ordinary or full-width form.</summary>
        private static bool IsOfAWord(int c)
        {
            if (c < 0x2E80)
            {
                return c <= char.MaxValue && char.IsLetterOrDigit((char)c);
            }

            return (c >= 0xFF10 && c <= 0xFF19) || (c >= 0xFF21 && c <= 0xFF3A) || (c >= 0xFF41 && c <= 0xFF5A);
        }

        /// <summary>
        /// The pieces a text may be broken into: its words and, in Japanese and Chinese text, its
        /// characters, each with the blank that stands in front of it. Several blanks count as one.
        /// </summary>
        private static List<Piece> PiecesOf(string text)
        {
            var pieces = new List<Piece>();
            var ends = new List<int>();
            var current = new StringBuilder();
            string gap = string.Empty;
            string before = null;
            TextElementEnumerator elements = StringInfo.GetTextElementEnumerator(text);
            while (elements.MoveNext())
            {
                string element = (string)elements.Current;
                if (IsBlank(element))
                {
                    if (current.Length > 0)
                    {
                        pieces.Add(new Piece(current.ToString(), gap));
                        ends.Add(elements.ElementIndex);
                        current.Length = 0;
                        gap = string.Empty;
                    }

                    if (gap.Length == 0)
                    {
                        gap = element;
                    }

                    before = null;
                    continue;
                }

                if (current.Length > 0 && MayBreakBetween(before, element, CommaInsideNumber(text, elements.ElementIndex)))
                {
                    pieces.Add(new Piece(current.ToString(), gap));
                    ends.Add(elements.ElementIndex);
                    current.Length = 0;
                    gap = string.Empty;
                }

                current.Append(element);
                before = element;
            }

            if (current.Length > 0)
            {
                pieces.Add(new Piece(current.ToString(), gap));
                ends.Add(text.Length);
            }

            // The letter of a choice stays on one line with the beginning of the choice.
            int lead = LeadInLength(text);
            while (lead > 0 && pieces.Count > 1 && ends[0] <= lead)
            {
                pieces[1] = new Piece(pieces[0].Text + pieces[1].Gap + pieces[1].Text, pieces[0].Gap);
                pieces.RemoveAt(0);
                ends.RemoveAt(0);
            }

            return pieces;
        }

        private static readonly Dictionary<string, FittedText> LayoutCache = new Dictionary<string, FittedText>();

        private static Graphics CreateMeter()
        {
            Graphics graphics = Graphics.FromImage(Canvas);
            graphics.PageUnit = GraphicsUnit.Pixel;
            graphics.TextRenderingHint = TextRenderingHint.AntiAlias;
            return graphics;
        }

        private static StringFormat CreateFormat()
        {
            var format = new StringFormat(StringFormat.GenericTypographic);
            format.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            return format;
        }
    }
}
