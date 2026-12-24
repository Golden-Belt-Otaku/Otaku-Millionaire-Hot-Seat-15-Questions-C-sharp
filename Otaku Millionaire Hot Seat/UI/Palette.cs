using System.Drawing;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>A background and a text colour. When not filled the normal window colours are used.</summary>
    public struct Swatch
    {
        /// <summary>True when the background is painted in <see cref="Back"/>.</summary>
        public readonly bool Filled;

        /// <summary>Background colour.</summary>
        public readonly Color Back;

        /// <summary>Text colour.</summary>
        public readonly Color Fore;

        /// <summary>Creates a swatch.</summary>
        public Swatch(bool filled, Color back, Color fore)
        {
            Filled = filled;
            Back = back;
            Fore = fore;
        }
    }

    /// <summary>
    /// The colours of the original game, in one place so that the host's screen and the Player Screen always
    /// agree: green with white text for won and correct, orange for a locked answer, red for missed, gold for
    /// the top prize, and yellow, orange and red for a clock that is running out. One colour is not the
    /// original's: the text of the top prize that is left is black on gold, where the original had white.
    /// </summary>
    public static class Palette
    {
        /// <summary>Background of every screen (the standard window colour, as in the original).</summary>
        public static Color Surface
        {
            get { return SystemColors.Control; }
        }

        /// <summary>Normal text colour.</summary>
        public static Color Text
        {
            get { return SystemColors.ControlText; }
        }

        /// <summary>No highlight: normal window colours.</summary>
        public static Swatch Plain
        {
            get { return new Swatch(false, SystemColors.Control, SystemColors.ControlText); }
        }

        /// <summary>Colours of an amount on the money tree.</summary>
        public static Swatch Of(RungColor color)
        {
            switch (color)
            {
                case RungColor.Won:
                    return new Swatch(true, Color.Green, Color.White);
                case RungColor.Yellow:
                    return new Swatch(true, Color.Yellow, Color.Black);
                case RungColor.Orange:
                    return new Swatch(true, Color.Orange, Color.Black);
                case RungColor.Gold:
                    return new Swatch(true, Color.Gold, Color.Black);
                case RungColor.TopPrize:
                    // Black, not the white of the original: white on gold cannot be read on a projector.
                    return new Swatch(true, Color.Gold, Color.Black);
                default:
                    return Plain;
            }
        }

        /// <summary>Colours of a topic in the topic list.</summary>
        public static Swatch Of(TopicColor color)
        {
            switch (color)
            {
                case TopicColor.Correct:
                    return new Swatch(true, Color.Green, Color.White);
                case TopicColor.Wrong:
                    return new Swatch(true, Color.Red, Color.White);
                default:
                    return Plain;
            }
        }

        /// <summary>Colours of the clock.</summary>
        public static Swatch Of(ClockColor color)
        {
            switch (color)
            {
                case ClockColor.Yellow:
                    return new Swatch(true, Color.Yellow, Color.Black);
                case ClockColor.Orange:
                    return new Swatch(true, Color.Orange, Color.Black);
                case ClockColor.Red:
                    return new Swatch(true, Color.Red, Color.White);
                default:
                    return Plain;
            }
        }

        /// <summary>Colours of one of the four choices.</summary>
        public static Swatch Of(ChoiceState state)
        {
            switch (state)
            {
                case ChoiceState.Locked:
                    return new Swatch(true, Color.Orange, Color.Black);
                case ChoiceState.Correct:
                    return new Swatch(true, Color.Green, Color.White);
                default:
                    return Plain;
            }
        }

        /// <summary>Colours of the host's "C" (correct) and "I" (incorrect) markers.</summary>
        public static Swatch Of(AnswerMark mark)
        {
            switch (mark)
            {
                case AnswerMark.Correct:
                    return new Swatch(true, Color.Green, Color.White);
                case AnswerMark.Incorrect:
                    return new Swatch(true, Color.Red, Color.White);
                default:
                    return Plain;
            }
        }

        /// <summary>The orange box of the host's "correct answers to the safe haven" counter.</summary>
        public static Swatch SafeHaven
        {
            get { return new Swatch(true, Color.Orange, Color.Black); }
        }
    }
}
