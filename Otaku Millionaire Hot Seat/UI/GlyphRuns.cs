using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// Lets a line of text be measured and drawn in stretches, each in a font that has its characters.
    /// <para>
    /// The Player Screen draws, and <see cref="TextFit"/> measures, in the game's font. Windows lends that
    /// font the Japanese, Korean and Chinese characters and most symbols of other fonts by itself, but for
    /// emoji and a few other characters it draws an empty box. Those are drawn here in "Segoe UI Emoji" or
    /// "Segoe UI Symbol", whichever has the character on this computer, in one colour like the rest of the
    /// text. A text without such characters - nearly every text - is measured and drawn exactly as before.
    /// </para>
    /// </summary>
    internal static class GlyphRuns
    {
        /// <summary>The game's own font, in the numbering of <see cref="Run.Font"/>.</summary>
        public const int MainFont = 0;

        /// <summary>Marks a character that none of the fonts has.</summary>
        private const byte NoFont = 255;

        /// <summary>Characters below this are letters and signs every Windows font of the game has.</summary>
        private const char FirstLooked = '\u0250';

        /// <summary>
        /// The pictures of the emoji font are larger than letters of the same size; this brings them down to
        /// about the height of a line.
        /// </summary>
        private const float OtherFontScale = 0.85f;

        private const float ProbePixels = 24f;
        private const int MostFontsKept = 48;
        private const int MostCharactersKept = 20000;

        /// <summary>
        /// A stretch that Windows cannot measure whole is taken in pieces of at most this many
        /// <see cref="char"/>s. Rows of real emoji were never refused below 120.
        /// </summary>
        private const int LongestPiece = 40;

        /// <summary>The error code of "A generic error occurred in GDI+" (see <see cref="IsRefusal"/>).</summary>
        private const int GenericError = unchecked((int)0x80004005);

        /// <summary>No more kinds of problem than this are handed on (see <see cref="ProblemFound"/>).</summary>
        private const int MostProblemsKept = 20;

        /// <summary>
        /// Takes a problem in measuring or drawing a text that is no refusal of Windows but a fault:
        /// the program writes it to its log. The text goes on being shown as well as it can be, and
        /// each kind of problem is handed over only once - a text is measured many times.
        /// </summary>
        internal static Action<Exception> ProblemFound;

        private static readonly string[] FontNames = { DesignSurface.FontName, "Segoe UI Emoji", "Segoe UI Symbol" };
        private static readonly object Gate = new object();
        private static readonly Dictionary<int, byte> FontOfCharacter = new Dictionary<int, byte>();
        private static readonly Dictionary<long, Font> OtherFonts = new Dictionary<long, Font>();
        private static readonly HashSet<string> ProblemsKept = new HashSet<string>(StringComparer.Ordinal);

        // Set up the first time a character has to be looked at.
        private static Bitmap _probeCanvas;
        private static StringFormat _probeFormat;
        private static Font[] _probeFonts;
        private static byte[][] _missing;

        /// <summary>A stretch of a line and the font it is drawn in.</summary>
        public struct Run
        {
            /// <summary>The characters of the stretch.</summary>
            public readonly string Text;

            /// <summary><see cref="MainFont"/>, or the number of one of the other fonts.</summary>
            public readonly int Font;

            /// <summary>Creates a stretch.</summary>
            public Run(string text, int font)
            {
                Text = text;
                Font = font;
            }
        }

        /// <summary>A stretch, or a piece of one, that is drawn at one go, and the room it takes.</summary>
        private struct Piece
        {
            public readonly string Text;
            public readonly float Width;

            /// <summary>False when Windows cannot draw the piece: its place stays empty.</summary>
            public readonly bool Drawn;

            public Piece(string text, float width, bool drawn)
            {
                Text = text;
                Width = width;
                Drawn = drawn;
            }
        }

        /// <summary>
        /// True when the text holds nothing but the letters and signs the game's font is sure to have, so
        /// that it can be measured and drawn in one piece without a further look.
        /// </summary>
        public static bool IsPlain(string text)
        {
            if (text == null)
            {
                return true;
            }

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] >= FirstLooked)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// False when the text has a character for which this computer has no font at all: the Player
        /// Screen shows an empty box in its place.
        /// </summary>
        public static bool CanShow(string text)
        {
            if (IsPlain(text))
            {
                return true;
            }

            lock (Gate)
            {
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    int point = c;
                    if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                    {
                        point = char.ConvertToUtf32(c, text[i + 1]);
                        i++;
                    }
                    else if (c < FirstLooked || StaysWithItsNeighbour(c))
                    {
                        continue;
                    }

                    if (!HasNoPicture(point) && FontIndex(point) == NoFont)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>Breaks a line into stretches that can each be drawn in one font.</summary>
        public static List<Run> Split(string text)
        {
            lock (Gate)
            {
                return SplitLocked(text ?? string.Empty);
            }
        }

        /// <summary>Size of a line that is drawn in stretches: the widths added up, the height of the game's font.</summary>
        public static SizeF Measure(Graphics meter, string text, Font main, StringFormat format)
        {
            lock (Gate)
            {
                TidyFonts();
                float width = 0f;
                foreach (Run run in SplitLocked(text ?? string.Empty))
                {
                    Font font = run.Font == MainFont ? main : OtherFont(run.Font, main);
                    foreach (Piece piece in PiecesOf(meter, run.Text, font, format))
                    {
                        width += piece.Width;
                    }
                }

                return new SizeF(width, HeightOf(main, meter));
            }
        }

        /// <summary>
        /// Draws a line in stretches from left to right; all of them stand on the line the game's font
        /// stands on. <paramref name="meter"/> measures how far each stretch reaches.
        /// </summary>
        public static void Draw(Graphics g, Graphics meter, string text, Font main, Brush ink, float x, float y, StringFormat format)
        {
            lock (Gate)
            {
                TidyFonts();
                float baseline = AscentOf(main);
                foreach (Run run in SplitLocked(text ?? string.Empty))
                {
                    Font font = run.Font == MainFont ? main : OtherFont(run.Font, main);
                    float down = run.Font == MainFont ? 0f : baseline - AscentOf(font);
                    foreach (Piece piece in PiecesOf(meter, run.Text, font, format))
                    {
                        if (piece.Drawn)
                        {
                            DrawPiece(g, piece.Text, font, ink, x, y + down, format);
                        }

                        x += piece.Width;
                    }
                }
            }
        }

        /// <summary>
        /// The pieces a stretch is measured and drawn in: nearly always the stretch itself. Windows
        /// refuses some rows of emoji that are joined from several signs (and a few other texts) with
        /// "A generic error occurred in GDI+", so such a stretch is cut between its characters. Which
        /// stretches it refuses can only be found by trying; nothing is remembered about it, because
        /// a refusal comes as quickly as a width and the callers keep the widths they need again.
        /// </summary>
        private static List<Piece> PiecesOf(Graphics meter, string text, Font font, StringFormat format)
        {
            var pieces = new List<Piece>(1);
            float width;
            if (TryWidth(meter, text, font, format, out width))
            {
                pieces.Add(new Piece(text, width, true));
                return pieces;
            }

            int start = 0;
            while (start < text.Length)
            {
                int end = TextCut.Before(text, start + LongestPiece);
                if (end <= start)
                {
                    // One character that is longer than a piece: it stays whole.
                    end = TextCut.After(text, start + LongestPiece);
                }

                AddPiece(pieces, meter, text.Substring(start, end - start), font, format);
                start = end;
            }

            return pieces;
        }

        /// <summary>
        /// Adds a piece, or its halves when Windows refuses it too, down to a single character. The
        /// place of a character that is refused by itself is left empty.
        /// </summary>
        private static void AddPiece(List<Piece> pieces, Graphics meter, string text, Font font, StringFormat format)
        {
            float width;
            if (TryWidth(meter, text, font, format, out width))
            {
                pieces.Add(new Piece(text, width, true));
                return;
            }

            int middle = TextCut.Before(text, text.Length / 2);
            if (middle <= 0)
            {
                middle = TextCut.After(text, text.Length / 2);
            }

            if (middle <= 0 || middle >= text.Length)
            {
                pieces.Add(new Piece(text, EstimatedWidth(text, font), false));
                return;
            }

            AddPiece(pieces, meter, text.Substring(0, middle), font, format);
            AddPiece(pieces, meter, text.Substring(middle), font, format);
        }

        /// <summary>The width of a text that Windows does not measure: the size of the font for every sign that has a picture.</summary>
        private static float EstimatedWidth(string text, Font font)
        {
            int signs = 0;
            for (int i = 0; i < text.Length; i++)
            {
                bool secondHalf = i > 0 && char.IsSurrogatePair(text[i - 1], text[i]);
                if (!secondHalf && !StaysWithItsNeighbour(text[i]))
                {
                    signs++;
                }
            }

            return signs * font.Size;
        }

        /// <summary>
        /// Measures a text; false when Windows refuses it. When something else goes wrong the text
        /// has an estimated width, and cutting it into pieces would not help.
        /// </summary>
        private static bool TryWidth(Graphics meter, string text, Font font, StringFormat format, out float width)
        {
            try
            {
                width = meter.MeasureString(text, font, PointF.Empty, format).Width;
                return true;
            }
            catch (Exception problem) when (IsRefusal(problem))
            {
                width = 0f;
                return false;
            }
            catch (Exception problem)
            {
                HandOver(problem);
                width = EstimatedWidth(text, font);
                return true;
            }
        }

        /// <summary>The height of a line in the game's font; when Windows does not give it, about that height.</summary>
        private static float HeightOf(Font main, Graphics meter)
        {
            try
            {
                return main.GetHeight(meter);
            }
            catch (Exception problem)
            {
                HandOver(problem);
                return main.Size * 1.15f;
            }
        }

        private static void DrawPiece(Graphics g, string text, Font font, Brush ink, float x, float y, StringFormat format)
        {
            try
            {
                g.DrawString(text, font, ink, x, y, format);
            }
            catch (Exception problem) when (IsRefusal(problem))
            {
                // Windows would not draw what it has measured: the place stays empty. No text may stop a show.
            }
            catch (Exception problem)
            {
                // Nor may a fault: the place stays empty, and the log tells why.
                HandOver(problem);
            }
        }

        /// <summary>
        /// True for the exception with which Windows says that it cannot measure or draw a text: "A
        /// generic error occurred in GDI+". The others it has do not speak of the text: a font or a
        /// canvas that was thrown away (<see cref="ArgumentException"/>), a canvas in use elsewhere
        /// (<see cref="InvalidOperationException"/>), no memory left. Those are faults
        /// (see <see cref="ProblemFound"/>).
        /// </summary>
        private static bool IsRefusal(Exception problem)
        {
            return problem.GetType() == typeof(ExternalException) && ((ExternalException)problem).ErrorCode == GenericError;
        }

        /// <summary>Hands a fault over to <see cref="ProblemFound"/>, the first time it comes.</summary>
        private static void HandOver(Exception problem)
        {
            Action<Exception> found = ProblemFound;
            if (found != null && ProblemsKept.Count < MostProblemsKept
                && ProblemsKept.Add(problem.GetType().FullName + "|" + problem.Message))
            {
                found(problem);
            }
        }

        private static List<Run> SplitLocked(string text)
        {
            var runs = new List<Run>();
            var stretch = new StringBuilder();
            int font = MainFont;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                int wanted;
                int length = 1;
                if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                {
                    int point = char.ConvertToUtf32(c, text[i + 1]);
                    length = 2;
                    if (HasNoPicture(point))
                    {
                        i++;
                        continue;
                    }

                    wanted = Usable(FontIndex(point));
                }
                else if (HasNoPicture(c))
                {
                    continue;
                }
                else if (c < FirstLooked || char.IsWhiteSpace(c) || char.IsControl(c))
                {
                    wanted = MainFont;
                }
                else if (StaysWithItsNeighbour(c))
                {
                    // An accent, or the joiner between two emoji: with what stands before it, so that
                    // Windows can make one picture of them.
                    wanted = font;
                }
                else
                {
                    wanted = Usable(FontIndex(c));
                }

                if (wanted != font && stretch.Length > 0)
                {
                    runs.Add(new Run(stretch.ToString(), font));
                    stretch.Length = 0;
                }

                font = wanted;
                stretch.Append(text, i, length);
                i += length - 1;
            }

            if (stretch.Length > 0)
            {
                runs.Add(new Run(stretch.ToString(), font));
            }

            return runs;
        }

        private static int Usable(byte index)
        {
            // A character no font has is left to the game's font, which draws its box.
            return index == NoFont ? MainFont : index;
        }

        /// <summary>
        /// Characters that only say how their neighbour is to look (as a text sign or as an emoji) or carry
        /// a tag, and are never seen themselves. The game's font would draw a box for them.
        /// </summary>
        private static bool HasNoPicture(int point)
        {
            return (point >= 0xFE00 && point <= 0xFE0F) || (point >= 0xE0000 && point <= 0xE0FFF);
        }

        private static bool StaysWithItsNeighbour(char c)
        {
            switch (char.GetUnicodeCategory(c))
            {
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.EnclosingMark:
                case UnicodeCategory.Format:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The first font that has the character, or <see cref="NoFont"/>. Remembered.</summary>
        private static byte FontIndex(int point)
        {
            byte index;
            if (FontOfCharacter.TryGetValue(point, out index))
            {
                return index;
            }

            index = NoFont;
            try
            {
                PrepareProbe();
                string text = char.ConvertFromUtf32(point);
                for (int i = 0; i < _probeFonts.Length; i++)
                {
                    if (_probeFonts[i] != null && !Same(Picture(text, _probeFonts[i]), _missing[i]))
                    {
                        index = (byte)i;
                        break;
                    }
                }
            }
            catch (Exception problem) when (problem is ArgumentException || problem is ExternalException ||
                                            problem is InvalidOperationException || problem is OutOfMemoryException)
            {
                // Windows would not draw: the character stays with the game's font.
                index = MainFont;
            }

            if (FontOfCharacter.Count >= MostCharactersKept)
            {
                FontOfCharacter.Clear();
            }

            FontOfCharacter[point] = index;
            return index;
        }

        private static void PrepareProbe()
        {
            if (_probeFonts != null)
            {
                return;
            }

            _probeCanvas = new Bitmap(64, 48, PixelFormat.Format32bppArgb);
            _probeFormat = new StringFormat(StringFormat.GenericTypographic);
            _probeFormat.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            _probeFormat.HotkeyPrefix = HotkeyPrefix.None;

            var fonts = new Font[FontNames.Length];
            var missing = new byte[FontNames.Length][];

            // No font has a picture for this one: what is drawn for it is the font's "no such character" box.
            string nothing = char.ConvertFromUtf32(0x10FFFF);
            for (int i = 0; i < FontNames.Length; i++)
            {
                var font = new Font(FontNames[i], ProbePixels, FontStyle.Regular, GraphicsUnit.Pixel);
                if (i != MainFont && !string.Equals(font.Name, FontNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    // Not installed: Windows handed out another font in its place.
                    font.Dispose();
                    continue;
                }

                fonts[i] = font;
                missing[i] = Picture(nothing, font);
            }

            _missing = missing;
            _probeFonts = fonts;
        }

        private static byte[] Picture(string text, Font font)
        {
            using (Graphics g = Graphics.FromImage(_probeCanvas))
            {
                g.Clear(Color.Black);
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.DrawString(text, font, Brushes.White, 6f, 4f, _probeFormat);
            }

            var all = new Rectangle(0, 0, _probeCanvas.Width, _probeCanvas.Height);
            BitmapData data = _probeCanvas.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var bytes = new byte[data.Stride * data.Height];
                Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                return bytes;
            }
            finally
            {
                _probeCanvas.UnlockBits(data);
            }
        }

        private static bool Same(byte[] one, byte[] other)
        {
            if (one.Length != other.Length)
            {
                return false;
            }

            for (int i = 0; i < one.Length; i++)
            {
                if (one[i] != other[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>One of the other fonts at the size that goes with the game's font. Kept.</summary>
        private static Font OtherFont(int index, Font main)
        {
            long key = ((long)index << 40) | ((long)(int)main.Unit << 32) | (uint)Math.Round(main.Size * 64f);
            Font font;
            if (!OtherFonts.TryGetValue(key, out font))
            {
                font = new Font(FontNames[index], Math.Max(1f, main.Size * OtherFontScale), FontStyle.Regular, main.Unit);
                OtherFonts[key] = font;
            }

            return font;
        }

        /// <summary>Throws the kept fonts away when unusually many have gathered; never while one is in use.</summary>
        private static void TidyFonts()
        {
            if (OtherFonts.Count <= MostFontsKept)
            {
                return;
            }

            foreach (Font font in OtherFonts.Values)
            {
                font.Dispose();
            }

            OtherFonts.Clear();
        }

        /// <summary>How far below the top of its line a font's baseline lies, in the font's own unit.</summary>
        private static float AscentOf(Font font)
        {
            FontFamily family = font.FontFamily;
            int em = family.GetEmHeight(font.Style);
            return em > 0 ? font.Size * family.GetCellAscent(font.Style) / em : font.Size * 0.92f;
        }
    }
}
