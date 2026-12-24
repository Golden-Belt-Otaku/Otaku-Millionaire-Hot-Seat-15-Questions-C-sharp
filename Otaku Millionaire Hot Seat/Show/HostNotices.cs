using System;
using System.Collections.Generic;
using System.Text;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Show
{
    /// <summary>
    /// The words of what the host is told before and beside a show: the question before the show starts
    /// when files could not be read again or two rows hold the same question, the notice about sounds,
    /// and the lasting line of the bar about the displays. Nothing here opens a window, reads a file or
    /// plays a sound; the windows hand in what they found.
    /// </summary>
    public static class HostNotices
    {
        /// <summary>No more than this many file names are written out in one sentence; the others are counted.</summary>
        public const int NamesInASentence = 5;

        /// <summary>What stands at the end of the question that is asked before a show starts.</summary>
        public const string StartAnyway = "Start the show anyway?";

        /// <summary>The lasting line of the bar while a show runs on a computer with one display.</summary>
        public const string OneDisplay = "One display only: the Player Screen is open behind this window. " + WhatTheRoomSees;

        /// <summary>The same line when the Player Screen has been closed or put aside in the taskbar.</summary>
        public const string OneDisplayWithoutPlayerScreen =
            "One display only, and the Player Screen is not on screen (the Player Screen menu shows it again). " + WhatTheRoomSees;

        private const string WhatTheRoomSees =
            "Everything on this window, the right and wrong marks included, is what the room sees if this display is shown to it.";

        /// <summary>"Question 4", "Questions 4 and 9", "Questions 4, 9 and 12 to 15".</summary>
        public static string QuestionList(IList<int> numbers)
        {
            if (numbers == null || numbers.Count == 0)
            {
                return string.Empty;
            }

            var parts = new List<string>();
            int i = 0;
            while (i < numbers.Count)
            {
                int j = i;
                while (j + 1 < numbers.Count && numbers[j + 1] == numbers[j] + 1)
                {
                    j++;
                }

                if (j - i >= 2)
                {
                    parts.Add(numbers[i] + " to " + numbers[j]);
                }
                else
                {
                    for (int k = i; k <= j; k++)
                    {
                        parts.Add(numbers[k].ToString());
                    }
                }

                i = j + 1;
            }

            string joined = parts.Count == 1
                ? parts[0]
                : string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
            return (numbers.Count == 1 ? "Question " : "Questions ") + joined;
        }

        /// <summary>
        /// The questions that are the same question for the audience, group by group: the numbers (from
        /// 1) of the rows that hold the same file, or files with the same question text and the same four
        /// choices (see <see cref="QuestionFile.SameForTheAudience"/>). Each group has two numbers or
        /// more, in rising order; the groups stand in the order of their first number. Empty when every
        /// question is asked once.
        /// </summary>
        /// <param name="questions">The question of each row; null where a row has none.</param>
        /// <param name="files">
        /// For each row a text that is the same for the same file (its full path), compared without
        /// regard to capitals; null or empty where it is not known. May be null.
        /// </param>
        public static IList<IList<int>> SameQuestions(IList<Question> questions, IList<string> files)
        {
            var groups = new List<IList<int>>();
            if (questions == null)
            {
                return groups;
            }

            int count = questions.Count;
            var groupOf = new int[count];
            for (int i = 0; i < count; i++)
            {
                groupOf[i] = -1;
            }

            for (int i = 0; i < count; i++)
            {
                if (questions[i] == null || groupOf[i] >= 0)
                {
                    continue;
                }

                // Every later row is compared with the first row of its group: "the same" passes on
                // from one to the next.
                List<int> group = null;
                for (int j = i + 1; j < count; j++)
                {
                    if (questions[j] == null || groupOf[j] >= 0 || !Same(questions, files, i, j))
                    {
                        continue;
                    }

                    if (group == null)
                    {
                        group = new List<int> { i + 1 };
                        groupOf[i] = groups.Count;
                    }

                    group.Add(j + 1);
                    groupOf[j] = groups.Count;
                }

                if (group != null)
                {
                    groups.Add(group);
                }
            }

            return groups;
        }

        private static bool Same(IList<Question> questions, IList<string> files, int first, int second)
        {
            if (files != null && first < files.Count && second < files.Count
                && !string.IsNullOrEmpty(files[first])
                && string.Equals(files[first], files[second], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return QuestionFile.SameForTheAudience(questions[first], questions[second]);
        }

        /// <summary>
        /// The question the host is asked once before the show starts, or null when there is nothing to
        /// ask about. It names the questions whose files could not be read again (their copies imported
        /// earlier are used) and the questions that are the same question, and ends with
        /// <see cref="StartAnyway"/>.
        /// </summary>
        /// <param name="notReadAgain">Numbers of the questions whose files were gone or could not be opened, in rising order.</param>
        /// <param name="sameQuestions">The groups of <see cref="SameQuestions"/>.</param>
        public static string StartQuestion(IList<int> notReadAgain, IList<IList<int>> sameQuestions)
        {
            var text = new StringBuilder();
            if (notReadAgain != null && notReadAgain.Count > 0)
            {
                text.Append(notReadAgain.Count == 1 ? "The file of " : "The files of ")
                    .Append(QuestionList(notReadAgain))
                    .Append(" could not be read again. ")
                    .Append(notReadAgain.Count == 1
                        ? "The copy imported earlier will be used."
                        : "The copies imported earlier will be used.");
            }

            for (int i = 0; sameQuestions != null && i < sameQuestions.Count; i++)
            {
                if (sameQuestions[i] == null || sameQuestions[i].Count < 2)
                {
                    continue;
                }

                if (text.Length > 0)
                {
                    text.Append("\r\n\r\n");
                }

                text.Append(SameQuestionSentence(sameQuestions[i]));
            }

            if (text.Length == 0)
            {
                return null;
            }

            return text.Append("\r\n\r\n").Append(StartAnyway).ToString();
        }

        /// <summary>"Questions 5 and 6 are the same question."</summary>
        public static string SameQuestionSentence(IList<int> group)
        {
            return QuestionList(group) + " are the same question.";
        }

        /// <summary>
        /// What the Welcome page says about the sounds, or an empty string when all is well: that this
        /// copy of the program has no sounds (or lacks some), and which files in the Sounds folder
        /// cannot be played.
        /// </summary>
        /// <param name="missing">How many of the sounds the show calls for are there neither built in nor as a usable file.</param>
        /// <param name="calledFor">How many sounds the show calls for.</param>
        /// <param name="unusedFiles">Names of the files in the Sounds folder that cannot be played ("OpeningTheme.wav"); may be null.</param>
        public static string SoundsNotice(int missing, int calledFor, IList<string> unusedFiles)
        {
            var text = new StringBuilder();
            bool none = calledFor > 0 && missing >= calledFor;
            if (none)
            {
                text.Append("This copy of the program has no sounds: the show will run silently.");
            }
            else if (missing > 0)
            {
                text.Append(missing == 1 ? "1 sound of the show is" : missing + " sounds of the show are")
                    .Append(" missing from this copy of the program: nothing will be heard at ")
                    .Append(missing == 1 ? "that moment" : "those moments")
                    .Append(" of the show.");
            }

            int files = unusedFiles == null ? 0 : unusedFiles.Count;
            if (files > 0)
            {
                if (text.Length > 0)
                {
                    text.Append(' ');
                }

                text.Append(files == 1 ? "1 file" : files + " files")
                    .Append(" in the Sounds folder cannot be played");
                if (!none)
                {
                    text.Append(files == 1 ? " and the built-in sound is used instead" : " and the built-in sounds are used instead");
                }

                text.Append(": ");
                int named = Math.Min(files, NamesInASentence);
                for (int i = 0; i < named; i++)
                {
                    text.Append(i > 0 ? ", " : string.Empty).Append(unusedFiles[i]);
                }

                if (files > named)
                {
                    text.Append(" and ").Append(files - named).Append(" more");
                }

                text.Append('.');
            }

            return text.ToString();
        }

        /// <summary>
        /// The question before a new show takes the place of one that was interrupted and is still
        /// saved: starting the new show removes the saved one for good.
        /// </summary>
        /// <param name="where">Where the saved show stood, in words ("at Question 9").</param>
        /// <param name="savedAt">When it was written down, as shown to the host; may be empty.</param>
        public static string DiscardSavedShowQuestion(string where, string savedAt)
        {
            string place = string.IsNullOrWhiteSpace(where) ? string.Empty : " " + where.Trim();
            string time = string.IsNullOrWhiteSpace(savedAt) ? string.Empty : " (" + savedAt.Trim() + ")";
            return "A show that was interrupted" + place + time + " is still saved. Starting a new show discards it: "
                   + "it can then no longer be resumed.\r\n\r\nStart the new show?";
        }

        /// <summary>
        /// The lasting line of the bar on the Welcome page of a computer with two or more displays: where
        /// the Player Screen will open when the show starts, and that this window must be on a display
        /// the room cannot see. The program cannot tell which display the room sees (the projector may be
        /// the one Windows calls the main display), so it says what it will do while there is still
        /// time to drag the window across. An empty string with one display or when a number is not known.
        /// </summary>
        /// <param name="displays">How many displays the computer has now.</param>
        /// <param name="playerDisplay">The number of the display the Player Screen will take (see <see cref="DisplayNumber"/>).</param>
        /// <param name="hostDisplay">The number of the display the host's window is on.</param>
        public static string StartDisplayLine(int displays, int playerDisplay, int hostDisplay)
        {
            if (displays <= 1 || playerDisplay <= 0 || hostDisplay <= 0 || playerDisplay == hostDisplay)
            {
                return string.Empty;
            }

            return "When the show starts, the Player Screen opens full screen on display " + playerDisplay
                   + ". This window is on display " + hostDisplay
                   + ": if the room can see it here, drag it to the other display before you click Start The Show.";
        }

        /// <summary>
        /// The number Windows gives a display, read from the name Windows has for it ("\\.\DISPLAY2" is
        /// display 2); where the name ends in no number, the display's place in the list of displays,
        /// counted from 1.
        /// </summary>
        /// <param name="deviceName">The name of the display, as Windows gives it.</param>
        /// <param name="index">The place of the display in the list of displays, counted from 0.</param>
        public static int DisplayNumber(string deviceName, int index)
        {
            string name = deviceName ?? string.Empty;

            // Some versions of Windows hand out the name with a zero character and leftovers behind it.
            int end = name.IndexOf('\0');
            if (end >= 0)
            {
                name = name.Substring(0, end);
            }

            name = name.TrimEnd();
            int start = name.Length;
            while (start > 0 && name[start - 1] >= '0' && name[start - 1] <= '9')
            {
                start--;
            }

            int number;
            if (start < name.Length && name.Length - start <= 4 && int.TryParse(name.Substring(start), out number) && number > 0)
            {
                return number;
            }

            return Math.Max(0, index) + 1;
        }

        /// <summary>
        /// The lasting line of the bar while a show runs: what the host has to know about where the
        /// Player Screen is. An empty string when there is nothing to say (no show).
        /// </summary>
        /// <param name="showRunning">True while a show is on the screens.</param>
        /// <param name="displays">How many displays the computer has now.</param>
        /// <param name="playerScreenOnScreen">True when the Player Screen is shown and not put aside in the taskbar.</param>
        /// <param name="playerDisplay">The number of the display the Player Screen is on (see <see cref="DisplayNumber"/>).</param>
        /// <param name="fullScreen">True when the Player Screen is full screen.</param>
        /// <param name="sharesHostDisplay">True when the Player Screen is on the display the host's window is on.</param>
        /// <param name="coveredBy">The title of a window of the program that lies over the Player Screen on its display, or null.</param>
        public static string DisplayLine(
            bool showRunning,
            int displays,
            bool playerScreenOnScreen,
            int playerDisplay,
            bool fullScreen,
            bool sharesHostDisplay,
            string coveredBy)
        {
            if (!showRunning)
            {
                return string.Empty;
            }

            if (displays <= 1)
            {
                return playerScreenOnScreen ? OneDisplay : OneDisplayWithoutPlayerScreen;
            }

            if (!playerScreenOnScreen)
            {
                return "The Player Screen is not on screen: the Player Screen menu shows it again.";
            }

            if (sharesHostDisplay)
            {
                return "Player Screen is on display " + playerDisplay + ", the same display as this window: "
                       + "Player Screen > Move To Next Display puts it on the other one.";
            }

            string line = "Player Screen is on display " + playerDisplay + (fullScreen ? "." : ", not full screen (F11).");
            if (fullScreen && coveredBy != null)
            {
                string window = coveredBy.Trim().Length == 0 ? "A window of the program" : "The window \"" + coveredBy.Trim() + "\"";
                line = "Warning: " + window + " is covering the Player Screen on display " + playerDisplay
                       + ". Move it back to this display or close it.";
            }

            return line;
        }
    }
}
