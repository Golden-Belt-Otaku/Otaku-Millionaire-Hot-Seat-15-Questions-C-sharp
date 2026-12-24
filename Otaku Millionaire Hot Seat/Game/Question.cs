using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;

namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>One of the four answer positions of a question.</summary>
    public enum AnswerChoice
    {
        A = 0,
        B = 1,
        C = 2,
        D = 3
    }

    /// <summary>A single question as imported from a question text file.</summary>
    public sealed class Question
    {
        /// <summary>Number of text lines a question may occupy on screen.</summary>
        public const int LineCount = 3;

        /// <summary>Number of answer choices.</summary>
        public const int ChoiceCount = 4;

        public Question(string topic, IList<string> lines, IList<string> choices, AnswerChoice correct, string sourcePath)
        {
            if (lines == null)
            {
                throw new ArgumentNullException(nameof(lines));
            }

            if (choices == null)
            {
                throw new ArgumentNullException(nameof(choices));
            }

            if (lines.Count != LineCount)
            {
                throw new ArgumentException("A question has exactly three text lines (unused lines are empty).", nameof(lines));
            }

            if (choices.Count != ChoiceCount)
            {
                throw new ArgumentException("A question has exactly four answer choices.", nameof(choices));
            }

            Topic = topic ?? string.Empty;
            Lines = new ReadOnlyCollection<string>(lines.Select(l => l ?? string.Empty).ToList());
            Choices = new ReadOnlyCollection<string>(choices.Select(c => c ?? string.Empty).ToList());
            Correct = correct;
            SourcePath = sourcePath ?? string.Empty;
        }

        /// <summary>The topic (line 1 of the file). Shown beside the money tree and above the question.</summary>
        public string Topic { get; }

        /// <summary>The three question text lines (lines 2 to 4 of the file). Unused lines are empty.</summary>
        public IReadOnlyList<string> Lines { get; }

        /// <summary>The four answer choices A to D (lines 5 to 8 of the file).</summary>
        public IReadOnlyList<string> Choices { get; }

        /// <summary>Which choice is the correct answer (from line 9 of the file).</summary>
        public AnswerChoice Correct { get; }

        /// <summary>Full path of the file this question was imported from.</summary>
        public string SourcePath { get; }

        /// <summary>Text of one of the four choices.</summary>
        public string ChoiceText(AnswerChoice choice)
        {
            return Choices[(int)choice];
        }

        /// <summary>
        /// True when the file wrote the letters itself: every one of the four choices starts with its own
        /// letter and a separator ("A: ...", "B. ...", "C) ...", "D - ...").
        /// </summary>
        public bool ChoicesCarryLetters
        {
            get
            {
                for (int i = 0; i < ChoiceCount; i++)
                {
                    char letter = (char)('A' + i);
                    if (!Regex.IsMatch(
                        Choices[i],
                        @"^\s*" + letter + @"\s*[:.)\-\u2013\u2014]\s*\S",
                        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// One of the four choices as it is put on screen: with its letter in front ("B: Kyoto"), so that a
        /// player can answer by letter. When the file already wrote the letters on all four choices they are
        /// shown as written. (All four are looked at together, so that a single title such as "D.Gray-man"
        /// as choice D is not mistaken for a lettered choice.)
        /// </summary>
        public string ChoiceLabel(AnswerChoice choice)
        {
            string text = Choices[(int)choice];
            return ChoicesCarryLetters ? text : (char)('A' + (int)choice) + ": " + text;
        }

        /// <summary>The question text on a single line.</summary>
        public string FullText
        {
            get { return string.Join(" ", Lines.Where(l => l.Length > 0)); }
        }

        public override string ToString()
        {
            return Topic + ": " + FullText;
        }
    }
}
