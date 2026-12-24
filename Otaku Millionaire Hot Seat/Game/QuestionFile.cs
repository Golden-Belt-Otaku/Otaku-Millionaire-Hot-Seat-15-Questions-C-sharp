using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>The kinds of problem that stop a question file from being used.</summary>
    public enum QuestionFileProblem
    {
        /// <summary>No file was named.</summary>
        NoFileChosen,

        /// <summary>The file does not exist.</summary>
        NotFound,

        /// <summary>The file is far larger than a question file can be.</summary>
        TooLarge,

        /// <summary>The file could not be opened or read.</summary>
        Unreadable,

        /// <summary>The file is not plain text: a Word or Rich Text document, a picture, or the like.</summary>
        NotPlainText,

        /// <summary>The file has no text.</summary>
        Empty,

        /// <summary>The file has fewer than the nine lines a question needs.</summary>
        TooFewLines,

        /// <summary>Lines 2 to 4 (the question) are all blank.</summary>
        NoQuestionText,

        /// <summary>Line 5 (choice A) is blank.</summary>
        ChoiceABlank,

        /// <summary>Line 6 (choice B) is blank.</summary>
        ChoiceBBlank,

        /// <summary>Line 7 (choice C) is blank.</summary>
        ChoiceCBlank,

        /// <summary>Line 8 (choice D) is blank.</summary>
        ChoiceDBlank,

        /// <summary>Line 9 (the correct answer) is blank.</summary>
        NoAnswer,

        /// <summary>Line 9 can be read as more than one of the choices.</summary>
        AnswerUnclear,

        /// <summary>Line 9 is none of the four choices.</summary>
        AnswerNotAChoice,

        /// <summary>One of the nine lines is far longer than a line of a question can be.</summary>
        LineTooLong
    }

    /// <summary>The outcome of reading one question text file.</summary>
    public sealed class QuestionFileResult
    {
        internal QuestionFileResult(
            string sourcePath,
            Question question,
            IList<string> errors,
            IList<QuestionFileProblem> problems,
            IList<string> warnings)
        {
            if (errors.Count != problems.Count)
            {
                throw new ArgumentException("Every error needs its kind.", nameof(problems));
            }

            SourcePath = sourcePath ?? string.Empty;
            Question = question;
            Errors = new ReadOnlyCollection<string>(errors.ToList());
            Problems = new ReadOnlyCollection<QuestionFileProblem>(problems.ToList());
            Warnings = new ReadOnlyCollection<string>(warnings.ToList());
        }

        /// <summary>Full path of the file that was read.</summary>
        public string SourcePath { get; }

        /// <summary>The question, or null when the file cannot be used.</summary>
        public Question Question { get; }

        /// <summary>Problems that stop the file from being used, as sentences for the host.</summary>
        public IReadOnlyList<string> Errors { get; }

        /// <summary>The kind of each problem in <see cref="Errors"/>, in the same order.</summary>
        public IReadOnlyList<QuestionFileProblem> Problems { get; }

        /// <summary>Things worth a second look that do not stop the file from being used.</summary>
        public IReadOnlyList<string> Warnings { get; }

        /// <summary>True when the file produced a usable question.</summary>
        public bool IsValid
        {
            get { return Question != null; }
        }
    }

    /// <summary>
    /// Reads the question text files used by Otaku Millionaire Hot Seat.
    /// <para>
    /// A question file is a plain text file laid out by line number:
    /// line 1 is the topic, lines 2 to 4 are the question text (leave unused lines blank),
    /// lines 5 to 8 are answer choices A to D, and line 9 is the correct answer, written either as the exact
    /// text of the correct choice or as its letter (A, B, C or D). Anything after line 9 is ignored, so files
    /// written for the original Visual Basic version (which carried four character counts on lines 10 to 13)
    /// load unchanged; in such a file line 9 is always read as the text of a choice, as the original did.
    /// </para>
    /// </summary>
    public static class QuestionFile
    {
        /// <summary>Lines a file must contain: topic, three question lines, four choices and the answer.</summary>
        public const int RequiredLineCount = 9;

        /// <summary>Files larger than this are refused; a question file is a few hundred bytes.</summary>
        public const long MaximumFileBytes = 1024 * 1024;

        /// <summary>
        /// A file with a line longer than this among its nine is refused. The longest texts the screens
        /// can show whole have a few hundred characters; a line of thousands is the sign of a file of
        /// another kind, or of a text whose line breaks were lost - and Windows takes long over laying
        /// out a very long line, the longer the worse.
        /// </summary>
        public const int MaximumLineLength = 1000;

        /// <summary>
        /// The limit for line 9, which can repeat a choice with a letter or a label in front of it
        /// ("The correct answer is: (B) ..."). It is higher by more than those need: with the limit of
        /// the other lines, "line 9 is too long" told the host that line 9 repeats the one choice
        /// that has nearly 1,000 characters.
        /// </summary>
        public const int MaximumAnswerLength = MaximumLineLength + 40;

        // "B", "b)", "(B)", "[B]", "B.", "Choice B", "Option B", "Answer: B" - also with the full-width
        // letters, brackets, colon and full stop of a Japanese keyboard.
        private static readonly Regex LetterAnswer = new Regex(
            @"^(?:answer\s*[:\-]?\s*)?(?:(?:choice|option|letter)\s+)?[\(\[\uFF08\uFF3B]?(?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])[\)\]\uFF09\uFF3D]?\s*[\.\:\)\uFF0E\uFF1A]?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        // The words people write in front of an answer: "Answer", "Correct answer", "The answer is".
        private static readonly Regex AnswerLabel = new Regex(
            @"^(?:the\s+)?(?:correct\s+)?answer(?:\s+is)?\s*",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        // The sign that can stand behind those words: "Answer:", "Correct answer -", "answer =". A dash
        // directly before a digit is no such sign: "The answer is -5" means minus five, never five.
        private static readonly Regex LabelSign = new Regex(
            @"^(?:[:=]|[\-\u2013\u2014](?!\.?\d))\s*",
            RegexOptions.CultureInvariant);

        // The dashes people type for a minus sign, beside the plain one; and the signs of a label.
        private static readonly Regex OtherDash = new Regex("[\u2010-\u2015\u2212]", RegexOptions.CultureInvariant);
        private static readonly Regex SignInFront = new Regex("^[:=-]", RegexOptions.CultureInvariant);

        private static readonly Regex WhitespaceRun = new Regex(@"\s+", RegexOptions.CultureInvariant);

        // Every way a file may write the letter of a choice in front of it: "A: ", "b) ", "C - ", "D.",
        // and also "(A) ", "[B] ", "(A): " and the full-width letters, colon, full stop and brackets.
        // (Behind a bracket only a colon is taken off with the letter: a dash or a full stop there
        // can belong to the text, as in "(B) -5" and "(C) .5".)
        // A dash that follows a blank and stands directly before a digit is a minus sign and no such
        // sign: "A -5" is not the letter A in front of a 5. Nothing is taken off there, so that a 5 on
        // line 9 is never read as that choice. ("A - 5", "A -Kyoto" and "A-5" are lettered as before.)
        private static readonly Regex OwnLetter = new Regex(
            @"^(?:(?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])(?!\s+[\-\u2013\u2014]\.?\d)\s*[:.)\-\u2013\u2014\uFF1A\uFF0E\uFF09]|[(\[\uFF08\uFF3B](?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])[)\]\uFF09\uFF3D](?:\s*[:\uFF1A])?)\s*(?=\S)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>The place (0 to 3) a letter stands for, in either width and case; -1 for any other character.</summary>
        private static int LetterIndex(char letter)
        {
            foreach (char first in new[] { 'A', 'a', '\uFF21', '\uFF41' })
            {
                if (letter >= first && letter < first + 4)
                {
                    return letter - first;
                }
            }

            return -1;
        }

        /// <summary>The letter a choice is written with ("B: Kyoto", "(B) Kyoto") as a place, or -1 when it has none.</summary>
        private static int OwnLetterOf(string choice)
        {
            Match own = OwnLetter.Match(NormalizeForMatch(choice));
            return own.Success ? LetterIndex(own.Groups["letter"].Value[0]) : -1;
        }

        // A text that is nothing but a letter, bare or dressed up: "B", "B.", "b)", "(B)", "[B]".
        private static readonly Regex LetterAlone = new Regex(
            @"^[\(\[\uFF08\uFF3B]?(?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])[\)\]\uFF09\uFF3D]?\s*[\.\:\)\uFF0E\uFF1A]?$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>
        /// True when a text is nothing but the letter of that place, in either width and case, bare
        /// or dressed up the way people write a letter ("B", "B.", "b)", "(B)", "[B]").
        /// </summary>
        private static bool IsLetter(string text, int place)
        {
            Match alone = LetterAlone.Match(text);
            return alone.Success && LetterIndex(alone.Groups["letter"].Value[0]) == place;
        }

        // A letter in quotation marks, in Japanese brackets or in front of a Japanese full stop.
        private static readonly Regex LetterInQuotes = new Regex(
            @"^(?:[""'\u201C\u2018\u00AB\uFF02\uFF07]\s*(?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])\s*[""'\u201D\u2019\u00BB\uFF02\uFF07]"
            + @"|[\u300C\u300E\u3010\u3008\u300A\u3014\uFF62]\s*(?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])\s*[\u300D\u300F\u3011\u3009\u300B\u3015\uFF63]"
            + @"|(?<letter>[A-D\uFF21-\uFF24\uFF41-\uFF44])\s*[\u3002\uFF61])$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>
        /// The same for a choice as it is written, which can also have the letter in quotation marks, in
        /// Japanese brackets or in front of a Japanese full stop. Not for what is left of a choice
        /// when its own letter was taken off: the more is taken for a letter there, the more
        /// ordinary choices ("C.C.") make the letter on line 9 unclear.
        /// </summary>
        private static bool IsLetterAsWritten(string choice, int place)
        {
            Match quoted = LetterInQuotes.Match(choice);
            return IsLetter(choice, place) || (quoted.Success && LetterIndex(quoted.Groups["letter"].Value[0]) == place);
        }

        // "C.C.", "D.C.", "B.C.", "A.D.": a name or an abbreviation, not a letter with its own letter in
        // front of it. Exactly this form: two plain capitals, a plain full stop behind each, no blank and
        // nothing else. ("C. C.", "c.c.", "C.C" and the full-width form are still read as a letter
        // behind a letter.)
        private static readonly Regex Abbreviation = new Regex(@"^[A-Z]\.[A-Z]\.$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The text with the full-width forms of a Japanese keyboard (letters, digits, brackets,
        /// colon, full stop: U+FF01 to U+FF5E) turned into the plain ones. Its length stays.
        /// </summary>
        private static string Narrow(string text)
        {
            char[] narrow = null;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] >= '\uFF01' && text[i] <= '\uFF5E')
                {
                    narrow = narrow ?? text.ToCharArray();
                    narrow[i] = (char)(text[i] - 0xFEE0);
                }
            }

            return narrow == null ? text : new string(narrow);
        }

        /// <summary>Reads and checks a question file. Never throws for a bad or unreadable file.</summary>
        public static QuestionFileResult Load(string path)
        {
            var errors = new List<string>();
            var problems = new List<QuestionFileProblem>();
            var warnings = new List<string>();

            if (string.IsNullOrWhiteSpace(path))
            {
                problems.Add(QuestionFileProblem.NoFileChosen);
                errors.Add("No file was chosen.");
                return new QuestionFileResult(path, null, errors, problems, warnings);
            }

            byte[] bytes;
            try
            {
                string access = ForFileAccess(path);
                var info = new FileInfo(access);
                if (!info.Exists)
                {
                    problems.Add(QuestionFileProblem.NotFound);
                    errors.Add("The file could not be found.");
                    return new QuestionFileResult(path, null, errors, problems, warnings);
                }

                if (info.Length > MaximumFileBytes)
                {
                    problems.Add(QuestionFileProblem.TooLarge);
                    errors.Add("The file is too large to be a question file (larger than 1 MB).");
                    return new QuestionFileResult(path, null, errors, problems, warnings);
                }

                bytes = File.ReadAllBytes(access);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is NotSupportedException || ex is ArgumentException ||
                                       ex is System.Security.SecurityException)
            {
                problems.Add(QuestionFileProblem.Unreadable);
                errors.Add("The file could not be read: " + ex.Message);
                return new QuestionFileResult(path, null, errors, problems, warnings);
            }

            string kind = KindIfNotPlainText(bytes);
            if (kind != null)
            {
                problems.Add(QuestionFileProblem.NotPlainText);
                errors.Add(
                    "This is not a plain text file" + kind + ". Open it in the program it was written with, " +
                    "choose Save As, pick \"Plain Text (*.txt)\" and import the file that gives.");
                return new QuestionFileResult(path, null, errors, problems, warnings);
            }

            return Parse(Decode(bytes), path);
        }

        /// <summary>
        /// The path in a form Windows accepts whatever its length. Paths of 248 characters and more are made
        /// absolute and given the "\\?\" prefix; shorter ones are returned as they are.
        /// </summary>
        /// <exception cref="ArgumentException">The path contains characters a path cannot have.</exception>
        public static string ForFileAccess(string path)
        {
            const int longestPlainPath = 247;
            if (string.IsNullOrEmpty(path) || path.Length <= longestPlainPath ||
                path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal))
            {
                return path;
            }

            string full = Path.GetFullPath(path);
            return full.StartsWith(@"\\", StringComparison.Ordinal)
                ? @"\\?\UNC\" + full.Substring(2)
                : @"\\?\" + full;
        }

        /// <summary>
        /// Says what the file seems to be when its bytes are not plain text, as words that finish the
        /// sentence "This is not a plain text file" (possibly none); null when the bytes can be text.
        /// </summary>
        private static string KindIfNotPlainText(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 4)
            {
                return null;
            }

            if (StartsWith(bytes, 0x50, 0x4B, 0x03, 0x04) || StartsWith(bytes, 0xD0, 0xCF, 0x11, 0xE0))
            {
                // The beginning that Word, Excel and PowerPoint files and ZIP archives have in common.
                return " (it looks like a Word document or another Office or ZIP file)";
            }

            if (StartsWith(bytes, 0x7B, 0x5C, 0x72, 0x74, 0x66))
            {
                return " (it looks like a Rich Text document from WordPad or Word)";
            }

            if (StartsWith(bytes, 0x25, 0x50, 0x44, 0x46))
            {
                return " (it looks like a PDF document)";
            }

            if (StartsWith(bytes, 0x89, 0x50, 0x4E, 0x47) || StartsWith(bytes, 0xFF, 0xD8, 0xFF) ||
                StartsWith(bytes, 0x47, 0x49, 0x46, 0x38))
            {
                return " (it looks like a picture)";
            }

            // Text never holds zero bytes, except text saved as "Unicode" (two or four bytes a character).
            bool bigEndian;
            if (HasUnicodeMark(bytes) || LooksLikeUtf16(bytes, out bigEndian))
            {
                return null;
            }

            // Zero bytes after the last character (a file that was not written out to its end) are not held
            // against the text in front of them.
            int end = bytes.Length;
            while (end > 0 && bytes[end - 1] == 0)
            {
                end--;
            }

            int sample = Math.Min(end, 4096);
            int zeros = 0;
            for (int i = 0; i < sample; i++)
            {
                if (bytes[i] == 0)
                {
                    zeros++;
                }
            }

            return zeros * 100 > sample ? string.Empty : null;
        }

        private static bool StartsWith(byte[] bytes, params byte[] start)
        {
            if (bytes.Length < start.Length)
            {
                return false;
            }

            for (int i = 0; i < start.Length; i++)
            {
                if (bytes[i] != start[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasUnicodeMark(byte[] bytes)
        {
            return StartsWith(bytes, 0xFF, 0xFE) || StartsWith(bytes, 0xFE, 0xFF) ||
                   StartsWith(bytes, 0x00, 0x00, 0xFE, 0xFF);
        }

        /// <summary>
        /// True for text saved two bytes a character without the mark that says so: of the first bytes,
        /// (nearly) every second one is zero and the ones in between (nearly) never are.
        /// </summary>
        private static bool LooksLikeUtf16(byte[] bytes, out bool bigEndian)
        {
            bigEndian = false;
            int pairs = Math.Min(bytes.Length, 4096) / 2;
            if (pairs < 2 || bytes.Length % 2 != 0)
            {
                return false;
            }

            int zeroFirst = 0;
            int zeroSecond = 0;
            for (int i = 0; i < pairs; i++)
            {
                if (bytes[2 * i] == 0)
                {
                    zeroFirst++;
                }

                if (bytes[2 * i + 1] == 0)
                {
                    zeroSecond++;
                }
            }

            if (zeroSecond * 10 >= pairs * 6 && zeroFirst * 20 <= pairs)
            {
                return true;
            }

            if (zeroFirst * 10 >= pairs * 6 && zeroSecond * 20 <= pairs)
            {
                bigEndian = true;
                return true;
            }

            return false;
        }

        /// <summary>Checks question file text that has already been read.</summary>
        public static QuestionFileResult Parse(string text, string sourcePath)
        {
            var errors = new List<string>();
            var problems = new List<QuestionFileProblem>();
            var warnings = new List<string>();

            List<string> lines = (text ?? string.Empty)
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
                .Select(CleanLine)
                .ToList();

            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            if (lines.Count == 0)
            {
                problems.Add(QuestionFileProblem.Empty);
                errors.Add("The file is empty.");
                return new QuestionFileResult(sourcePath, null, errors, problems, warnings);
            }

            if (lines.Count < RequiredLineCount)
            {
                problems.Add(QuestionFileProblem.TooFewLines);
                errors.Add(
                    "The file has " + lines.Count + (lines.Count == 1 ? " line" : " lines") +
                    " but a question file needs 9: the topic, three question lines (leave unused lines blank), " +
                    "four answer choices and the correct answer.");
                return new QuestionFileResult(sourcePath, null, errors, problems, warnings);
            }

            // Nothing of such a file is looked at further. (Of line 9 the message gives neither a
            // word nor the length: the host must not learn the answers.)
            List<int> tooLong = Enumerable.Range(0, RequiredLineCount).Where(
                i => lines[i].Length > (i == RequiredLineCount - 1 ? MaximumAnswerLength : MaximumLineLength)).ToList();
            if (tooLong.Count > 0)
            {
                // A long line 9 named beside a long choice would give the answer away: such a line
                // 9 can only be usable if it repeats that choice. So where a choice is too long,
                // line 9 is not named, and what is said about it is the same whatever it holds.
                bool aChoice = tooLong.Any(i => i >= 4 && i < RequiredLineCount - 1);
                if (aChoice)
                {
                    tooLong.Remove(RequiredLineCount - 1);
                }

                string most = MaximumLineLength.ToString("N0", CultureInfo.InvariantCulture);
                string mostOfLine9 = MaximumAnswerLength.ToString("N0", CultureInfo.InvariantCulture);
                string limit = !tooLong.Contains(RequiredLineCount - 1) ? "a line can have " + most + " characters at most."
                    : tooLong.Count == 1 ? "it can have " + mostOfLine9 + " characters at most."
                    : "a line can have " + most + " characters at most, and line 9 can have " + mostOfLine9 + ".";
                problems.Add(QuestionFileProblem.LineTooLong);
                errors.Add(
                    (tooLong.Count == 1
                        ? "Line " + (tooLong[0] + 1) + " (" + LineName(tooLong[0]) + ") is"
                        : "Lines " + string.Join(", ", tooLong.Take(tooLong.Count - 1).Select(i => (i + 1).ToString(CultureInfo.InvariantCulture)))
                          + " and " + (tooLong[tooLong.Count - 1] + 1).ToString(CultureInfo.InvariantCulture) + " are")
                    + " too long: " + limit
                    + (aChoice ? " If line 9 repeats a choice, shorten it there as well." : string.Empty));
                return new QuestionFileResult(sourcePath, null, errors, problems, warnings);
            }

            string topic = lines[0];
            var questionLines = new List<string> { lines[1], lines[2], lines[3] };
            var choices = new List<string> { lines[4], lines[5], lines[6], lines[7] };
            string answer = lines[8];

            if (topic.Length == 0)
            {
                warnings.Add("Line 1 (the topic) is blank.");
            }

            if (questionLines.All(l => l.Length == 0))
            {
                problems.Add(QuestionFileProblem.NoQuestionText);
                errors.Add("Lines 2 to 4 (the question) are all blank.");
            }

            for (int i = 0; i < choices.Count; i++)
            {
                if (choices[i].Length == 0)
                {
                    problems.Add(QuestionFileProblem.ChoiceABlank + i);
                    errors.Add("Line " + (5 + i) + " (choice " + (char)('A' + i) + ") is blank.");
                }
            }

            int correctIndex = -1;
            if (answer.Length == 0)
            {
                problems.Add(QuestionFileProblem.NoAnswer);
                errors.Add("Line 9 (the correct answer) is blank.");
            }
            else if (errors.Count == 0)
            {
                // A file in the original program's layout carries four whole numbers on lines 10 to 13.
                // There line 9 was always the text of the correct choice, never a letter.
                bool originalLayout = lines.Count >= RequiredLineCount + 4
                                      && lines.Skip(RequiredLineCount).Take(4).All(IsWholeNumber);
                AnswerProblem problem;
                correctIndex = MatchAnswer(answer, choices, originalLayout, out problem);
                if (problem == AnswerProblem.SeveralChoices)
                {
                    problems.Add(QuestionFileProblem.AnswerUnclear);
                    errors.Add(
                        "Line 9 (the correct answer) matches more than one answer choice, so the correct " +
                        "choice cannot be told apart.");
                    correctIndex = -1;
                }
                else if (problem == AnswerProblem.LetterOrText)
                {
                    problems.Add(QuestionFileProblem.AnswerUnclear);
                    errors.Add(
                        "Line 9 (the correct answer) names one answer choice by its letter and another by its " +
                        "text (it is a single letter, or words such as \"Choice B\", and that letter is also the " +
                        "text of another choice, with or without that choice's own letter in front of it), so it " +
                        "is not clear which choice is meant. Write the letter and the text together on line 9, for " +
                        "example \"B: \" followed by the text of choice B.");
                    correctIndex = -1;
                }
                else if (problem == AnswerProblem.LetterAndTextDisagree)
                {
                    problems.Add(QuestionFileProblem.AnswerUnclear);
                    errors.Add(
                        "Line 9 (the correct answer) begins with the letter of one answer choice but gives the " +
                        "text of another, so it is not clear which choice is meant. Correct the letter or the text.");
                    correctIndex = -1;
                }
                else if (problem == AnswerProblem.LetterOrPlace)
                {
                    problems.Add(QuestionFileProblem.AnswerUnclear);
                    errors.Add(
                        "Line 9 (the correct answer) is a letter, and the answer choices on lines 5 to 8 are " +
                        "written with letters of their own in another order (lines that were moved, or a letter " +
                        "that stands twice). With such choices a letter does not say for certain which one is " +
                        "meant: it can be the choice in that place or the choice with that letter. Put the " +
                        "choices in the order of their letters, or copy the whole line of the correct choice to line 9.");
                    correctIndex = -1;
                }
                else if (correctIndex < 0)
                {
                    // The text of line 9 is not repeated here: this message is shown to the host, who must
                    // not learn the answers before the show.
                    problems.Add(QuestionFileProblem.AnswerNotAChoice);
                    errors.Add(
                        "Line 9 (the correct answer) is not the same as any of the four answer choices on " +
                        "lines 5 to 8 and is not a letter from A to D.");
                }
            }

            if (errors.Count == 0)
            {
                var distinct = new HashSet<string>(choices.Select(NormalizeForMatch), StringComparer.OrdinalIgnoreCase);
                if (distinct.Count < choices.Count)
                {
                    warnings.Add("Two or more answer choices have the same text.");
                }
            }

            if (errors.Count > 0)
            {
                return new QuestionFileResult(sourcePath, null, errors, problems, warnings);
            }

            var question = new Question(topic, questionLines, choices, (AnswerChoice)correctIndex, sourcePath);
            return new QuestionFileResult(sourcePath, question, errors, problems, warnings);
        }

        /// <summary>
        /// Turns file bytes into text. Honors a byte order mark, otherwise reads the file as UTF-8 and, when the
        /// bytes are not valid UTF-8, as the Windows ANSI code page (the encoding older Notepad versions save in).
        /// </summary>
        public static string Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return string.Empty;
            }

            int n = bytes.Length;
            if (n >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
            {
                return new UTF32Encoding(false, true).GetString(bytes, 4, n - 4);
            }

            if (n >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
            {
                return new UTF32Encoding(true, true).GetString(bytes, 4, n - 4);
            }

            if (n >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                return new UTF8Encoding(false).GetString(bytes, 3, n - 3);
            }

            if (n >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                return Encoding.Unicode.GetString(bytes, 2, n - 2);
            }

            if (n >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(bytes, 2, n - 2);
            }

            // Two bytes a character without the mark that says so (some programs leave it out).
            bool bigEndian;
            if (LooksLikeUtf16(bytes, out bigEndian))
            {
                return (bigEndian ? Encoding.BigEndianUnicode : Encoding.Unicode).GetString(bytes);
            }

            try
            {
                return new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.Default.GetString(bytes);
            }
        }

        /// <summary>Why the answer line could not be tied to one choice.</summary>
        private enum AnswerProblem
        {
            None,

            /// <summary>The text on the answer line is the text of more than one choice.</summary>
            SeveralChoices,

            /// <summary>The answer line is a letter and also the text of a choice in another place.</summary>
            LetterOrText,

            /// <summary>The answer line begins with the letter of one choice and gives the text of another.</summary>
            LetterAndTextDisagree,

            /// <summary>
            /// The answer line is a letter, the choices carry letters of their own (at least three
            /// of the four), and another choice than the one in that place carries that letter; or all
            /// four hold the letters A to D, written alike in any way, and not in their order.
            /// </summary>
            LetterOrPlace,
        }

        /// <summary>
        /// Finds which choice the answer line names. Returns the choice index (0 to 3) or -1 when nothing
        /// matches or the line can be read in two ways. The line is tried as it stands and then without
        /// what people put around an answer ("Answer: Kyoto", "\"Kyoto\"", "Kyoto."); the first reading that
        /// names a choice, or that is unclear, decides.
        /// </summary>
        /// <remarks>
        /// The sign behind the words of a label comes off last, because it can belong to the answer: with
        /// the choices "LOVE" and "=LOVE", "Answer =LOVE." is the second one, also when the sign is typed
        /// in another width or as another dash than in the choice. Only where no choice begins with the
        /// sign is it part of the label. A sign that touches the words ("Answer:re") can be both: where
        /// "re" and ":re" are two choices, the line is unclear.
        /// </remarks>
        private static int MatchAnswer(string answer, IList<string> choices, bool textOnly, out AnswerProblem problem)
        {
            int index = MatchReading(answer, choices, textOnly, out problem);
            if (index >= 0 || problem != AnswerProblem.None)
            {
                return index;
            }

            // The label is looked for in the plain form of the line ("Answer" with the full-width
            // colon of a Japanese keyboard, or typed in full-width letters), and taken off the line
            // as it is written: both have the same length.
            string words = AnswerLabel.Match(Narrow(answer)).Value;
            string behindWords = answer.Substring(words.Length);
            List<string> withSign = Undressed(behindWords);
            index = MatchFirst(withSign, choices, textOnly, out problem);
            if (words.Length == 0 || problem != AnswerProblem.None)
            {
                return index;
            }

            if (index < 0)
            {
                List<int> alike = ChoicesWithThatSign(withSign, choices);
                if (alike.Count > 1)
                {
                    problem = AnswerProblem.SeveralChoices;
                    return -1;
                }

                index = alike.Count == 1 ? alike[0] : -1;
            }

            Match sign = LabelSign.Match(Narrow(behindWords));
            bool canBeBoth = sign.Success && !char.IsWhiteSpace(words[words.Length - 1]);
            if (index >= 0 && !canBeBoth)
            {
                return index;
            }

            AnswerProblem problemWithoutSign;
            int withoutSign = MatchFirst(Undressed(behindWords.Substring(sign.Length)), choices, textOnly, out problemWithoutSign);
            if (index < 0)
            {
                problem = problemWithoutSign;
                return withoutSign;
            }

            if (withoutSign >= 0 && withoutSign != index)
            {
                problem = AnswerProblem.SeveralChoices;
                return -1;
            }

            return index;
        }

        /// <summary>The choice that the first reading names which names one or is unclear; -1 for none.</summary>
        private static int MatchFirst(IEnumerable<string> readings, IList<string> choices, bool textOnly, out AnswerProblem problem)
        {
            problem = AnswerProblem.None;
            foreach (string reading in readings)
            {
                int index = MatchReading(reading, choices, textOnly, out problem);
                if (index >= 0 || problem != AnswerProblem.None)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// The choices that one of the readings gives, sign in front included, when the full-width form
        /// of that sign counts as the plain one and every dash as the plain dash. Only the sign: with
        /// the choices "5" and "-5", a line 9 in full-width digits is refused for both, so that the
        /// refusal says nothing about the answer. Readings that begin with no sign are left out.
        /// </summary>
        private static List<int> ChoicesWithThatSign(IEnumerable<string> readings, IList<string> choices)
        {
            List<string> signed = readings.Select(WithPlainSign).Where(r => SignInFront.IsMatch(r)).ToList();
            return IndexesWhere(
                choices,
                c => signed.Contains(WithPlainSign(OwnLetter.Replace(NormalizeForMatch(c), string.Empty))));
        }

        private static string WithPlainSign(string text)
        {
            string normalized = NormalizeForMatch(text);
            return normalized.Length == 0
                ? normalized
                : OtherDash.Replace(Narrow(normalized.Substring(0, 1)), "-") + normalized.Substring(1).ToUpperInvariant();
        }

        /// <summary>A text as it is, then without quotation marks and a final full stop.</summary>
        private static List<string> Undressed(string text)
        {
            var readings = new List<string>();
            string current = text;
            foreach (Func<string, string> step in new Func<string, string>[] { t => t, WithoutQuotes, WithoutFullStop, WithoutQuotes })
            {
                current = step(current).Trim();
                if (current.Length > 0 && !readings.Contains(current))
                {
                    readings.Add(current);
                }
            }

            return readings;
        }

        private static string WithoutQuotes(string text)
        {
            const string opening = "\"'\u201C\u2018\u00AB";
            const string closing = "\"'\u201D\u2019\u00BB";
            if (text.Length >= 3 && opening.IndexOf(text[0]) >= 0 && closing.IndexOf(text[text.Length - 1]) >= 0)
            {
                return text.Substring(1, text.Length - 2);
            }

            return text;
        }

        private static string WithoutFullStop(string text)
        {
            return text.Length >= 2 && text[text.Length - 1] == '.' ? text.Substring(0, text.Length - 1) : text;
        }

        /// <summary>
        /// One reading of the answer line: as the text of a choice (exactly, then with spacing and capitals
        /// ignored, then with a leading "A:" to "D:" ignored on either side) and as a letter. When both are
        /// possible they must name the same choice, except in a file in the original program's layout,
        /// where the line is the text of a choice and nothing else.
        /// </summary>
        private static int MatchReading(string answer, IList<string> choices, bool textOnly, out AnswerProblem problem)
        {
            problem = AnswerProblem.None;

            bool severalChoices;
            bool disagree;
            int byText = MatchText(answer, choices, out severalChoices, out disagree);
            if (severalChoices)
            {
                problem = AnswerProblem.SeveralChoices;
                return -1;
            }

            if (disagree)
            {
                problem = AnswerProblem.LetterAndTextDisagree;
                return -1;
            }

            if (textOnly && byText >= 0)
            {
                return byText;
            }

            Match letter = LetterAnswer.Match(Narrow(answer));
            int byLetter = letter.Success ? LetterIndex(letter.Groups["letter"].Value[0]) : -1;
            if (byText >= 0 && byLetter >= 0 && byText != byLetter)
            {
                // Choices such as the blood types "B", "A", "AB", "O" with "B" on line 9: the first choice
                // by its text, the second by its letter. Guessing either way could score the show wrongly.
                problem = AnswerProblem.LetterOrText;
                return -1;
            }

            if (byText < 0 && byLetter >= 0)
            {
                // The same doubt when the letter is dressed up ("(B)", "Choice B") and another choice has
                // that very letter as its text.
                // A choice that is written with its own letter counts by the text behind that letter:
                // "A: B" has the text "B", and so have "(A) B" and "[A] B" (as in MatchText, which
                // finds the plain "B" of line 9 behind the letter of "A: B").
                for (int i = 0; i < choices.Count; i++)
                {
                    if (i == byLetter)
                    {
                        continue;
                    }

                    string theirs = NormalizeForMatch(choices[i]);
                    if (IsLetterAsWritten(theirs, byLetter)
                        || (!Abbreviation.IsMatch(theirs) && IsLetter(OwnLetter.Replace(theirs, string.Empty), byLetter)))
                    {
                        problem = AnswerProblem.LetterOrText;
                        return -1;
                    }
                }
            }

            int[] moved = byText < 0 && byLetter >= 0 ? LettersInAnotherOrder(choices) : null;
            if (moved != null)
            {
                // Lines that were moved after they were lettered in a way OwnLetter does not know
                // ("Choice B: Naruto", "Choice A: Bleach", ...), or choices that differ by such a letter
                // ("Class D", "Class A", "Class B", "Class C"). There every letter is refused, also the
                // one that stands in its own place: refusing the moved ones only would tell the host
                // that the answer is one of them. Except where that choice is written with its
                // letter in a known way ("C) Akira") or is nothing but the letter: it is clear.
                string there = choices[byLetter];
                bool clear = moved[byLetter] == byLetter
                             && (OwnLetterOf(there) == byLetter || IsLetterAsWritten(NormalizeForMatch(there), byLetter));
                if (!clear)
                {
                    problem = AnswerProblem.LetterOrPlace;
                    return -1;
                }
            }

            if (byLetter >= 0)
            {
                // The choices are written with letters of their own (at least three of the four:
                // two that begin like letters are titles, "D.Gray-man" and "B-Daman"), and another
                // choice than the one in that place is written with the letter of line 9
                // ("B: Naruto" on line 5, "A: Bleach" on line 6 - lines that were moved after they
                // were lettered - or a letter that stands twice): the letter names one choice by
                // its place and another by the letter in front of it. A letter that no choice is
                // written with can only be meant by its place. That the letter is also the text
                // of the choice in its place changes nothing ("B: A", "A: B", "C: AB", "D: O" with
                // "B": the second choice by its place and by its text, the first by its letter).
                int[] own = choices.Select(OwnLetterOf).ToArray();
                if (own.Count(o => o >= 0) >= 3 && Enumerable.Range(0, own.Length).Any(i => i != byLetter && own[i] == byLetter))
                {
                    problem = AnswerProblem.LetterOrPlace;
                    return -1;
                }
            }

            return byText >= 0 ? byText : byLetter;
        }

        /// <summary>
        /// The letters (as places) of four choices that hold the letters A to D, each one once, all at
        /// the beginning or all at the end and written alike, in another order than that of their
        /// places; null for all other choices. The way they are written does not matter: this is only
        /// a reason to doubt a letter on line 9, and no text is ever matched by it. At the end a blank in front of the letter is not enough: titles
        /// end like that ("Initial D", "Vitamin A", "Plan B", "Hepatitis C"), with or without a
        /// full stop behind them. The same sign or word must stand beside it ("Naruto (B)", "Naruto - B").
        /// </summary>
        private static int[] LettersInAnotherOrder(IList<string> choices)
        {
            string[] texts = choices.Select(c => Narrow(NormalizeForMatch(c)).ToUpperInvariant()).ToArray();
            int[] letters = LettersAtTheBeginning(texts, false)
                            ?? LettersAtTheBeginning(texts.Select(t => new string(t.TrimEnd('.', ' ').Reverse().ToArray())).ToArray(), true);
            return letters == null || letters.SequenceEqual(new[] { 0, 1, 2, 3 }) ? null : letters;
        }

        /// <summary>
        /// The four different letters (as places) that the texts hold at their beginning, or null. In
        /// front of the letter all four have the same signs or words, or nothing; behind it the same
        /// signs, blanks set aside; and the letter stands alone: no letter or digit touches it. (Texts
        /// that are written backwards give the letters at the end.) With <paramref name="signNeeded"/>
        /// there must be something of that beside the letter, on one side at least.
        /// </summary>
        private static int[] LettersAtTheBeginning(string[] texts, bool signNeeded)
        {
            int place = 0;
            while (texts.All(t => place < t.Length && t[place] == texts[0][place]))
            {
                place++;
            }

            if (place > 0 && char.IsLetterOrDigit(texts[0][place - 1]))
            {
                return null;
            }

            var letters = new int[texts.Length];
            string signs = null;
            for (int i = 0; i < texts.Length; i++)
            {
                string text = texts[i];
                letters[i] = place < text.Length ? LetterIndex(text[place]) : -1;
                if (letters[i] < 0)
                {
                    return null;
                }

                int end = place + 1;
                while (end < text.Length && !char.IsLetterOrDigit(text[end]))
                {
                    end++;
                }

                string behind = text.Substring(place + 1, end - place - 1);
                bool alone = behind.Length > 0 || end == text.Length;
                behind = behind.Replace(" ", string.Empty);
                if (!alone || (signNeeded && place == 0 && behind.Length == 0) || (signs != null && behind != signs))
                {
                    return null;
                }

                signs = behind;
            }

            return letters.Distinct().Count() == letters.Length ? letters : null;
        }

        /// <summary>
        /// Finds the choice whose text the answer line gives, or -1. <paramref name="disagree"/> is set when
        /// the line begins with the letter of one choice and its text is that of another.
        /// </summary>
        private static int MatchText(string answer, IList<string> choices, out bool ambiguous, out bool disagree)
        {
            ambiguous = false;
            disagree = false;

            List<int> exact = IndexesWhere(choices, c => string.Equals(c, answer, StringComparison.Ordinal));
            if (exact.Count == 1)
            {
                return exact[0];
            }

            if (exact.Count > 1)
            {
                ambiguous = true;
                return -1;
            }

            string normalizedAnswer = NormalizeForMatch(answer);
            List<int> loose = IndexesWhere(
                choices,
                c => string.Equals(NormalizeForMatch(c), normalizedAnswer, StringComparison.OrdinalIgnoreCase));
            if (loose.Count == 1)
            {
                return loose[0];
            }

            if (loose.Count > 1)
            {
                ambiguous = true;
                return -1;
            }

            // "B: Kyoto" on line 9 for a choice written as "Kyoto", or the other way round. A choice may
            // itself begin like a letter ("D.Gray-man", "C-3PO"), so what looks like a letter is taken off
            // one side at a time before it is taken off both: the line without its letter against the
            // choices as written, the line as written against the choices without theirs, then both without.
            List<string> written = choices.Select(NormalizeForMatch).ToList();
            List<string> bare = written.Select(c => OwnLetter.Replace(c, string.Empty)).ToList();
            Match prefix = OwnLetter.Match(normalizedAnswer);
            string strippedAnswer = OwnLetter.Replace(normalizedAnswer, string.Empty);
            int letter = prefix.Success ? LetterIndex(prefix.Groups["letter"].Value[0]) : -1;

            if (prefix.Success)
            {
                List<int> asWritten = IndexesWhere(written, c => string.Equals(c, strippedAnswer, StringComparison.OrdinalIgnoreCase));
                if (asWritten.Count > 1)
                {
                    ambiguous = true;
                    return -1;
                }

                if (asWritten.Count == 1)
                {
                    // "B: Kyoto" when Kyoto is choice A: the letter or the text is a slip, and nobody can say which.
                    if (letter != asWritten[0])
                    {
                        disagree = true;
                        return -1;
                    }

                    return asWritten[0];
                }
            }

            // Nothing was taken off the line here, so there is no letter that could disagree.
            List<int> withoutTheirs = IndexesWhere(bare, c => string.Equals(c, normalizedAnswer, StringComparison.OrdinalIgnoreCase));
            if (withoutTheirs.Count > 1)
            {
                ambiguous = true;
                return -1;
            }

            if (withoutTheirs.Count == 1)
            {
                return withoutTheirs[0];
            }

            if (prefix.Success)
            {
                List<int> both = IndexesWhere(bare, c => string.Equals(c, strippedAnswer, StringComparison.OrdinalIgnoreCase));
                if (both.Count > 1)
                {
                    ambiguous = true;
                    return -1;
                }

                if (both.Count == 1)
                {
                    // The same beginning on both sides ("D. Gray-man" for the choice "D.Gray-man") is part
                    // of the text. Otherwise the letter of the line must be that of the choice's place.
                    bool sameBeginning = OwnLetterOf(written[both[0]]) == letter;
                    if (!sameBeginning && letter != both[0])
                    {
                        disagree = true;
                        return -1;
                    }

                    return both[0];
                }
            }

            return -1;
        }

        private static List<int> IndexesWhere(IList<string> items, Func<string, bool> predicate)
        {
            var result = new List<int>();
            for (int i = 0; i < items.Count; i++)
            {
                if (predicate(items[i]))
                {
                    result.Add(i);
                }
            }

            return result;
        }

        private static bool IsWholeNumber(string line)
        {
            return line.Length > 0 && line.Length <= 9 && line.All(c => c >= '0' && c <= '9');
        }

        private static string NormalizeForMatch(string value)
        {
            return WhitespaceRun.Replace(value ?? string.Empty, " ").Trim();
        }

        /// <summary>
        /// True when two questions are the same question for the audience: the same question text and
        /// the same four answer choices. Texts are compared without the blanks around them, with every
        /// run of blanks taken as one and without regard to capitals. The question text is compared as
        /// one line (<see cref="Question.FullText"/>), so the same words broken into lines at other
        /// places are the same text; the four choices may stand in another order. The topic, the correct
        /// answer and the file are not looked at. False when either question is null.
        /// </summary>
        public static bool SameForTheAudience(Question first, Question second)
        {
            if (first == null || second == null)
            {
                return false;
            }

            if (ReferenceEquals(first, second))
            {
                return true;
            }

            Func<string, string> plain = text => NormalizeForMatch(text).ToUpperInvariant();
            if (!string.Equals(plain(first.FullText), plain(second.FullText), StringComparison.Ordinal))
            {
                return false;
            }

            List<string> mine = first.Choices.Select(plain).OrderBy(c => c, StringComparer.Ordinal).ToList();
            List<string> theirs = second.Choices.Select(plain).OrderBy(c => c, StringComparer.Ordinal).ToList();
            return mine.SequenceEqual(theirs, StringComparer.Ordinal);
        }

        /// <summary>What one of the nine lines holds, as the messages name it: "the topic", "choice A".</summary>
        private static string LineName(int index)
        {
            return index == 0 ? "the topic"
                : index <= 3 ? "the question"
                : index <= 7 ? "choice " + (char)('A' + index - 4)
                : "the correct answer";
        }

        /// <summary>Removes invisible characters and surrounding white space from one line of a file.</summary>
        private static string CleanLine(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(line.Length);
            foreach (char ch in line)
            {
                if (ch == '\uFEFF' || ch == '\u200B' || ch == '\u200E' || ch == '\u200F' || ch == '\0')
                {
                    continue;
                }

                builder.Append(char.IsControl(ch) ? ' ' : ch);
            }

            return builder.ToString().Trim();
        }
    }

    /// <summary>What to do with a batch of files the host chose for import.</summary>
    public sealed class ImportPlan
    {
        internal ImportPlan(
            IList<QuestionFileResult> slots, IList<string> skipped, string note, bool completeSet, bool countedFromZero, IList<bool> takenOneHigher,
            IList<string> takenByNumber, string takenByNumberNote)
        {
            Slots = new ReadOnlyCollection<QuestionFileResult>(slots);
            Skipped = new ReadOnlyCollection<string>(skipped);
            Note = note ?? string.Empty;
            TakenByNumber = new ReadOnlyCollection<string>(takenByNumber);
            TakenByNumberNote = takenByNumberNote ?? string.Empty;
            CompleteSet = completeSet;
            CountedFromZero = countedFromZero;
            TakenOneHigher = new ReadOnlyCollection<bool>(takenOneHigher);
        }

        /// <summary>
        /// One entry per question, in question order: the file that was read for that question, or null
        /// when the batch has no file for it. Whatever such a question held before stays - unless the
        /// batch is a complete set (<see cref="CompleteSet"/>), which leaves the question without a file.
        /// </summary>
        public IReadOnlyList<QuestionFileResult> Slots { get; }

        /// <summary>
        /// True when as many different files as a game has questions were chosen, or more. Such a batch
        /// replaces the whole list: a question it has no file for (two of its files are named for the
        /// same question) must not keep the file of an earlier show.
        /// </summary>
        public bool CompleteSet { get; }

        /// <summary>
        /// True when the numbers in the file names count from 0 and a file was taken for the question
        /// one higher because of it (see <see cref="TakenOneHigher"/>). A later batch for the same list is
        /// read the same way (see <see cref="QuestionImport.Plan"/>). False when no file of the batch was
        /// taken that way: every numbered file was only read again where the list already had it, or
        /// was left out for one that was.
        /// </summary>
        public bool CountedFromZero { get; }

        /// <summary>
        /// One entry per question: true where the file of <see cref="Slots"/> was taken for the question
        /// one higher than the number in its name. While the list holds such a file it counts from 0;
        /// once the last of them has been replaced or removed, it does not any more.
        /// </summary>
        public IReadOnlyList<bool> TakenOneHigher { get; }

        /// <summary>
        /// Chosen files that were not used, in the order in which <see cref="Note"/> speaks of them:
        /// first those that were left out for another file of their question, question by question,
        /// then the others as the remark gives them.
        /// </summary>
        public IReadOnlyList<string> Skipped { get; }

        /// <summary>A remark for the host in plain words (why files were left out), or an empty string.</summary>
        public string Note { get; }

        /// <summary>
        /// The chosen files that were given their question by nothing but a number in their names
        /// that stands neither at the start of the name nor behind the word "Question" or "Q"
        /// ("Persona 5.txt" taken for Question 5), in name order. Such a number is as likely part of
        /// a title. Not among them: a file of which another sentence of <see cref="Note"/> says by
        /// which number it went, files whose names count from 0 (the remark says so), a file that
        /// was read again where the list has it, and a file that was left out.
        /// </summary>
        public IReadOnlyList<string> TakenByNumber { get; }

        /// <summary>
        /// The last sentence of <see cref="Note"/>, which says of the files in
        /// <see cref="TakenByNumber"/> that they were taken because of the numbers in their names; an
        /// empty string when there are none.
        /// </summary>
        public string TakenByNumberNote { get; }
    }

    /// <summary>Helpers for importing a whole set of question files at once.</summary>
    public static class QuestionImport
    {
        private static readonly Regex DigitRun = new Regex(@"\d+", RegexOptions.CultureInvariant);

        // "Question 12", "Q7", "question_05", "Question no. 3", "Questions 4", "Question (7)" (the name
        // File Explorer gives when several files are renamed at once), "Q[7]": the number that follows
        // the word, also behind an opening bracket or a dash.
        private static readonly Regex NumberAfterTheWord = new Regex(
            @"(?<![A-Za-z])q(?:uestion(?<plural>s)?)?(?:\s*(?:no\.?|nr\.?|number|#))?[\s._\-#(\[\uFF08\u3010\u2013\u2014]*(?<digits>\d+)",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        // "05 - Top 10 anime", "(3) Naruto": the number the name begins with. Behind a date only one that is
        // not a part of a word ("2026-05-01 03 Persona 5"): in "2026-05-01 11eyes 7" the title begins there.
        private static readonly Regex NumberInFront = new Regex(
            @"^(?:[^\p{L}\p{Nd}\uDBFF]*(?<digits>\d+)|[^\p{L}\p{Nd}]*(?<digits>\d+)(?![\p{L}\p{Nd}]))",
            RegexOptions.CultureInvariant);

        // "2026-05-01", "2026.05.01", "2026_05_01", "01-05-2026", "2026-5-1": a date with the year in four digits.
        private static readonly Regex DateInAName = new Regex(
            @"(?<!\d)(?:\d{4}(?<sign>[-._])\d\d?\k<sign>\d\d?|\d\d?(?<sign>[-._])\d\d?\k<sign>\d{4})(?!\d)",
            RegexOptions.CultureInvariant);

        // What is read in the place of a date: a sign of no script that counts as a word (as a picture
        // does), so that files with a date are numbered alike by it, but not as a letter: "2026-05-01
        // 03 Persona 5" begins with its 3.
        private const string DateMark = " \uDBFF\uDFFD ";

        // The end of a name that says which version of a file it is, and not which question: "v2",
        // "ver. 2", "version 2", "rev 2", "- Copy", "- Copy (2)", "new", "(old)", "final", "fixed", "backup".
        private static readonly Regex VersionEnding = new Regex(
            @"[\s._\-(\[]*(?<!\p{L})(?:(?:v|ver|version|rev)[\s._]*(?<number>\d+)|copy(?:\s*\((?<number>\d+)\))?|new|old|final|fixed|backup)[)\]]?\z",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.RightToLeft);

        // "Quiz 05 (1)": what a browser or File Explorer puts behind the name of a second file - and
        // File Explorer also behind each of several files that are renamed at once.
        private static readonly Regex BracketEnding = new Regex(@"\s*\(\d+\)\z", RegexOptions.CultureInvariant | RegexOptions.RightToLeft);

        /// <summary>Where in a file name a question number is looked for, most telling first.</summary>
        private enum NumberPlace
        {
            AfterTheWord,
            InFront,
            Last,
            First
        }

        /// <summary>
        /// Reads a batch of chosen files and decides which question each one is for.
        /// <para>
        /// A file whose name carries a question number from 1 to <paramref name="questionCount"/> goes to
        /// that question, so a few files can be replaced without touching the others. A number after the
        /// word "Question" or "Q" ("Question 3 v2.txt") always counts. For the files that have none, the
        /// number is looked for at the start of the name ("05 - Top 10 anime.txt"), then as the last and
        /// as the first number in the name; of these three readings the one that gives the most of those
        /// files a number of their own is used for all of them (see <see cref="QuestionNumbers(IList{string}, int)"/>),
        /// except that a file which is numbered at the start keeps that number when at least half of
        /// those files are numbered at the start and no two with the same number; where that is not so
        /// and such a file goes to another question by a later number of its name, the remark names it.
        /// A number that is part of a title ("Persona 5", "7 Seeds") gives way to the file of a set
        /// that is named for the same question, where the names show which of the two is the title;
        /// it then takes a question that is left, and the remark says so. It gives way to a usable file
        /// only, and a second version of a chosen file ("01. Naruto v2" beside "1. Naruto") is a second
        /// file for its question. The day and month of a date with a year in four digits
        /// ("2026-05-01") are no question numbers, unless the files are numbered by nothing but their
        /// dates (see <see cref="WithoutDates"/>), nor is the number of an ending that says which version
        /// of a file it is, where another number remains ("Quiz 05 v2", "Quiz 05 - Copy (2)"; for "Quiz 05
        /// (1)" see <see cref="WithoutEndings"/>).
        /// Two files named for the same question: the usable one with the plainer name is used and the
        /// other is left out. Names that count from 0 ("Question 00" to "Question 14") are taken one
        /// higher, and the remark says so; when <paramref name="listCountsFromZero"/> says the list was
        /// filled from such names, a later batch of a few files is read the same way - unless one of its
        /// numbers is that of the last question (a 15), which such names do not have: that batch is
        /// read from 1. Whether names
        /// count from 0 is read from the files with the word when there are such files, and otherwise
        /// from files that are numbered alike: the bare 0 or 15 of a title ("Jujutsu Kaisen 0",
        /// "Top 15 anime") says nothing about a set next to it ("01 - Naruto", "Anime Quiz 01").
        /// </para>
        /// <para>
        /// A file that the list already holds (<paramref name="listed"/>) is read again where it is,
        /// whatever its name says - unless a complete set is chosen - and takes no question from a new
        /// file by its name, unless it stands at that very question. A file the list holds for more
        /// than one question is read again for the first of them that no new file of the batch is
        /// named for.
        /// </para>
        /// <para>
        /// Files without a number take the questions that are still free, in name order from the first
        /// one. A complete set (as many files as questions, or more) replaces whatever the list held
        /// (<see cref="ImportPlan.CompleteSet"/>); fewer files only go where <paramref name="taken"/>
        /// says there is no usable file yet. More such files than free questions: if leaving out the ones
        /// that are not usable question files makes it fit, as many of those as need be are left out
        /// (the earlier version of the game needed a separate topic file); otherwise the first in name
        /// order are used.
        /// <see cref="ImportPlan.Note"/> says what was left out and why. It also says, always, which
        /// files were taken for a question because of nothing but a number in their names that stands
        /// neither at the start nor behind the word "Question" or "Q" (<see cref="ImportPlan.TakenByNumber"/>).
        /// </para>
        /// </summary>
        /// <param name="paths">The files the host chose.</param>
        /// <param name="questionCount">Number of questions in a game.</param>
        /// <param name="load">Reads one file; null uses <see cref="QuestionFile.Load"/>.</param>
        /// <param name="taken">For each question, whether the list already holds a usable file for it;
        /// null when the list is empty.</param>
        /// <param name="listed">For each question, the path of the file the list holds for it (null or
        /// blank for none); null when the list is empty.</param>
        /// <param name="listCountsFromZero">True when the files in the list were taken one higher than
        /// the numbers in their names, because those count from 0.</param>
        public static ImportPlan Plan(
            IEnumerable<string> paths,
            int questionCount = 15,
            Func<string, QuestionFileResult> load = null,
            IList<bool> taken = null,
            IList<string> listed = null,
            bool listCountsFromZero = false)
        {
            if (paths == null)
            {
                throw new ArgumentNullException(nameof(paths));
            }

            if (load == null)
            {
                load = QuestionFile.Load;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Ordered first and the doubles dropped then: of two spellings of one path (they differ
            // in capitals) the same one stays whatever the order they were handed over in.
            IList<string> chosen = OrderForImport(paths).Where(p => seen.Add(p)).ToList();
            List<QuestionFileResult> results = chosen.Select(load).ToList();
            bool completeSet = chosen.Count >= questionCount;

            // The rows in which the list already holds each file; none for a new file, nor where a
            // complete set replaces the list.
            List<int>[] rows = chosen
                .Select(path => completeSet || listed == null ? new List<int>() : RowsOf(path, listed, questionCount))
                .ToArray();
            NameReading reading = ReadNames(
                chosen.Select(SafeFileName).ToList(), questionCount, !completeSet && listCountsFromZero, rows);
            int?[] numbers = reading.Numbers;
            bool[] setAside = reading.SetAside;
            bool[] notCounted = reading.NotCounted;
            bool[] readElsewhere = reading.ReadElsewhere;
            WhyNotCounted?[] numberNotCounted = reading.NumberNotCounted;
            int?[] couldAlsoBe = reading.CouldAlsoBe;
            int?[] otherNumber = reading.OtherNumber;
            bool[] zero = reading.Zero;
            // Names that count from 0 carry the numbers 0 to 14: "Top 15 anime" has none of those.
            string range = reading.RangeFromZero ? "from 0 to " + (questionCount - 1) : "from 1 to " + questionCount;

            IDictionary<string, string> shown = ShownNames(chosen);
            Func<IEnumerable<int>, string> list = files => NameList(files.Select(i => shown[chosen[i]]));

            // A file gives way only to a usable one: where no file that is named for the question can be
            // used ("07 - Haikyu" is broken), the usable file that gave way ("07_Haikyu fixed") is
            // named for it as well, and is used below.
            // (A usable file that is only read again at another question is of no help to this one.)
            var usable = new HashSet<int>(
                Enumerable.Range(0, chosen.Count)
                    .Where(i => numbers[i].HasValue && results[i].IsValid && (rows[i].Count == 0 || rows[i].Contains(numbers[i].Value - 1)))
                    .Select(i => numbers[i].Value));
            for (int i = 0; i < chosen.Count; i++)
            {
                int? question = reading.GaveWayFor[i];
                if (question.HasValue && results[i].IsValid && !usable.Contains(question.Value))
                {
                    numbers[i] = question;
                }
            }

            // A file the list already holds is read again where it is: the host corrected it and wants
            // it looked at once more. Going by its name could put it with another question as well (a
            // file that was put in its place with Browse..., a list that counts from 0).
            var inPlace = new bool[chosen.Count];
            if (!completeSet && listed != null)
            {
                for (int i = 0; i < chosen.Count; i++)
                {
                    inPlace[i] = rows[i].Count > 0;
                }

                // The questions the new files of the batch are named for. A file that stands in several
                // rows is read again for the first of them that none of those takes: put with a row a
                // new file is named for, it could lose that row and would then be read for no row at
                // all, while the others went on showing what it held before.
                var wanted = new HashSet<int>();
                for (int i = 0; i < chosen.Count; i++)
                {
                    if (!inPlace[i] && numbers[i].HasValue)
                    {
                        wanted.Add(numbers[i].Value);
                    }
                }

                for (int i = 0; i < chosen.Count; i++)
                {
                    if (inPlace[i])
                    {
                        int row = rows[i][0];
                        foreach (int candidate in rows[i])
                        {
                            if (!wanted.Contains(candidate + 1))
                            {
                                row = candidate;
                                break;
                            }
                        }

                        numbers[i] = row + 1;
                        setAside[i] = false;
                        notCounted[i] = false;
                        readElsewhere[i] = false;
                        couldAlsoBe[i] = null;
                        otherNumber[i] = null;
                        reading.SharedWord[i] = null;
                        zero[i] = false;
                    }
                }
            }

            var slots = new QuestionFileResult[questionCount];
            var oneHigher = new bool[questionCount];
            var skipped = new List<string>();
            var remarks = new List<string>();
            if (chosen.Count > questionCount)
            {
                remarks.Add(chosen.Count + " files were chosen but a game has " + questionCount + " questions.");
            }

            int beforeTheZero = remarks.Count;

            // Files that are named for a question go to that question.
            bool anyNamed = false;
            var several = new List<string>();
            var severalFor = new List<int>();
            var severalLost = new List<int>();
            bool severalInPlace = false;
            for (int number = 1; number <= questionCount; number++)
            {
                var named = new List<int>();
                for (int i = 0; i < chosen.Count; i++)
                {
                    if (numbers[i] == number)
                    {
                        named.Add(i);
                    }
                }

                if (named.Count == 0)
                {
                    continue;
                }

                anyNamed = true;
                int winner = named
                    .OrderBy(i => results[i].IsValid ? 0 : 1)
                    .ThenBy(i => SafeFileName(chosen[i]).Length)
                    .ThenBy(i => i)
                    .First();
                slots[number - 1] = results[winner];
                oneHigher[number - 1] = reading.FromZero && !inPlace[winner];
                if (named.Count > 1)
                {
                    List<int> others = named.Where(i => i != winner).ToList();
                    skipped.AddRange(others.Select(i => chosen[i]));
                    severalFor.Add(number);
                    severalLost.Add(others.Count);
                    severalInPlace |= severalFor.Count > QuestionsInARemark && named.Any(i => inPlace[i]);
                    several.Add(
                        named.Count + " of the chosen files are "
                        + (named.Any(i => inPlace[i]) ? "for Question " : "named for Question ") + number + ": "
                        + shown[chosen[winner]] + " was used and " + list(others)
                        + (others.Count == 1 ? " was" : " were") + " left out.");
                }
            }

            // A whole set chosen twice would be fifteen such sentences.
            int spelled = several.Count > QuestionsInARemark + 1 ? QuestionsInARemark : several.Count;
            remarks.AddRange(several.Take(spelled));
            if (spelled < several.Count)
            {
                remarks.Add(
                    "Several of the chosen files are also " + (severalInPlace ? "for " : "named for ")
                    + QuestionList(severalFor.Skip(spelled).ToList()) + ": one was used for each, and "
                    + severalLost.Skip(spelled).Sum() + " files were left out.");
            }

            // Counted from 0 only when a question got its file that way: files that were read again
            // where the list has them were not counted at all.
            // (Where such a file was left out for one that the list has, it was only read one higher.)
            bool countedFromZero = oneHigher.Any(higher => higher);
            if (reading.FromZero && Enumerable.Range(0, chosen.Count).Any(i => numbers[i].HasValue && !inPlace[i]))
            {
                bool someInPlace = inPlace.Any(there => there);
                int numbered = Enumerable.Range(0, chosen.Count).Count(i => numbers[i].HasValue && !inPlace[i]);
                bool one = numbered == 1;
                string which = !someInPlace && chosen.Count == 1 ? "this file was"
                    : "the numbered file" + (one ? string.Empty : "s")
                      + (someInPlace ? (one ? " that is" : " that are") + " new in the list" : string.Empty)
                      + (one ? " was" : " were");
                remarks.Insert(
                    beforeTheZero,
                    (reading.Carried ? "The files in the list are numbered from 0, so " : "The numbers in the file names start at 0, so ")
                    + which + (reading.Carried ? " again" : string.Empty)
                    + (countedFromZero ? " taken for" : " read as") + " the question one higher than the number in the name.");
            }

            // The others take the questions that are still free, first to last.
            List<int> unnamed = Enumerable.Range(0, chosen.Count).Where(i => !numbers[i].HasValue).ToList();
            var free = new List<int>();
            for (int s = 0; s < questionCount; s++)
            {
                bool held = !completeSet && taken != null && s < taken.Count && taken[s];
                if (slots[s] == null && !held)
                {
                    free.Add(s);
                }
            }

            List<int> placed;
            if (unnamed.Count <= free.Count)
            {
                placed = unnamed;
            }
            else if (unnamed.Count(i => results[i].IsValid) <= free.Count)
            {
                // Every usable file has a place; the first of the others take what is left.
                int room = free.Count - unnamed.Count(i => results[i].IsValid);
                List<int> spare = unnamed.Where(i => !results[i].IsValid).Take(room).ToList();
                placed = unnamed.Where(i => results[i].IsValid || spare.Contains(i)).ToList();
            }
            else
            {
                placed = unnamed.Take(free.Count).ToList();
            }

            for (int k = 0; k < placed.Count; k++)
            {
                slots[free[k]] = results[placed[k]];
            }

            // The files a remark below speaks of as having "no question number" although their
            // names carry a number, not in front, that was only not taken for one.
            var untaken = new List<int>();
            var zeros = new List<int>();
            if (anyNamed && placed.Count > 0)
            {
                zeros.AddRange(placed.Where(i => zero[i]));
                List<int> places = Enumerable.Range(0, placed.Count).Select(k => free[k] + 1).ToList();
                // A number that was not taken for a question number (see ReadNames) is not "no number".
                bool aside = placed.Any(i => setAside[i]);
                bool uncounted = !aside && placed.Any(i => notCounted[i] || numberNotCounted[i].HasValue);
                untaken.AddRange(placed.Where(i => numberNotCounted[i].HasValue));
                remarks.Add(
                    list(placed)
                    + (placed.Count == 1
                        ? " has no question number " + (aside ? "of its own" : uncounted ? "that counts" : range) + " in its name and was put at the first free place: "
                        : " have no question number " + (aside ? "of their own" : uncounted ? "that counts" : range) + " in their names and were put at the first free places: ")
                    + QuestionList(places) + ".");
            }
            else if (placed.Count > 0 && chosen.Count > 1)
            {
                // The host sees nowhere else why the files stand in this order.
                bool uncounted = placed.Concat(unnamed).Any(i => notCounted[i] || numberNotCounted[i].HasValue);
                bool digits = chosen.Any(path => DigitRun.IsMatch(SafeFileName(path)));
                remarks.Add(
                    "None of the chosen files has a question number " + (uncounted ? "that counts " : digits ? range + " " : string.Empty)
                    + "in its name, so they were taken in the order of their names.");
            }

            List<int> left = unnamed.Where(i => !placed.Contains(i)).ToList();
            if (left.Count > 0)
            {
                // ImportPlan.Skipped gives the files in the order in which the remark speaks of them:
                // the import page tells from it which sentence a file belongs to.
                List<int> spoken = left;
                if (completeSet && left.All(i => !results[i].IsValid) && placed.All(i => results[i].IsValid))
                {
                    // The earlier version of the game had a text file with the topics next to the questions.
                    bool perhapsTopics = left.Any(i =>
                        chosen[i].EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                        && !results[i].Problems.Contains(QuestionFileProblem.NotPlainText));
                    remarks.Add(
                        (left.Count == 1 ? "1 file was" : left.Count + " files were") + " left out because "
                        + (left.Count == 1 ? "it is not a question file" : "they are not question files")
                        + ": " + list(left) + "."
                        + (perhapsTopics
                            ? " (A separate topic file is no longer needed: the topic is line 1 of each question file.)"
                            : string.Empty));
                }
                else if (completeSet && !anyNamed)
                {
                    remarks.Add((left.Count == 1 ? "1 was" : left.Count + " were") + " left out: " + list(left) + ".");
                }
                else if (completeSet)
                {
                    // Every question has its file: say why these are not among them.
                    List<int> gaveWay = left.Where(i => setAside[i]).ToList();
                    List<IGrouping<int, int>> questions = gaveWay.GroupBy(i => reading.GaveWayFor[i].Value).OrderBy(q => q.Key).ToList();
                    if (questions.Count > QuestionsInARemark)
                    {
                        remarks.Add(list(gaveWay) + " were left out: other chosen files are named for the questions whose numbers they carry.");
                    }
                    else
                    {
                        remarks.AddRange(questions.Select(q =>
                            list(q) + (q.Count() == 1 ? " was" : " were") + " left out: another of the chosen files is named for Question " + q.Key + "."));
                    }

                    List<int> without = left.Where(i => !setAside[i]).ToList();
                    spoken = (questions.Count > QuestionsInARemark ? gaveWay : questions.SelectMany(q => q)).Concat(without).ToList();
                    if (without.Count > 0)
                    {
                        bool uncounted = without.Any(i => notCounted[i] || numberNotCounted[i].HasValue);
                        untaken.AddRange(without.Where(i => numberNotCounted[i].HasValue));
                        zeros.AddRange(without.Where(i => zero[i]));
                        remarks.Add(
                            list(without) + (without.Count == 1 ? " was left out: its name has" : " were left out: their names have")
                            + " no question number " + (uncounted ? "that counts" : range) + ".");
                    }
                }
                else
                {
                    bool aside = left.Any(i => setAside[i]);
                    bool uncounted = !aside && left.Any(i => notCounted[i] || numberNotCounted[i].HasValue);
                    untaken.AddRange(left.Where(i => numberNotCounted[i].HasValue));
                    zeros.AddRange(left.Where(i => zero[i]));
                    remarks.Add(
                        list(left) + (left.Count == 1 ? " was" : " were") + " not imported: "
                        + (left.Count == 1 ? "its name has" : "their names have")
                        + " no question number "
                        + (aside ? (left.Count == 1 ? "of its own" : "of their own") : uncounted ? "that counts" : range)
                        + " and no question was free. Use a question's Browse..."
                        + " button to replace its file, or Clear All to start a new list.");
                }

                skipped.AddRange(spoken.Select(i => chosen[i]));
            }

            // A number at the start of a name looks like a question number: say so when it was not
            // taken for one, or the host finds "03 - Bleach" with another question and no word of it.
            foreach (IGrouping<WhyNotInFront, int> passedOver in unnamed.Where(i => notCounted[i]).GroupBy(i => reading.FrontReason[i]).OrderBy(g => g.Key))
            {
                bool one = passedOver.Count() == 1;
                remarks.Add(
                    list(passedOver)
                    + (one ? " begins with a number that was" : " begin with numbers that were")
                    + " not taken for " + (one ? "a question number" : "question numbers")
                    + ": " + ReasonInFront(passedOver.ToList(), reading) + ".");
            }

            // A number elsewhere in a name is as likely part of a title ("Persona 5"), and where
            // a whole batch goes by the order of its names nothing is said of it. But where a remark
            // above says of such a file that it has no question number, this one adds that the
            // number was not taken for one, and why.
            foreach (IGrouping<WhyNotCounted, int> why in untaken.GroupBy(i => numberNotCounted[i].Value).OrderBy(g => g.Key))
            {
                List<IGrouping<long, int>> same = why.GroupBy(i => reading.SameNumber[i]).OrderBy(g => g.Key).ToList();
                if (why.Key == WhyNotCounted.Same && same.Count <= QuestionsInARemark)
                {
                    remarks.AddRange(same.Select(files =>
                        list(files)
                        + (files.Count() == 1 ? " has the same number in its name as another chosen file, " : " have the same number in their names, ")
                        + files.Key + ", so it was not taken for a question number."));
                }
                else
                {
                    remarks.Add(list(why) + NotTaken(why.Key, why.Count() == 1));
                }
            }

            // A 0 is a question number only where the names count from 0: where a remark above says
            // of such a file that it has no question number, this one says what became of its 0.
            if (zeros.Count > 0)
            {
                remarks.Add(
                    list(zeros)
                    + (zeros.Count == 1 ? " carries" : " carry")
                    + " the number 0, which no question has: the names were not read as counting from 0.");
            }

            // ... and when a file went to another question than the number it begins with says:
            // "4 - Final Fantasy 7" with Question 7, because most of the files chosen with it are
            // not numbered in front and were read by the last number of their names - or because
            // more than one file begins with the same number ("03 - Top 10 anime" beside
            // "3-gatsu no Lion"), which takes the force from the numbers in front as well.
            // (A file that was left out was read as one for a question, but not taken for it.)
            var lost = new HashSet<string>(skipped, StringComparer.Ordinal);
            List<int> placedByNumber = Enumerable.Range(0, chosen.Count).Where(i => numbers[i].HasValue).OrderBy(i => lost.Contains(chosen[i])).ToList();
            Func<int, string> forQuestion = i => (lost.Contains(chosen[i]) ? " was read as Question " : " was taken for Question ") + numbers[i].Value;
            Func<int, string> notFor = i => lost.Contains(chosen[i]) ? ", and not as Question " : ", and not for Question ";
            Func<int, string> went = i => lost.Contains(chosen[i]) ? " were read" : " were taken";
            foreach (var elsewhere in placedByNumber.Where(i => readElsewhere[i])
                .GroupBy(i => new { Reason = reading.FrontReason[i], Lost = lost.Contains(chosen[i]) }).OrderBy(g => g.Key.Reason))
            {
                int first = elsewhere.First();
                remarks.Add(
                    list(elsewhere)
                    + (elsewhere.Count() == 1
                        ? " begins with a number that was not taken for its question number: it" + forQuestion(first) + " by another number in its name"
                        : " begin with numbers that were not taken for their question numbers: they" + went(first) + " by other numbers in their names")
                    + ", because " + ReasonInFront(elsewhere.ToList(), reading) + ".");
            }

            // The other way round: a file was taken for the number it begins with although a later
            // number of its name names another question, and the batch does not show which is
            // meant ("7 Seeds 01" chosen with "Naruto 02" - or "4 - Final Fantasy 7" chosen with
            // "Persona 5").
            foreach (IGrouping<bool, int> byStart in placedByNumber.Where(i => couldAlsoBe[i].HasValue && !reading.NotAsSeen[i])
                .GroupBy(i => lost.Contains(chosen[i])))
            {
                int first = byStart.First();
                remarks.Add(
                    list(byStart)
                    + (byStart.Count() == 1
                        ? forQuestion(first) + " by the number it begins with" + notFor(first) + couldAlsoBe[first].Value + " by the later number in its name."
                        : went(first) + " by the numbers they begin with, and not by the later numbers in their names."));
            }

            // ... and a file that does not begin with its number, but carries two that a question
            // could have: "Final Fantasy 7 05" chosen alone.
            foreach (IGrouping<bool, int> byOne in placedByNumber.Where(i => otherNumber[i].HasValue && !reading.NotAsSeen[i])
                .GroupBy(i => lost.Contains(chosen[i])))
            {
                int first = byOne.First();
                string by = reading.ByLast ? "last" : "first";
                string notBy = reading.ByLast ? "first" : "last";
                remarks.Add(
                    list(byOne)
                    + (byOne.Count() == 1
                        ? forQuestion(first) + " by the " + by + " number in its name" + notFor(first) + otherNumber[first].Value + " by the " + notBy + "."
                        : went(first) + " by the " + by + " numbers in their names, and not by the " + notBy + "."));
            }

            // ... and such files whose names have a date or an ending as well: "first" and "last" would
            // not be true of what the host sees ("Final Fantasy 7 05 2026-06-01").
            foreach (IGrouping<bool, int> byAny in placedByNumber
                .Where(i => (otherNumber[i].HasValue || couldAlsoBe[i].HasValue) && reading.NotAsSeen[i]).GroupBy(i => lost.Contains(chosen[i])))
            {
                int first = byAny.First();
                remarks.Add(
                    list(byAny)
                    + (byAny.Count() == 1
                        ? forQuestion(first) + " by one number in its name" + notFor(first) + (otherNumber[first] ?? couldAlsoBe[first]).Value + " by another."
                        : went(first) + " by one of the numbers in their names each, and not by another that a question could have."));
            }

            // Files "Question 5 take 1" to "Question 5 take 3" can be three questions or three versions
            // of one, and nothing in the batch says which.
            foreach (IGrouping<int, int> word in placedByNumber.Where(i => reading.SharedWord[i].HasValue && reading.SharedWord[i] != numbers[i])
                .GroupBy(i => reading.SharedWord[i].Value).OrderBy(g => g.Key))
            {
                bool one = word.Count() == 1;
                remarks.Add(
                    list(word) + (one ? " was read by another number in its name" : " were read by other numbers in their names")
                    + ", and not as Question " + word.Key + ": " + reading.SharedBy[word.First()]
                    + " of the chosen files have the same number behind \"Question\" or \"Q\".");
            }

            if (completeSet)
            {
                // A complete set replaces the list, so a question it has no file for is left without one
                // (and not with the file of the show before).
                List<int> without = Enumerable.Range(1, questionCount).Where(n => slots[n - 1] == null).ToList();
                if (without.Count > 0)
                {
                    remarks.Add(
                        "No chosen file is for " + QuestionList(without)
                        + (without.Count == 1 ? ", which has no file now." : ", which have no file now."));
                }
            }

            // A number elsewhere in a name is as likely part of a title: "Persona 5" chosen alone is
            // taken for Question 5. Where a file was given its question by nothing but such a number -
            // one that the name neither begins with nor has behind the word "Question" or "Q" - the
            // host is always told, in the last sentence of the remark. Not once more where a sentence
            // above says by which number the file went, or that the names count from 0; and a file
            // that was read again where the list has it, or was left out, got no question by its name.
            List<int> byNumber = placedByNumber.Where(i =>
                !reading.FromZero && !inPlace[i] && !lost.Contains(chosen[i]) && !reading.HasWord[i]
                && !readElsewhere[i] && !couldAlsoBe[i].HasValue && !otherNumber[i].HasValue
                && !(reading.SharedWord[i].HasValue && reading.SharedWord[i] != numbers[i])
                && TakenByABareNumber(SafeFileName(chosen[i]), numbers[i].Value)).ToList();
            string byNumberNote = byNumber.Count == 0 ? string.Empty
                : list(byNumber)
                  + (byNumber.Count == 1
                      ? " was taken for Question " + numbers[byNumber[0]].Value + " because of the number in its name."
                      : " were each taken for the question whose number is in its name.");
            if (byNumberNote.Length > 0)
            {
                remarks.Add(byNumberNote);
            }

            return new ImportPlan(
                slots, skipped, string.Join(" ", remarks), completeSet, countedFromZero, oneHigher,
                byNumber.Select(i => chosen[i]).ToList(), byNumberNote);
        }

        /// <summary>
        /// Whether the number of that question stands in a name, and the name does not begin with it:
        /// "Persona 5" and "Anime Quiz 05" for Question 5, not "05 - Naruto" or "(5) Naruto".
        /// </summary>
        private static bool TakenByABareNumber(string name, int question)
        {
            return WrittenNumber(name, NumberPlace.InFront) != question
                   && DigitRun.Matches(name ?? string.Empty).Cast<Match>().Any(d => ValueOf(d) == question);
        }

        /// <summary>Most questions of which a remark says one by one what became of the files that share a number.</summary>
        private const int QuestionsInARemark = 3;

        /// <summary>Why the numbers that some files begin with were not taken for their question numbers.</summary>
        private static string ReasonInFront(IList<int> files, NameReading reading)
        {
            bool one = files.Count == 1;
            List<long> front = files.Select(i => reading.FrontNumber[i]).Distinct().ToList();
            switch (reading.FrontReason[files[0]])
            {
                case WhyNotInFront.Named:
                    return front.Count == 1
                        ? "another of the chosen files is named for Question " + front[0]
                        : "other chosen files are named for those questions";
                case WhyNotInFront.Shared:
                    return "more than one of the chosen files begins with " + (front.Count == 1 ? front[0].ToString(CultureInfo.InvariantCulture) : "the same number");
                default:
                    return "too few of the files chosen with " + (one ? "it" : "them") + " begin with a number of their own";
            }
        }

        /// <summary>The end of the sentence on files whose names carry a number that was not taken: what was not done, and why.</summary>
        private static string NotTaken(WhyNotCounted why, bool one)
        {
            string with = one ? "it" : "them";
            string reason;
            switch (why)
            {
                case WhyNotCounted.Date:
                    return one
                        ? " has a date in its name: its day and month are not taken for question numbers."
                        : " have dates in their names: their days and months are not taken for question numbers.";
                case WhyNotCounted.Same:
                    reason = "other chosen files have the same numbers";
                    break;
                case WhyNotCounted.TooFew:
                    reason = "too few of the files chosen with " + with + " carry a number of their own";
                    break;
                case WhyNotCounted.InBetween:
                    reason = one ? "it is neither the first nor the last number in the name" : "they are neither the first nor the last numbers in the names";
                    break;
                case WhyNotCounted.Version:
                    reason = one ? "it says which version or copy of a file this is" : "they say which version or copy of a file each is";
                    break;
                case WhyNotCounted.BehindTheWord:
                    reason = "several of the chosen files have the same number behind \"Question\" or \"Q\"";
                    break;
                default:
                    reason = "the files chosen with " + with + " are not numbered in the same way";
                    break;
            }

            return (one ? " has a number in its name that was not taken for a question number: " : " have numbers in their names that were not taken for question numbers: ")
                   + reason + ".";
        }

        /// <summary>
        /// The questions (counted from 0) for which the list holds this very file, first to last; empty
        /// when it holds it for none. A file can stand in two rows or more (the page warns about it):
        /// it is read again for one of them and never put with another question by its name; the
        /// page shows what was read in its other rows as well.
        /// </summary>
        private static List<int> RowsOf(string path, IList<string> listed, int questionCount)
        {
            var rows = new List<int>();
            string key = FullPathOf(path);
            for (int row = 0; row < listed.Count && row < questionCount; row++)
            {
                if (!string.IsNullOrWhiteSpace(listed[row])
                    && string.Equals(FullPathOf(listed[row]), key, StringComparison.OrdinalIgnoreCase))
                {
                    rows.Add(row);
                }
            }

            return rows;
        }

        private static string FullPathOf(string path)
        {
            try
            {
                return Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException
                                       || ex is IOException || ex is System.Security.SecurityException)
            {
                return path;
            }
        }

        /// <summary>
        /// Puts chosen files in name order the way File Explorer does, so "Q2" comes before "Q10". Files
        /// with the same name in different folders are ordered by their full paths.
        /// </summary>
        public static IList<string> OrderForImport(IEnumerable<string> paths)
        {
            if (paths == null)
            {
                throw new ArgumentNullException(nameof(paths));
            }

            List<string> list = paths.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            list.Sort((a, b) =>
            {
                int byName = NaturalStringComparer.Instance.Compare(FileNameOf(a), FileNameOf(b));
                return byName != 0 ? byName : NaturalStringComparer.Instance.Compare(a, b);
            });
            return list;
        }

        /// <summary>
        /// The question each file name stands for (1 to <paramref name="questionCount"/>), or null where
        /// the name carries no usable number.
        /// <para>
        /// A number after the word "Question" or "Q" always counts, file by file ("Question 3 v2" is
        /// Question 3 whatever the other files are called), unless three files or more have the same
        /// number there and others besides that all differ ("Anime Questions 2 - 01" to "- 15"; see
        /// <see cref="WithoutASharedNumber"/>).
        /// The other files are all read in one way: by
        /// the number in front, the last number or the first number of the name - whichever gives the
        /// most of them a number of their own (of the last and the first, where both give as many, the
        /// one by which more files are numbered alike - and the last where the first are the numbers
        /// of a series, "Final Fantasy 7 03" and "Final Fantasy 10 04", or where the files with one
        /// number only show that the batch is numbered at the end). Such a bare number counts only when at least
        /// half of those files (or of the questions, when there are more such files than questions)
        /// carry one, since a single number in a name is as likely part of a title ("Persona 5", "Top
        /// 10 anime", "7 Seeds"); and it never counts when a file with the word, or one that keeps its
        /// number in front, is named for that very question - nor when it has no say in the batch (see
        /// <see cref="Numbered"/>) and a file that has one is named for it. Where the numbers in front count -
        /// at least half of those files begin with one, and no two with the same ("12-00",
        /// "12-03") - a file keeps the number it begins with when the others are read by their
        /// last or first number ("4 - Final Fantasy 7" next to "Persona 5" is Question 4). Where
        /// they do not, a name that begins with a number is read like the others, and
        /// <see cref="QuestionImport.Plan"/> says so in its remark.
        /// </para>
        /// </summary>
        public static int?[] QuestionNumbers(IList<string> names, int questionCount = 15)
        {
            bool countedFromZero;
            return QuestionNumbers(names, questionCount, out countedFromZero);
        }

        /// <summary>
        /// As <see cref="QuestionNumbers(IList{string}, int)"/>, and says whether the names count from 0:
        /// several files are numbered, one of them 0 and none <paramref name="questionCount"/>. Each
        /// number then stands for the question after it ("Question 00" is Question 1). When files with
        /// the word "Question" carry numbers, the 0 and the <paramref name="questionCount"/> are looked
        /// for among those alone (see <see cref="Numbered"/>).
        /// </summary>
        public static int?[] QuestionNumbers(IList<string> names, int questionCount, out bool countedFromZero)
        {
            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            NameReading reading = ReadNames(names, questionCount, false, names.Select(n => new List<int>()).ToArray());
            countedFromZero = reading.FromZero;
            return reading.Numbers;
        }

        /// <summary>Why the number that a name begins with was not taken for its question number.</summary>
        private enum WhyNotInFront
        {
            /// <summary>Too few of the files begin with a number of their own.</summary>
            TooFew,

            /// <summary>Enough do, but more than one of them begins with the same.</summary>
            Shared,

            /// <summary>Another file is named for that question.</summary>
            Named
        }

        /// <summary>Why another number of a name was not taken for its question number.</summary>
        private enum WhyNotCounted
        {
            /// <summary>Fewer than half of the files are numbered at that place of the name.</summary>
            NotAlike,

            /// <summary>Half of them are, and this file has the same number as another one.</summary>
            Same,

            /// <summary>Half of them are, but too few have a number of their own.</summary>
            TooFew,

            /// <summary>It is neither the first nor the last number of the name.</summary>
            InBetween,

            /// <summary>It is that of a version or of a copy.</summary>
            Version,

            /// <summary>It is the day or the month of a date.</summary>
            Date,

            /// <summary>It follows the word "Question", with several files of the batch (see <see cref="WithoutASharedNumber"/>).</summary>
            BehindTheWord
        }

        /// <summary>What the names of a batch of files say.</summary>
        private sealed class NameReading
        {
            /// <summary>The question of each file (1 or more), or null.</summary>
            public int?[] Numbers;

            /// <summary>
            /// True for a file whose bare number was not taken for a question number, because a file
            /// with the word "Question" is named for that question.
            /// </summary>
            public bool[] SetAside;

            /// <summary>
            /// The question whose number a file carries that gave way to another file (see
            /// <see cref="SetAside"/>); null for the others.
            /// </summary>
            public int?[] GaveWayFor;

            /// <summary>
            /// True for a file that got no number although its name begins with one that a question
            /// could have; <see cref="FrontReason"/> says why.
            /// </summary>
            public bool[] NotCounted;

            /// <summary>
            /// True for a file that begins with a number a question could have and was taken for
            /// another question, by a later number of its name; <see cref="FrontReason"/> says why.
            /// </summary>
            public bool[] ReadElsewhere;

            /// <summary>Why the number that a name begins with was not taken (for the two above).</summary>
            public WhyNotInFront[] FrontReason;

            /// <summary>
            /// The number each name begins with, as a question. For <see cref="WhyNotInFront.Shared"/> the
            /// number itself that more than one of the names begins with: that of this file where it
            /// is one of them.
            /// </summary>
            public long[] FrontNumber;

            /// <summary>
            /// For a file that got no number although its name carries one, not in front, that a
            /// question could have ("Akira 7" among files without numbers): why. Otherwise null.
            /// </summary>
            public WhyNotCounted?[] NumberNotCounted;

            /// <summary>For <see cref="WhyNotCounted.Same"/>: the number that this file and another one carry.</summary>
            public long[] SameNumber;

            /// <summary>
            /// For a file whose number behind the word "Question" was taken for a part of its name because
            /// three files or more have it (see <see cref="WithoutASharedNumber"/>): that question. Null
            /// where every question has its file.
            /// </summary>
            public int?[] SharedWord;

            /// <summary>... and how many of the files have it.</summary>
            public int[] SharedBy;

            /// <summary>
            /// True where the name also has a date or an ending that was not read: the "first" or the "last"
            /// number that was read is not the first or the last that one sees in it.
            /// </summary>
            public bool[] NotAsSeen;

            /// <summary>The numbers that a question could have are 0 to 14: the names count from 0, or no number was read and the list does.</summary>
            public bool RangeFromZero;

            /// <summary>True for a name with a number behind the word "Question", also one that no question has.</summary>
            public bool[] HasWord;

            /// <summary>
            /// For a file that was taken for the number it begins with although a later number of its
            /// name names another question, in a batch that does not show which is meant: that
            /// other question ("7 Seeds 01" chosen with "Naruto 02": 1). Otherwise null.
            /// </summary>
            public int?[] CouldAlsoBe;

            /// <summary>
            /// For a file that does not begin with its number and was taken by the last number of its
            /// name although the first names another question - or by the first although the last
            /// does, see <see cref="ByLast"/> - in a batch that does not show which is meant
            /// ("Final Fantasy 7 05" chosen alone: 7). Otherwise null.
            /// </summary>
            public int?[] OtherNumber;

            /// <summary>The files that are not numbered in front were read by the last number of their names, not by the first.</summary>
            public bool ByLast;

            /// <summary>
            /// True for a file that got no number because the number in its name is 0, which no
            /// question has: the names were not read as counting from 0.
            /// </summary>
            public bool[] Zero;

            /// <summary>True for a file whose bare number is written like another file's (see <see cref="SetSizes"/>).</summary>
            public bool[] InSet;

            /// <summary>The numbers were taken one higher: the names count from 0.</summary>
            public bool FromZero;

            /// <summary>... and that is known from the list, not from these names.</summary>
            public bool Carried;

            /// <summary>How many different questions the files without the word are named for.</summary>
            public int Score;

            /// <summary>How many of the files without the word carry a number that is written like another file's.</summary>
            public int Alike;

            /// <summary>How many of the files without the word are only read again at another question than their number says.</summary>
            public int StandElsewhere;
        }

        /// <summary>
        /// Reads the names (see <see cref="QuestionNumbers(IList{string}, int)"/>).
        /// <paramref name="listCountsFromZero"/>: the files already in the list count from 0, so these
        /// do too unless their own numbers say otherwise. <paramref name="rows"/>: for each file the rows
        /// (from 0) in which the list already holds it.
        /// </summary>
        private static NameReading ReadNames(IList<string> names, int questionCount, bool listCountsFromZero, IList<List<int>> rows)
        {
            string[] asWritten = names.Select(n => n ?? string.Empty).ToArray();
            names = WithoutDates(names, questionCount);
            IList<string> undated = names;
            // A number of 100 or more behind the word is a year or a count, not the number of a
            // question ("05 - Anime Questions 2026"). So is a smaller number that no question of the
            // game has, when it follows the plural ("Anime Questions 50 - 08") or when the name begins
            // with a number that a question can have ("08 - Question 50"). Such a name is read by its
            // other numbers, like a name without the word.
            var afterTheWord = new long?[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                bool plural;
                long? worded = WordedNumber(names[i], questionCount, out plural);
                if (worded.HasValue && worded.Value > questionCount)
                {
                    long? start = WrittenNumber(names[i], NumberPlace.InFront);
                    if (plural || (start.HasValue && start.Value <= questionCount))
                    {
                        worded = null;
                    }
                }

                afterTheWord[i] = worded;
            }

            // An ending that says which version of a file it is hides the number of the question.
            IList<string> whole = WithoutEndings(names, questionCount, listCountsFromZero);
            string[] others = WithoutASharedNumber(whole, afterTheWord, questionCount);
            bool[] aVersion = whole.Select((n, i) => n.Length < names[i].Length).ToArray();
            long?[] behindTheWord = afterTheWord.ToArray();
            for (int i = 0; i < names.Count; i++)
            {
                afterTheWord[i] = others[i] == null ? afterTheWord[i] : null;
            }

            names = whole.Select((n, i) => others[i] ?? n).ToList();
            bool[] hasWord = afterTheWord.Select(w => w.HasValue).ToArray();

            // Versions of one file ("Quiz 05", "Quiz 05 v2", "Quiz 05 v3") count as one of them.
            int withoutWord = Enumerable.Range(0, names.Count).Where(i => !hasWord[i])
                .GroupBy(i => names[i], StringComparer.OrdinalIgnoreCase)
                .Sum(same => Math.Max(1, same.Count(i => !aVersion[i])));

            // The numbers after the word, and none for the other files...
            NameReading best = Numbered(
                afterTheWord, hasWord, new bool[names.Count], new string[names.Count], new int[names.Count],
                new string[names.Count], false, questionCount, listCountsFromZero, rows);
            int bestScore = 0;
            bool bestIsLast = false;
            long? sharedInFront = null;
            int?[] gaveWayInFront = null;
            bool tied = false;

            // ... unless enough of those carry a bare number.
            NameReading front = null;
            long?[] inFront = null;
            int[] inFrontDigits = null;
            string[] inFrontShapes = null;
            for (int reading = 0; withoutWord > 0 && reading < BarePlaces.Length; reading++)
            {
                NumberPlace place = BarePlaces[reading];
                var written = new long?[names.Count];
                var kept = new bool[names.Count];
                var kinds = new string[names.Count];
                var digitCounts = new int[names.Count];
                var shapes = new string[names.Count];
                for (int i = 0; i < names.Count; i++)
                {
                    if (hasWord[i])
                    {
                        written[i] = afterTheWord[i];
                    }
                    else if (front != null && front.Numbers[i].HasValue)
                    {
                        // A file that is numbered in front keeps that number: the 7 at the end of
                        // "4 - Final Fantasy 7" belongs to the title.
                        written[i] = inFront[i];
                        kept[i] = true;
                        kinds[i] = InFrontKind;
                        digitCounts[i] = inFrontDigits[i];
                        shapes[i] = inFrontShapes[i];
                    }
                    else
                    {
                        Capture digits = DigitsAt(names[i], place);
                        written[i] = ValueOf(digits);
                        kinds[i] = written[i].HasValue ? KindOf(names[i], digits) : null;
                        digitCounts[i] = written[i].HasValue ? digits.Length : 0;
                        shapes[i] = kinds[i] == InFrontKind ? ShapeOf(names[i], digits) : null;
                    }
                }

                NameReading candidate = Numbered(
                    written, hasWord, kept, kinds, digitCounts, shapes, place == NumberPlace.InFront, questionCount,
                    listCountsFromZero, rows);

                gaveWayInFront = gaveWayInFront ?? candidate.GaveWayFor;

                // A set that is numbered in front ("01 - Naruto" to "14 - Naruto") says by those
                // numbers whether it counts from 0: files that are read in another way next to it
                // must not turn that round and move every file.
                if (front != null && candidate.FromZero != front.FromZero)
                {
                    continue;
                }

                // Of two readings that number as many files the earlier one stands - except that
                // the first number of the names is taken rather than the last where more of the
                // files are numbered alike by it: "Quiz 03 - Akira" and "Quiz 04 - Final Fantasy 7"
                // are Questions 3 and 4, not 3 and 7. That is not so for the topics of one series
                // ("Final Fantasy 7 03" and "Final Fantasy 10 04" are 3 and 4), nor where the files with
                // one number only are numbered at the end.
                tied |= place == NumberPlace.First && bestIsLast && candidate.Score == bestScore;
                bool better = candidate.Score > bestScore
                              || (place == NumberPlace.First && bestIsLast
                                  && candidate.Score == bestScore && candidate.Alike > best.Alike
                                  && FirstNumbersAreOfASet(names, hasWord) && !NumberedAtTheEnd(names, hasWord, questionCount));
                if (better && candidate.Score * 2 >= Math.Min(withoutWord - candidate.StandElsewhere, questionCount))
                {
                    best = candidate;
                    bestScore = candidate.Score;
                    bestIsLast = place == NumberPlace.Last;

                    // The numbers in front stay in force for the readings that follow - unless two
                    // files share one ("12-00" and "12-03": episode 12, questions 0 and 3), which
                    // shows that the numbers in front are not those of the questions.
                    int numbered = 0;
                    for (int i = 0; i < names.Count; i++)
                    {
                        if (!hasWord[i] && candidate.Numbers[i].HasValue)
                        {
                            numbered++;
                        }
                    }

                    if (place == NumberPlace.InFront && numbered == candidate.Score)
                    {
                        front = candidate;
                        inFront = written;
                        inFrontDigits = digitCounts;
                        inFrontShapes = shapes;
                    }

                    if (place == NumberPlace.InFront && numbered != candidate.Score)
                    {
                        sharedInFront = Enumerable.Range(0, names.Count)
                            .Where(i => !hasWord[i] && candidate.Numbers[i].HasValue)
                            .GroupBy(i => written[i]).Where(same => same.Count() > 1).Min(same => same.Key);
                    }
                }
            }

            best.ByLast = bestIsLast;
            best.HasWord = hasWord;

            // For the remarks only. A file that got no number although its name carries the number
            // of a question another file is named for ("Persona 5" next to "Question 05" or next to
            // "05 - Naruto") has no number "of its own" - to say that it has none would be wrong.
            // Nor has a file "no number" that begins with one a question could have (NotCounted).
            // And a file that was taken for another question than the number it begins with says
            // (ReadElsewhere) is named too - also when another file begins with the same number,
            // which is what took the force from the numbers in front. Only where that shared
            // number plainly is not the question's, nothing is said: the number the file was taken
            // by is written like another file's ("12-00" and "12-03", or "05-2026 Quiz 03" and
            // "05-2026 Quiz 04"). Nor where the greater part of the batch is numbered like the file:
            // "4-15 Baccano", the only file of the last round, beside "1-01 Naruto" to "3-14 Noragami".
            best.RangeFromZero = best.FromZero || (listCountsFromZero && !best.Numbers.Any(n => n.HasValue));
            int shift = best.RangeFromZero ? 1 : 0;
            var starts = new long?[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                starts[i] = hasWord[i] ? null : WrittenNumber(names[i], NumberPlace.InFront);
            }

            var taken = new HashSet<long>();
            for (int i = 0; i < names.Count; i++)
            {
                if (best.Numbers[i].HasValue)
                {
                    taken.Add(best.Numbers[i].Value);
                }
            }

            // The numbered files without the word, and among them those that went by another number
            // than the one they begin with, by how many numbers their names have.
            int[] runs = names.Select(n => DigitRun.Matches(n).Count).ToArray();
            int[] numberedFiles = Enumerable.Range(0, names.Count).Where(i => !hasWord[i] && best.Numbers[i].HasValue).ToArray();
            ILookup<int, int> wentElsewhere = numberedFiles
                .Where(i => starts[i].HasValue && best.Numbers[i].Value != starts[i].Value + shift).ToLookup(i => runs[i]);

            for (int i = 0; i < names.Count; i++)
            {
                if (hasWord[i] || best.SetAside[i])
                {
                    continue;
                }

                long? start = starts[i];
                bool couldBe = start.HasValue && start.Value + shift >= 1 && start.Value + shift <= questionCount;
                if (couldBe)
                {
                    // Why the number in front was not taken, should that be so.
                    bool gaveWay = gaveWayInFront != null && gaveWayInFront[i].HasValue && taken.Contains(start.Value + shift);
                    best.FrontReason[i] = gaveWay ? WhyNotInFront.Named : sharedInFront.HasValue ? WhyNotInFront.Shared : WhyNotInFront.TooFew;
                    bool one = !gaveWay && sharedInFront.HasValue && starts.Count(s => s == start) < 2;
                    best.FrontNumber[i] = gaveWay ? start.Value + shift : one ? sharedInFront.Value : start.Value;
                }

                if (best.Numbers[i].HasValue)
                {
                    bool shared = false;
                    for (int j = 0; couldBe && !shared && j < names.Count; j++)
                    {
                        shared = j != i && starts[j] == start;
                    }

                    bool byItsStart = couldBe && best.Numbers[i].Value == start.Value + shift;
                    int like = wentElsewhere[runs[i]].Count(j => j != i);
                    bool likeTheRest = !shared && numberedFiles.Length - 1 >= LikeTheRest && like * 2 >= numberedFiles.Length - 1;
                    best.ReadElsewhere[i] = couldBe && !byItsStart && !(shared && best.InSet[i]) && !likeTheRest;

                    // The number of another question elsewhere in the name: the last one, for a
                    // file that went by the number it begins with; and for a file that does not
                    // begin with a number a question could have, the one of the first and the
                    // last number that it did not go by.
                    long? other = null;
                    if (byItsStart)
                    {
                        other = WrittenNumber(names[i], NumberPlace.Last);
                    }
                    else if (!couldBe)
                    {
                        other = WrittenNumber(names[i], bestIsLast ? NumberPlace.First : NumberPlace.Last);
                    }

                    if (other.HasValue && !shared
                        && other.Value + shift >= 1 && other.Value + shift <= questionCount
                        && other.Value + shift != best.Numbers[i].Value)
                    {
                        if (byItsStart)
                        {
                            best.CouldAlsoBe[i] = (int)(other.Value + shift);
                        }
                        else
                        {
                            best.OtherNumber[i] = (int)(other.Value + shift);
                        }
                    }

                    continue;
                }

                bool carries = false;
                foreach (NumberPlace place in BarePlaces)
                {
                    long? w = WrittenNumber(names[i], place);
                    if (w.HasValue && taken.Contains(w.Value + shift))
                    {
                        best.SetAside[i] = true;
                        best.GaveWayFor[i] = (int)(w.Value + shift);
                        break;
                    }

                    carries |= w.HasValue && w.Value + shift >= 1 && w.Value + shift <= questionCount;
                }

                best.NotCounted[i] = !best.SetAside[i] && couldBe;
                if (!best.SetAside[i] && !couldBe)
                {
                    best.NumberNotCounted[i] = carries
                        ? WhyNotCountedAt(names, i, hasWord, best.Numbers, withoutWord, shift, questionCount, out best.SameNumber[i])
                        : WhyNeverLookedAt(asWritten[i], undated[i], names[i], others[i] != null, shift, questionCount);
                }
            }

            // A file that went by one of two numbers a question could have is spoken of only where
            // the batch does not show which is meant. It shows that when all its numbered files
            // carry their numbers at the same place - in front, at the end or in between - and one
            // of them has no other number ("05 - Bleach" for the numbers in front; "Naruto 07"
            // and "Bleach 08" for "Final Fantasy 7 05"). And a number that is not in front shows
            // it when it is written like another file's ("Quiz 03 - Akira" for "Quiz 04 - Final
            // Fantasy 7") - unless the last numbers of the names and the first number equally
            // many files and no file has one number only ("Vol 1 - 03" and "Vol 2 - 04").
            int where = -1;
            bool onePlace = true;
            int sure = 0;
            int unsure = 0;
            var notInFront = new bool[names.Count];
            for (int i = 0; i < names.Count; i++)
            {
                if (hasWord[i] || !best.Numbers[i].HasValue)
                {
                    continue;
                }

                int place = 0;
                if (!starts[i].HasValue || best.Numbers[i].Value != starts[i].Value + shift)
                {
                    Capture digits = DigitsAt(names[i], bestIsLast ? NumberPlace.Last : NumberPlace.First);
                    place = digits == null || Words(names[i].Substring(digits.Index + digits.Length)).Length == 0 ? 1 : 2;
                }

                onePlace &= where < 0 || where == place;
                where = place;
                notInFront[i] = place != 0;
                if (best.CouldAlsoBe[i].HasValue || best.OtherNumber[i].HasValue || best.ReadElsewhere[i])
                {
                    unsure++;
                }
                else
                {
                    sure++;
                }
            }

            for (int i = 0; i < names.Count; i++)
            {
                if (notInFront[i] && best.InSet[i] && !(tied && sure == 0))
                {
                    best.OtherNumber[i] = null;
                }
            }

            // One file that begins with its only number shows that the batch is numbered in front;
            // for the other places, where a title's number stands as well ("Persona 5"), the files
            // with one number must be more than those with two.
            if (onePlace && (where == 0 ? sure > 0 : sure > unsure))
            {
                Array.Clear(best.CouldAlsoBe, 0, best.CouldAlsoBe.Length);
                for (int i = 0; i < names.Count; i++)
                {
                    // A number in brackets at the end that was not taken off can still be that of a
                    // copy: "Quiz (14) (2)" beside "Quiz (3)" and "Quiz (4)". Only where every
                    // question has its file there is nothing to ask.
                    bool perhapsACopy = bestScore < questionCount && BracketEnding.IsMatch(names[i]);
                    best.OtherNumber[i] = perhapsACopy ? best.OtherNumber[i] : null;
                }
            }

            // What the remark says of the first and the last number of a name must be true of the name
            // that the host sees, with its date and its ending.
            for (int i = 0; i < names.Count; i++)
            {
                if (hasWord[i])
                {
                    continue;
                }

                bool begins = WrittenNumber(asWritten[i], NumberPlace.InFront) == starts[i];
                if (best.NotCounted[i] && !begins)
                {
                    // "2026-05-01 05 Naruto" does not begin with a 5.
                    best.NotCounted[i] = false;
                    bool same = starts.Count(s => s == starts[i]) > 1;
                    best.NumberNotCounted[i] = same ? WhyNotCounted.Same : WhyNotCounted.TooFew;
                    best.SameNumber[i] = starts[i].Value;
                }

                if (best.ReadElsewhere[i] && !begins)
                {
                    best.ReadElsewhere[i] = false;
                    best.OtherNumber[i] = (int)(starts[i].Value + shift);
                }

                best.NotAsSeen[i] = !begins
                                    || WrittenNumber(asWritten[i], NumberPlace.First) != WrittenNumber(names[i], NumberPlace.First)
                                    || WrittenNumber(asWritten[i], NumberPlace.Last) != WrittenNumber(names[i], NumberPlace.Last);
                if (others[i] != null && taken.Count < questionCount)
                {
                    best.SharedWord[i] = (int)(behindTheWord[i].Value + shift);
                    best.SharedBy[i] = behindTheWord.Count(w => w == behindTheWord[i]);
                }
            }

            // A second version of a file is a second file for its question, not a file without a
            // number: "01. Naruto v2" beside "1. Naruto" to "14. Noragami".
            List<string>[] parts = names.Select(PartsOf).ToArray();
            int[] named = Enumerable.Range(0, names.Count).Where(i => best.Numbers[i].HasValue).ToArray();
            for (int i = 0; i < names.Count; i++)
            {
                if (!best.Numbers[i].HasValue)
                {
                    int first = named.Where(k => HoldsAllOf(parts[i], parts[k]) || BeginsWithTheName(names[i], names[k])).DefaultIfEmpty(-1).First();
                    best.Numbers[i] = first < 0 ? null : best.Numbers[first];
                }
            }

            return best;
        }

        /// <summary>
        /// From this many other numbered files on a batch shows by its greater part how it is numbered: a
        /// file that is numbered like at least half of them is not spoken of.
        /// </summary>
        private const int LikeTheRest = 4;

        /// <summary>
        /// Why the last number of a name, or else the first, was not taken although a question could have
        /// it. <paramref name="number"/>: that number.
        /// </summary>
        private static WhyNotCounted WhyNotCountedAt(
            IList<string> names, int file, bool[] hasWord, int?[] numbers, int withoutWord, int shift, int questionCount, out long number)
        {
            Func<long?, bool> couldBe = w => w.HasValue && w.Value + shift >= 1 && w.Value + shift <= questionCount;
            NumberPlace place = couldBe(WrittenNumber(names[file], NumberPlace.Last)) ? NumberPlace.Last : NumberPlace.First;
            number = WrittenNumber(names[file], place).Value;
            long? own = number;
            if (numbers.Where((n, i) => !hasWord[i]).Any(n => n.HasValue))
            {
                // The others were read at another place of their names.
                return WhyNotCounted.NotAlike;
            }

            List<long?> all = names.Where((n, i) => !hasWord[i])
                .Select(n => WrittenNumber(n, place)).Where(w => couldBe(w)).ToList();
            int half = Math.Min(withoutWord, questionCount);
            if (all.Count * 2 >= half && all.Count(w => w == own) > 1)
            {
                return WhyNotCounted.Same;
            }

            // The files that carry one at the start, at the end or in between: where there are enough
            // of them it is only not at the same place.
            int carry = names.Where((n, i) => !hasWord[i])
                .Select(n => new[] { NumberPlace.Last, NumberPlace.First }.Select(p => WrittenNumber(n, p)).FirstOrDefault(w => couldBe(w)))
                .Where(w => w.HasValue).Distinct().Count();
            return all.Count * 2 < half || carry * 2 >= half ? WhyNotCounted.NotAlike : WhyNotCounted.TooFew;
        }

        /// <summary>
        /// Why a number was never looked at that a question could have and that stands neither in front
        /// nor first nor last in the name as it is read; null when the name has none at all.
        /// </summary>
        private static WhyNotCounted? WhyNeverLookedAt(string asWritten, string undated, string read, bool shared, int shift, int questionCount)
        {
            Func<string, bool> hasOne = name => DigitRun.Matches(name).Cast<Match>()
                .Any(d => ValueOf(d) + shift >= 1 && ValueOf(d) + shift <= questionCount);
            return hasOne(read) ? WhyNotCounted.InBetween
                : hasOne(undated) ? (shared ? WhyNotCounted.BehindTheWord : WhyNotCounted.Version)
                : hasOne(asWritten) ? WhyNotCounted.Date
                : (WhyNotCounted?)null;
        }

        /// <summary>
        /// Whether the first numbers of the names can be those of the questions: the same words stand
        /// before them in two files or more, and in at least one of these words stand behind it ("Quiz 04 -
        /// Final Fantasy 7", "Ep 1 - Gundam") - or two of these end in the same number ("Quiz 8 (1)" and
        /// "Quiz 9 (1)"). In "Final Fantasy 7 03" and "Final Fantasy 10 04" the title ends with its number:
        /// those are two topics of one series, and not a set.
        /// </summary>
        private static bool FirstNumbersAreOfASet(IList<string> names, bool[] hasWord)
        {
            return names
                .Where((n, i) => !hasWord[i] && DigitRun.IsMatch(n))
                .GroupBy(n => Words(n.Substring(0, DigitsAt(n, NumberPlace.First).Index)), StringComparer.Ordinal)
                .Any(same => same.Key.Length > 0 && same.Count() >= 2 && !IsOneSeason(same.ToList())
                             && (same.Any(WordsFollowTheFirstNumber)
                                 || same.Select(n => WrittenNumber(n, NumberPlace.Last)).Distinct().Count() < same.Count()));
        }

        /// <summary>
        /// Whether names give the part of a series and then the number in it ("S01E05" and "S02E06", "Season 1
        /// Part 3" and "Season 2 Part 6"): two numbers in each, the same words and no signs between them,
        /// no words behind the last, and no two last numbers the same. The last number is that of the
        /// question there; in "Quiz 04 - Final Fantasy 7" a sign parts the title from the number.
        /// </summary>
        private static bool IsOneSeason(List<string> names)
        {
            var words = new HashSet<string>(StringComparer.Ordinal);
            var numbers = new HashSet<long?>();
            foreach (string name in names)
            {
                MatchCollection all = DigitRun.Matches(name);
                Capture last = all[all.Count - 1];
                int end = all[0].Index + all[0].Length;
                string between = all.Count == 2 ? name.Substring(end, last.Index - end) : string.Empty;
                if (all.Count != 2 || !between.All(c => char.IsLetter(c) || char.IsWhiteSpace(c))
                    || Words(name.Substring(last.Index + last.Length)).Length > 0)
                {
                    return false;
                }

                words.Add(Words(between));
                numbers.Add(ValueOf(last));
            }

            return words.Count == 1 && numbers.Count == names.Count;
        }

        /// <summary>
        /// Whether words stand between the first number of a name and the next, or the end of the name. A
        /// number with a letter right behind it is a word itself ("Quiz 13 - 11eyes").
        /// </summary>
        private static bool WordsFollowTheFirstNumber(string name)
        {
            MatchCollection all = DigitRun.Matches(name);
            int end = all[0].Index + all[0].Length;
            int next = all.Count > 1 ? all[1].Index + all[1].Length : name.Length;
            bool aWord = next < name.Length && char.IsLetter(name[next]);
            return aWord || Words(name.Substring(end, (all.Count > 1 ? all[1].Index : name.Length) - end)).Length > 0;
        }

        /// <summary>
        /// Whether the files with one number only show that the batch is numbered at the end: those
        /// that end in it are more than the others. A file whose number stands behind the same words
        /// as the first number of a name with several is one of the others: the "Quiz 05" beside "Quiz 03 -
        /// Akira 2" shows that the first number is meant.
        /// </summary>
        private static bool NumberedAtTheEnd(IList<string> names, bool[] hasWord, int questionCount)
        {
            var beforeTheFirst = new HashSet<string>(StringComparer.Ordinal);
            var single = new List<string>();
            for (int i = 0; i < names.Count; i++)
            {
                MatchCollection all = DigitRun.Matches(names[i]);
                if (hasWord[i] || all.Count == 0)
                {
                    continue;
                }

                if (all.Count > 1)
                {
                    beforeTheFirst.Add(Words(names[i].Substring(0, all[0].Index)));
                }
                else if (ValueOf(all[0]) >= 1 && ValueOf(all[0]) <= questionCount)
                {
                    single.Add(names[i]);
                }
            }

            int atTheEnd = single.Count(n =>
            {
                Capture digits = DigitsAt(n, NumberPlace.Last);
                return Words(n.Substring(digits.Index + digits.Length)).Length == 0
                       && !beforeTheFirst.Contains(Words(n.Substring(0, digits.Index)));
            });
            return atTheEnd * 2 > single.Count;
        }

        /// <summary>
        /// The names with a mark in the place of a date: its day and its month are no question numbers,
        /// wherever it stands. Only where a batch is numbered by its dates ("Naruto 2026-05-03",
        /// "Bleach 2026-05-04") they are read like other numbers: every name has one, no two the
        /// same, and fewer than half of the names have another number that a question could have.
        /// </summary>
        private static IList<string> WithoutDates(IList<string> names, int questionCount)
        {
            List<string> whole = names.Select(n => n ?? string.Empty).ToList();
            List<string> without = whole.Select(n => DateInAName.Replace(n, DateMark)).ToList();
            bool onlyDates = whole.Count >= 2
                             && whole.All(n => DateInAName.IsMatch(n))
                             && whole.Select(n => DateInAName.Match(n).Value).Distinct().Count() == whole.Count
                             && without.Count(n => DigitRun.Matches(n).Cast<Match>().Any(d => ValueOf(d) <= questionCount)) * 2 < whole.Count;
            return onlyDates ? whole : without;
        }

        /// <summary>The most files with one name but for their endings that are taken for versions of one file.</summary>
        private const int VersionsOfOneFile = 3;

        /// <summary>
        /// The names without the endings that say which version of a file it is ("Quiz 05 v2",
        /// "Quiz 05 - Copy", "05 - Naruto fixed"), as far as a number that a question could have
        /// remains: "Naruto v2" keeps its own.
        /// <para>
        /// A number in brackets is as likely that of the question ("Persona 5 (3)"). It is taken
        /// off only where fewer than half of the files end in one, and where no more than two files
        /// have the name that is left: File Explorer numbers a whole set that way ("Quiz 1", "Quiz 1
        /// (2)" to "Quiz 1 (15)"). The number of a version or of a copy stays in the same manner where
        /// more than three files have the name that is left ("Naruto 2 v01" to "Naruto 2 v15"), and where
        /// at least half of the files have no other number ("Naruto v03", "Bleach v06" beside "Persona 5 v04").
        /// </para>
        /// </summary>
        private static IList<string> WithoutEndings(IList<string> names, int questionCount, bool listCountsFromZero)
        {
            bool few = names.Count(n => BracketEnding.IsMatch(n) && !VersionEnding.IsMatch(n)) * 2 < names.Count;
            // A 0 that remains is one only behind the words of another file's number, or in front: "Quiz 00 v2"
            // beside "Quiz 01", and not "Gundam 00 v3" beside "Naruto 04". A list that counts from 0 and a
            // whole set have a place for every 0.
            bool everyZero = listCountsFromZero || names.Count >= questionCount;
            var before = new HashSet<string>(StringComparer.Ordinal) { string.Empty };
            foreach (string name in names)
            {
                before.UnionWith(DigitRun.Matches(name).Cast<Match>()
                    .Where(d => ValueOf(d) >= 1 && ValueOf(d) <= questionCount).Select(d => Words(name.Substring(0, d.Index))));
            }

            Func<string, Match, bool> isNumber = (name, d) =>
                ValueOf(d) <= questionCount && (ValueOf(d) != 0 || everyZero || before.Contains(Words(name.Substring(0, d.Index))));
            bool byVersion = names.Count(n => OnlyAVersion(n, isNumber)) * 2 >= names.Count;
            string[] left = names.Select(n => WithoutEnding(n, !byVersion, true, isNumber).ToUpperInvariant()).ToArray();
            var files = left.GroupBy(n => n, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            return names
                .Select((n, i) => WithoutEnding(n, !byVersion && files[left[i]] <= VersionsOfOneFile, few && files[left[i]] <= 2, isNumber))
                .ToList();
        }

        /// <summary>Whether the number of a version ("Naruto v03") is the only one in the name that a question could have.</summary>
        private static bool OnlyAVersion(string name, Func<string, Match, bool> isNumber)
        {
            Match ending = VersionEnding.Match(name);
            return ending.Groups["number"].Success && name[ending.Groups["number"].Index - 1] != '('
                   && !DigitRun.Matches(name.Substring(0, ending.Index)).Cast<Match>().Any(d => isNumber(name, d));
        }

        /// <summary>One name without its endings; the two flags: whether those with a number and those in brackets are taken off.</summary>
        private static string WithoutEnding(string name, bool numbersToo, bool bracketsToo, Func<string, Match, bool> isNumber)
        {
            for (;;)
            {
                Match ending = VersionEnding.Match(name);
                if (ending.Success ? ending.Groups["number"].Success && !numbersToo : !bracketsToo)
                {
                    return name;
                }

                ending = ending.Success ? ending : BracketEnding.Match(name);
                string left = ending.Success ? name.Substring(0, ending.Index) : string.Empty;
                if (!DigitRun.Matches(left).Cast<Match>().Any(d => isNumber(left, d)))
                {
                    return name;
                }

                name = left;
            }
        }

        /// <summary>
        /// For the files whose number behind the word "Question" is part of the name - "Anime
        /// Questions 2 - 01" to "Anime Questions 2 - 15" -: the name without that number; null for all
        /// others. It is that where three files or more have the same number there, each of them
        /// carries another number that a question could have, behind the same words, and those numbers
        /// all differ - but not where another file has a different number behind the same word
        /// "Question": there that is the number that changes, and "Question 5 take 1" to "Question 5 take 3"
        /// beside "Question 6" are three files for Question 5.
        /// </summary>
        private static string[] WithoutASharedNumber(IList<string> names, long?[] afterTheWord, int questionCount)
        {
            var without = new string[names.Count];
            string[] before = names.Select((n, i) => BeforeTheWord(n, afterTheWord[i])).ToArray();
            foreach (IGrouping<long?, int> same in Enumerable.Range(0, names.Count)
                .Where(i => afterTheWord[i].HasValue).GroupBy(i => afterTheWord[i]))
            {
                List<int> files = same.ToList();
                if (files.Count < SharedByMany)
                {
                    continue;
                }

                string[] left = files.Select(i => NumberAfterTheWord.Replace(
                    names[i],
                    m => ValueOf(m.Groups["digits"]) == same.Key ? m.Value.Substring(0, m.Groups["digits"].Index - m.Index) + " " : m.Value)).ToArray();
                bool changes = Enumerable.Range(0, names.Count).Any(i =>
                    before[i] != null && afterTheWord[i] != same.Key && files.Any(f => before[f] == before[i]));
                bool part = !changes && new[] { NumberPlace.Last, NumberPlace.First }.Any(place =>
                {
                    long?[] numbers = left.Select(n => WrittenNumber(n, place)).ToArray();
                    return numbers.All(n => n <= questionCount) && numbers.Distinct().Count() == files.Count
                           && left.Select(n => Words(n.Substring(0, DigitsAt(n, place).Index))).Distinct().Count() == 1;
                });
                for (int k = 0; part && k < files.Count; k++)
                {
                    without[files[k]] = left[k];
                }
            }

            return without;
        }

        /// <summary>From this many files on a number behind the word "Question" that all of them have can be part of their name.</summary>
        private const int SharedByMany = 3;

        /// <summary>The words of a name before the word "Question" with that number, and whether it is "Questions"; null without one.</summary>
        private static string BeforeTheWord(string name, long? number)
        {
            Match word = number.HasValue
                ? NumberAfterTheWord.Matches(name).Cast<Match>().FirstOrDefault(m => ValueOf(m.Groups["digits"]) == number)
                : null;
            return word == null ? null : Words(name.Substring(0, word.Index)) + (word.Groups["plural"].Success ? " s" : string.Empty);
        }

        // A word or a number of a name.
        private static readonly Regex WordOrNumber = new Regex(@"\d+|[\p{L}\p{M}\p{Cs}]+", RegexOptions.CultureInvariant);

        /// <summary>
        /// Whether a name holds, in the same order, every word and every number (by its value) of
        /// another name, which has a word at least: "01. Naruto new" those of "1. Naruto". A
        /// number alone says nothing: "Persona 5" is no second version of "05".
        /// </summary>
        private static bool HoldsAllOf(List<string> parts, List<string> others)
        {
            int found = 0;
            foreach (string part in parts)
            {
                found += found < others.Count && part == others[found] ? 1 : 0;
            }

            return found == others.Count && others.Any(part => char.IsLetter(part[0]));
        }

        /// <summary>
        /// Whether a name begins with another one that is a number with a zero in front and nothing
        /// else: "07 old" and "07 (corrected)" beside "07". A title is not written that way ("7 Seeds").
        /// </summary>
        private static bool BeginsWithTheName(string name, string other)
        {
            Match start = NumberInFront.Match(name);
            return start.Success && start.Groups["digits"].Value == other && CharUnicodeInfo.GetDecimalDigitValue(other[0]) == 0;
        }

        /// <summary>The words of a name in capitals and its numbers without leading zeros, in their order.</summary>
        private static List<string> PartsOf(string name)
        {
            return WordOrNumber.Matches(name).Cast<Match>()
                .Select(m => char.IsDigit(m.Value[0]) && ValueOf(m).HasValue
                    ? ValueOf(m).Value.ToString(CultureInfo.InvariantCulture)
                    : m.Value.ToUpperInvariant())
                .ToList();
        }

        /// <summary>Where a number without the word "Question" is looked for, most telling first.</summary>
        private static readonly NumberPlace[] BarePlaces = { NumberPlace.InFront, NumberPlace.Last, NumberPlace.First };

        /// <summary>From here on a number behind the word "Question" is not taken for a question number (a year, a count).</summary>
        private const long NotAQuestionNumber = 100;

        /// <summary>The kind (see <see cref="KindOf"/>) of every number that a name begins with.</summary>
        private const string InFrontKind = "<";

        /// <summary>
        /// The way a bare number is written, for telling whether two files are numbered alike (see
        /// <see cref="SetSizes"/>): <see cref="InFrontKind"/> for a number the name begins with
        /// ("03 - Bleach", "04 - Naruto": what follows is the topic); for any other number the
        /// words before it and the words behind it ("Quiz 01 - Naruto": "QUIZ" and "NARUTO").
        /// </summary>
        private static string KindOf(string name, Capture digits)
        {
            Match start = NumberInFront.Match(name);
            if (start.Success && start.Groups["digits"].Index == digits.Index)
            {
                return InFrontKind;
            }

            return Words(name.Substring(0, digits.Index)) + "\u0000" + Words(name.Substring(digits.Index + digits.Length));
        }

        /// <summary>
        /// The signs around a number that a name begins with: those before it, and those that
        /// follow it up to the next letter or digit or to the end of the name, a run of blanks
        /// taken as one. "07 - Naruto" and "08 - Bleach" have one shape, "7 Seeds", "3-gatsu no
        /// Lion", "#7 Gundam", "(7) Monster", "7. Berserk" and "07" each another.
        /// </summary>
        private static string ShapeOf(string name, Capture digits)
        {
            var shape = new StringBuilder();
            bool blank = false;
            int end = digits.Index + digits.Length;
            int i = 0;
            for (; i < name.Length; i++)
            {
                if (i == digits.Index)
                {
                    // The number itself; a mark that no file name can hold stands for it.
                    shape.Append('\u0000');
                    blank = false;
                    i = end - 1;
                    continue;
                }

                char c = name[i];
                if (i > end - 1 && (char.IsLetterOrDigit(c) || char.IsSurrogate(c)))
                {
                    break;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (!blank)
                    {
                        shape.Append(' ');
                    }

                    blank = true;
                }
                else
                {
                    shape.Append(c);
                    blank = false;
                }
            }

            // The end of the name is not the beginning of a word: "07" is not written like "07x".
            return i == name.Length ? shape.Append('\u0000').ToString() : shape.ToString();
        }

        /// <summary>The letters and digits of a piece of a name, in capitals: what two names are compared by.</summary>
        private static string Words(string piece)
        {
            var words = new StringBuilder(piece.Length);
            foreach (char c in piece)
            {
                if (char.IsLetterOrDigit(c) || char.IsSurrogate(c))
                {
                    words.Append(char.ToUpperInvariant(c));
                }
            }

            return words.ToString();
        }

        /// <summary>
        /// For each file with a bare number (<paramref name="counted"/>): how many files of the
        /// batch are numbered like it by their words, itself included. Two numbers are written
        /// alike when both stand in front of their names, or when the same words stand before them
        /// ("Quiz 01 - Naruto", "Quiz 02 - Bleach"), or the same words behind them ("Naruto 01
        /// final", "Bleach 02 final"); and what is alike with the same file is one set.
        /// </summary>
        private static int[] SetSizes(string[] kinds, bool[] counted)
        {
            var leader = new int[kinds.Length];
            var first = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < kinds.Length; i++)
            {
                leader[i] = i;
                if (!counted[i])
                {
                    continue;
                }

                int cut = kinds[i].IndexOf('\u0000');
                string[] keys = cut < 0
                    ? new[] { kinds[i] }
                    : new[]
                    {
                        cut > 0 ? "B" + kinds[i].Substring(0, cut) : null,
                        cut < kinds[i].Length - 1 ? "A" + kinds[i].Substring(cut + 1) : null
                    };
                foreach (string key in keys)
                {
                    int other;
                    if (key == null)
                    {
                        continue;
                    }

                    if (!first.TryGetValue(key, out other))
                    {
                        first.Add(key, i);
                        continue;
                    }

                    int a = LeaderOf(leader, i);
                    int b = LeaderOf(leader, other);
                    leader[Math.Max(a, b)] = Math.Min(a, b);
                }
            }

            var members = new int[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                if (counted[i])
                {
                    members[LeaderOf(leader, i)]++;
                }
            }

            var sizes = new int[kinds.Length];
            for (int i = 0; i < kinds.Length; i++)
            {
                sizes[i] = counted[i] ? members[LeaderOf(leader, i)] : 0;
            }

            return sizes;
        }

        /// <summary>The first file of the set that file <paramref name="i"/> belongs to.</summary>
        private static int LeaderOf(int[] leader, int i)
        {
            while (leader[i] != i)
            {
                leader[i] = leader[leader[i]];
                i = leader[i];
            }

            return i;
        }

        /// <summary>
        /// For each file with a bare number (<paramref name="counted"/>): whether at least half of
        /// the other bare numbers - those of another value - are written like it. That is the
        /// weaker way of being numbered alike, for names that share no words: the number stands at
        /// the same place of the name (in front, at the end, in between), and where both are
        /// single digits they are both written with a leading zero or both without. "Naruto 00",
        /// "Bleach 01" and "Akira 12" are written alike; the 0 of "Jujutsu Kaisen 0" is not written
        /// like "Naruto 01" to "Berserk 09", nor the 15 of "Top 15 anime" like any of them.
        /// </summary>
        private static bool[] WrittenLikeMost(long?[] written, string[] kinds, int[] digitCounts, bool[] counted, int questionCount)
        {
            // How many files carry their number at each place (in front, at the end, in between), in
            // each way (one digit, one digit behind zeros, more digits) - in all and for each value.
            const int places = 3;
            const int ways = 3;
            var all = new int[places, ways];
            var ofValue = new int[places, ways, questionCount + 1];
            var withValue = new int[questionCount + 1];
            var place = new int[written.Length];
            var way = new int[written.Length];
            int total = 0;
            for (int i = 0; i < written.Length; i++)
            {
                if (!counted[i])
                {
                    continue;
                }

                place[i] = kinds[i] == InFrontKind ? 0 : kinds[i].EndsWith("\u0000", StringComparison.Ordinal) ? 1 : 2;
                way[i] = written[i].Value >= 10 ? 2 : digitCounts[i] >= 2 ? 1 : 0;
                all[place[i], way[i]]++;
                int value = (int)written[i].Value;
                ofValue[place[i], way[i], value]++;
                withValue[value]++;
                total++;
            }

            var most = new bool[written.Length];
            for (int i = 0; i < written.Length; i++)
            {
                if (!counted[i])
                {
                    continue;
                }

                int value = (int)written[i].Value;
                int others = total - withValue[value];
                int like = 0;
                for (int w = 0; w < ways; w++)
                {
                    // A number of two digits goes with both ways of writing a single one.
                    if (w == way[i] || w == 2 || way[i] == 2)
                    {
                        like += all[place[i], w] - ofValue[place[i], w, value];
                    }
                }

                most[i] = like * 2 >= others;
            }

            return most;
        }

        /// <summary>
        /// Turns the numbers written in the names into question numbers.
        /// <para>
        /// Names count from 0 when a 0 is among the numbers and the number of the last question is
        /// not. Which numbers are asked: those that follow the word "Question" when there are such
        /// files - the bare number of another file is as likely part of a title ("Jujutsu Kaisen 0",
        /// "Top 15 anime"), and must not move the files that say which question they are for. The
        /// bare numbers have a say only when they stand in front of the names, as in a numbered set,
        /// and no more than one file has the word ("Question 14 (final)" next to "00 - ..." to
        /// "13 - ...").
        /// </para>
        /// <para>
        /// Where the bare numbers are asked, the files that are numbered alike speak for the batch
        /// (<paramref name="kinds"/>, see <see cref="SetSizes"/>): the 0 at the end of one title
        /// does not make "Anime Quiz 01" to "Anime Quiz 14" or "Quiz 01 - Naruto" to "Quiz 14 -
        /// Trigun" a set that counts from 0, and its 15 does not stop "Anime Quiz 00" to "Anime
        /// Quiz 13" from being one. A set speaks when it holds at least a quarter of the files
        /// with a bare number, and such sets together at least half of them.
        /// </para>
        /// <para>
        /// Where no sets speak - "Naruto 00", "Bleach 01", "Akira 02", also when two of fifteen
        /// such files share a topic - a number has a say when it is written like most of the
        /// others (see <see cref="WrittenLikeMost"/>): every number of those three, but not the
        /// 0 of "Jujutsu Kaisen 0" beside "Naruto 01" to "Berserk 14". Only where a quarter or
        /// more of the files with a bare number begin with it, the way a number is written is
        /// not enough, and it has a say when it is numbered like another file by its words:
        /// "03 - Bleach" is not moved by "Jujutsu Kaisen 0" and "Persona 5".
        /// </para>
        /// <para>
        /// A bare number without a say does not count for a question that a file with a say is
        /// named for: "Persona 5" next to "Anime Quiz 05" is a title, not a second file for
        /// Question 5. Nor does a number in front that is written as fewer than a quarter of the others
        /// in front are (see <see cref="OddInFront"/>), for the question of a file that is not so:
        /// numbers in front are alike merely by standing there, as the number does that a title
        /// begins with ("7 Seeds" next to "7. Berserk" and "8. Bleach"). Two such files alone do not
        /// show which is the title: "7 Seeds" next to "07 - Naruto" are two files for Question 7.
        /// </para>
        /// </summary>
        /// <param name="written">The number written in each name, or null.</param>
        /// <param name="hasWord">True for a name whose number follows the word "Question".</param>
        /// <param name="kept">True for a name that keeps the number it has in front, whatever place
        /// the others are read at; no bare number of another file counts for that question.</param>
        /// <param name="kinds">How the bare number of each name is written; null where there is none.</param>
        /// <param name="digitCounts">How many digits the bare number of each name has; 0 where there is none.</param>
        /// <param name="shapes">For a bare number in front: the signs around it (see <see cref="ShapeOf"/>); null for the others.</param>
        /// <param name="bareInFront">True when the other numbers were read from the front of the names.</param>
        /// <param name="questionCount">The number of questions of a game.</param>
        /// <param name="listCountsFromZero">The files already in the list count from 0.</param>
        /// <param name="rows">For each file the rows (from 0) in which the list already holds it.</param>
        private static NameReading Numbered(
            long?[] written, bool[] hasWord, bool[] kept, string[] kinds, int[] digitCounts, string[] shapes,
            bool bareInFront, int questionCount, bool listCountsFromZero, IList<List<int>> rows)
        {
            int worded = 0;
            int bareNumbered = 0;
            for (int i = 0; i < written.Length; i++)
            {
                // A number above the last question says nothing about the counting.
                if (written[i].HasValue && written[i].Value <= questionCount)
                {
                    if (hasWord[i])
                    {
                        worded++;
                    }
                    else
                    {
                        bareNumbered++;
                    }
                }
            }

            bool wordedDecide = worded >= 2 || (worded == 1 && (bareNumbered <= 1 || !bareInFront));

            // The sets of bare numbers that are written alike, and which of them speak for the batch.
            var counted = new bool[written.Length];
            for (int i = 0; i < written.Length; i++)
            {
                counted[i] = !hasWord[i] && written[i].HasValue && written[i].Value <= questionCount;
            }

            int[] setSize = SetSizes(kinds, counted);
            var says = new bool[written.Length];
            int alike = 0;
            int inFront = 0;
            int speaking = 0;
            for (int i = 0; i < written.Length; i++)
            {
                if (!counted[i])
                {
                    continue;
                }

                inFront += kinds[i] == InFrontKind ? 1 : 0;
                if (setSize[i] >= 2)
                {
                    alike++;
                    says[i] = setSize[i] * SpeakingShare >= bareNumbered;
                    speaking += says[i] ? 1 : 0;
                }
            }

            if (speaking == 0 || speaking * 2 < bareNumbered)
            {
                // No sets speak for the batch. Where the numbers in front weigh too much, a number
                // has a say when it is numbered like another file by its words; elsewhere, when it
                // belongs to a set of a quarter of the files or is written like most of the others.
                if (inFront > 0 && inFront * SpeakingShare >= bareNumbered)
                {
                    says = setSize.Select(size => size >= 2).ToArray();
                }
                else
                {
                    bool[] likeMost = WrittenLikeMost(written, kinds, digitCounts, counted, questionCount);
                    for (int i = 0; i < written.Length; i++)
                    {
                        says[i] |= likeMost[i];
                    }
                }
            }

            // Numbers in front are alike merely by standing there, and so does the number that a
            // title begins with: "7 Seeds" beside "01 - Naruto" to "14 - Trigun". Where two such
            // files are named for one question, the one whose number is written as no other in
            // front is - by the signs around it, or a single digit with a zero or without - gives
            // way (see below): its number is not firm.
            bool[] odd = OddInFront(written, kinds, digitCounts, shapes, counted);
            var firm = new bool[written.Length];
            for (int i = 0; i < written.Length; i++)
            {
                firm[i] = says[i] && !odd[i];
            }

            bool top = false;
            bool zero = false;
            for (int i = 0; i < written.Length; i++)
            {
                if (!written[i].HasValue || written[i].Value > questionCount)
                {
                    continue;
                }

                // The 0 of a title that is only read again where it stands ("Jujutsu Kaisen 0" at
                // Question 15) does not move the new files of a list that counts from 1.
                bool oldZero = written[i].Value == 0 && rows[i].Count > 0 && !listCountsFromZero;
                if (hasWord[i] || (!wordedDecide && says[i] && !oldZero))
                {
                    top |= written[i].Value == questionCount;
                    zero |= written[i].Value == 0;
                }
            }

            bool own = zero && !top
                       && written.Where(w => w.HasValue && w.Value < questionCount).Distinct().Count() >= 2;
            bool carried = !own && listCountsFromZero && !top && written.Any(w => w.HasValue && w.Value < questionCount);
            int shift = own || carried ? 1 : 0;

            var numbers = new int?[written.Length];
            var telling = new HashSet<int>();
            var spoken = new HashSet<int>();
            int standElsewhere = 0;
            for (int i = 0; i < written.Length; i++)
            {
                long? w = written[i];
                if (w.HasValue && w.Value + shift >= 1 && w.Value + shift <= questionCount)
                {
                    // A file that is only read again where the list has it takes no question from a new
                    // file by its name, unless it stands at that very question.
                    if (rows[i].Count > 0 && !rows[i].Contains((int)(w.Value + shift) - 1))
                    {
                        standElsewhere += hasWord[i] ? 0 : 1;
                        continue;
                    }

                    numbers[i] = (int)(w.Value + shift);
                    if (hasWord[i] || kept[i])
                    {
                        telling.Add(numbers[i].Value);
                    }
                    else if (firm[i])
                    {
                        spoken.Add(numbers[i].Value);
                    }
                }
            }

            // "Persona 5" next to "Question 05", or next to "Anime Quiz 01" to "Anime Quiz 14": the 5 is
            // part of a title, not a second file for Question 5.
            var setAside = new bool[written.Length];
            var gaveWayFor = new int?[written.Length];
            var bare = new HashSet<int>();
            for (int i = 0; i < written.Length; i++)
            {
                if (hasWord[i] || !numbers[i].HasValue)
                {
                    continue;
                }

                if (!kept[i] && (telling.Contains(numbers[i].Value) || (!firm[i] && spoken.Contains(numbers[i].Value))))
                {
                    gaveWayFor[i] = numbers[i];
                    numbers[i] = null;
                    setAside[i] = true;
                }
                else
                {
                    bare.Add(numbers[i].Value);
                }
            }

            return new NameReading
            {
                Numbers = numbers,
                SetAside = setAside,
                GaveWayFor = gaveWayFor,
                StandElsewhere = standElsewhere,
                NotCounted = new bool[written.Length],
                ReadElsewhere = new bool[written.Length],
                FrontReason = new WhyNotInFront[written.Length],
                FrontNumber = new long[written.Length],
                NumberNotCounted = new WhyNotCounted?[written.Length],
                SameNumber = new long[written.Length],
                SharedWord = new int?[written.Length],
                SharedBy = new int[written.Length],
                NotAsSeen = new bool[written.Length],
                CouldAlsoBe = new int?[written.Length],
                FromZero = own || carried,
                Carried = carried,
                Score = bare.Count,
                Alike = alike,
                OtherNumber = new int?[written.Length],
                Zero = written.Select(w => shift == 0 && w.HasValue && w.Value == 0).ToArray(),
                InSet = setSize.Select(size => size >= 2).ToArray()
            };
        }

        /// <summary>
        /// A set of files that are numbered alike speaks for the batch when it holds at least one
        /// in this many of the files with a bare number; and the numbers in front weigh too much
        /// for the way the other numbers are written when one in this many of those files begins
        /// with its number (see <see cref="Numbered"/>).
        /// </summary>
        private const int SpeakingShare = 4;

        /// <summary>
        /// For each file with a bare number in front: true when that number is not written as
        /// the other numbers in front (those of another value) are. That is how a title that
        /// begins with a number shows beside a set. Two things are looked at:
        /// <para>
        /// the signs around the number (see <see cref="ShapeOf"/>) - fewer than one in
        /// <see cref="SpeakingShare"/> of the others have the same: "7 Seeds" beside "1.
        /// Naruto" to "14. Trigun", "3-gatsu no Lion" beside "1 - Naruto" to "14 - Trigun", also
        /// when two such titles are chosen with the set;
        /// </para>
        /// <para>
        /// and, for a single digit, whether it has a leading zero - no other single digit has it
        /// the same way, while some have it the other way: "7 Seeds" beside "01 Naruto" to "14
        /// Trigun". (Sets are found in which some of the single digits have the zero and some
        /// have not; a share would set their files aside.)
        /// </para>
        /// </summary>
        private static bool[] OddInFront(long?[] written, string[] kinds, int[] digitCounts, string[] shapes, bool[] counted)
        {
            // The single digits in front: how many are written without a zero and how many with
            // one, in all and for each value.
            var all = new int[2];
            var ofValue = new int[2, 10];
            for (int i = 0; i < written.Length; i++)
            {
                if (counted[i] && kinds[i] == InFrontKind && written[i].Value < 10)
                {
                    int way = digitCounts[i] >= 2 ? 1 : 0;
                    all[way]++;
                    ofValue[way, (int)written[i].Value]++;
                }
            }

            var odd = new bool[written.Length];
            for (int i = 0; i < written.Length; i++)
            {
                if (counted[i] && kinds[i] == InFrontKind && written[i].Value < 10)
                {
                    int way = digitCounts[i] >= 2 ? 1 : 0;
                    int value = (int)written[i].Value;
                    odd[i] = all[way] - ofValue[way, value] == 0 && all[1 - way] - ofValue[1 - way, value] > 0;
                }
            }

            // The signs around the numbers in front: how many files have each shape and how many
            // each value, and how many both.
            var withShape = new Dictionary<string, int>(StringComparer.Ordinal);
            var withValue = new Dictionary<long, int>();
            var withBoth = new Dictionary<string, int>(StringComparer.Ordinal);
            int inFront = 0;
            for (int i = 0; i < written.Length; i++)
            {
                if (counted[i] && kinds[i] == InFrontKind)
                {
                    int count;
                    string both = written[i].Value.ToString(CultureInfo.InvariantCulture) + shapes[i];
                    withShape[shapes[i]] = withShape.TryGetValue(shapes[i], out count) ? count + 1 : 1;
                    withValue[written[i].Value] = withValue.TryGetValue(written[i].Value, out count) ? count + 1 : 1;
                    withBoth[both] = withBoth.TryGetValue(both, out count) ? count + 1 : 1;
                    inFront++;
                }
            }

            for (int i = 0; i < written.Length; i++)
            {
                if (counted[i] && kinds[i] == InFrontKind)
                {
                    string both = written[i].Value.ToString(CultureInfo.InvariantCulture) + shapes[i];
                    odd[i] |= (withShape[shapes[i]] - withBoth[both]) * SpeakingShare < inFront - withValue[written[i].Value];
                }
            }

            return odd;
        }

        /// <summary>Most file names a remark for the host spells out; the rest are counted.</summary>
        private const int NamesInARemark = 5;

        /// <summary>
        /// Most characters of a file name that a remark for the host spells out. A longer name is
        /// given by its beginning and its end: Windows allows names of 255 characters, and a remark
        /// with several long names takes seconds to lay out when they are Japanese.
        /// </summary>
        public const int ShownNameLength = 40;

        /// <summary>The name of a file as a remark for the host gives it (see <see cref="ShownNameLength"/>).</summary>
        public static string ShownName(string path)
        {
            return TextCut.Middle(FileNameOf(path ?? string.Empty), ShownNameLength);
        }

        /// <summary>
        /// The name of each file as the remark on a batch gives it: <see cref="ShownName"/> - unless that
        /// is one text for two files of the batch. Files with different names are then given so that
        /// the place shows where the names differ, and files with one name in different folders with
        /// the folder in front ("Monday\01.txt" and "Tuesday\01.txt").
        /// </summary>
        private static IDictionary<string, string> ShownNames(IList<string> paths)
        {
            Dictionary<string, string> shown = paths.ToDictionary(p => p, ShownName, StringComparer.Ordinal);
            foreach (IGrouping<string, string> alike in paths.GroupBy(ShownName, StringComparer.Ordinal).Where(g => g.Count() > 1).ToList())
            {
                List<IGrouping<string, string>> files = alike.GroupBy(FileNameOf, StringComparer.Ordinal).ToList();
                IList<string> names = files.Count == 1 ? new[] { alike.Key } : NamesToldApart(files.Select(f => f.Key).ToList());
                for (int f = 0; f < files.Count; f++)
                {
                    List<string> places = files[f].ToList();
                    IList<string> folders = places.Count == 1 ? new[] { string.Empty } : FoldersToldApart(places);
                    for (int p = 0; p < places.Count; p++)
                    {
                        shown[places[p]] = folders[p] + names[f];
                    }
                }
            }

            return shown;
        }

        /// <summary>
        /// Different file names of which <see cref="ShownName"/> makes one text: whole when they have no more
        /// than twice <see cref="ShownNameLength"/> characters, else their beginning, the place where
        /// each differs from the name that is most like it, and their end.
        /// </summary>
        private static IList<string> NamesToldApart(IList<string> names)
        {
            const int first = 8;
            const int before = 4;
            const int behind = 12;
            const int last = 10;
            const string dots = "...";
            var told = new string[names.Count];

            // In this order the name that has the most of its beginning in common with another stands next to it.
            int[] order = Enumerable.Range(0, names.Count).OrderBy(i => names[i], StringComparer.Ordinal).ToArray();
            for (int k = 0; k < order.Length; k++)
            {
                string name = names[order[k]];
                int differs = Math.Max(
                    k == 0 ? 0 : InCommon(name, names[order[k - 1]]),
                    k == order.Length - 1 ? 0 : InCommon(name, names[order[k + 1]]));
                int from = TextCut.Before(name, differs - before);
                int to = TextCut.After(name, differs + behind);
                string end = TextCut.End(name, last);
                told[order[k]] = name.Length <= 2 * ShownNameLength ? name
                    : TextCut.Beginning(name, first) + dots
                      + (to >= name.Length - end.Length ? name.Substring(from) : name.Substring(from, to - from) + dots + end);
            }

            return told.Distinct(StringComparer.Ordinal).Count() == names.Count ? told : names;
        }

        /// <summary>How many characters two texts have in common from their beginning.</summary>
        private static int InCommon(string a, string b)
        {
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i])
            {
                i++;
            }

            return i;
        }

        /// <summary>
        /// For files of one name: what to put in front of it - the folder each stands in, and as many of
        /// the folders above as it takes to tell them apart.
        /// </summary>
        private static IList<string> FoldersToldApart(IList<string> paths)
        {
            List<string[]> parts = paths.Select(p => p.Split('\\', '/')).ToList();
            int most = parts.Max(p => p.Length) - 1;
            for (int count = 1; count <= most; count++)
            {
                List<string> folders = parts
                    .Select(p => string.Concat(p.Take(p.Length - 1).Skip(p.Length - 1 - count).Select(folder => folder + "\\"))).ToList();
                List<string> shorter = folders.Select(f => TextCut.Middle(f, ShownNameLength)).ToList();
                foreach (List<string> told in new[] { shorter, folders })
                {
                    if (told.Distinct(StringComparer.OrdinalIgnoreCase).Count() == paths.Count)
                    {
                        return told;
                    }
                }
            }

            return paths.Select(p => p.Substring(0, p.Length - FileNameOf(p).Length)).ToList();
        }

        /// <summary>The names of the first few files and how many more there are, for a remark the host reads.</summary>
        private static string NameList(IEnumerable<string> shownNames)
        {
            List<string> names = shownNames.ToList();
            string list = string.Join(", ", names.Take(NamesInARemark));
            int more = names.Count - NamesInARemark;
            return more > 0 ? list + " and " + more + " more" : list;
        }

        private static string QuestionList(IList<int> numbers)
        {
            const int shown = 6;
            if (numbers.Count == 1)
            {
                return "Question " + numbers[0];
            }

            if (numbers.Count <= shown)
            {
                return "Questions " + string.Join(", ", numbers.Take(numbers.Count - 1)) + " and " + numbers[numbers.Count - 1];
            }

            int more = numbers.Count - shown;
            return "Questions " + string.Join(", ", numbers.Take(shown)) + " and " + more + (more == 1 ? " other" : " others");
        }

        private static string FileNameOf(string path)
        {
            try
            {
                return Path.GetFileName(path);
            }
            catch (ArgumentException)
            {
                return path;
            }
        }

        private static string SafeFileName(string path)
        {
            try
            {
                return Path.GetFileNameWithoutExtension(path);
            }
            catch (ArgumentException)
            {
                return path;
            }
        }

        /// <summary>The number written at that place in the name (0 or more), or null when there is none.</summary>
        private static long? WrittenNumber(string name, NumberPlace place)
        {
            return ValueOf(DigitsAt(name, place));
        }

        /// <summary>The digits at that place in the name, or null when there are none.</summary>
        private static Capture DigitsAt(string name, NumberPlace place)
        {
            name = name ?? string.Empty;
            if (place == NumberPlace.AfterTheWord || place == NumberPlace.InFront)
            {
                Match match = (place == NumberPlace.AfterTheWord ? NumberAfterTheWord : NumberInFront).Match(name);
                return match.Success ? match.Groups["digits"] : null;
            }

            MatchCollection all = DigitRun.Matches(name);
            return all.Count == 0 ? null : all[place == NumberPlace.Last ? all.Count - 1 : 0];
        }

        /// <summary>The value of a run of digits; null for none and for one that is too long for a number.</summary>
        private static long? ValueOf(Capture digits)
        {
            if (digits == null || digits.Length == 0 || digits.Length > 18)
            {
                return null;
            }

            // Digit by digit, so that full-width digits ("Question １２") count as well.
            long value = 0;
            foreach (char c in digits.Value)
            {
                int digit = CharUnicodeInfo.GetDecimalDigitValue(c);
                if (digit < 0)
                {
                    return null;
                }

                value = value * 10 + digit;
            }

            return value;
        }

        /// <summary>
        /// The number that follows the word "Question" or "Q" in a name, or null. A number of 100
        /// or more is a year or a count and is passed over ("Anime Questions 2026 Q05" is Question
        /// 5, by its "Q05"). Of the others the first that a question of the game can have counts,
        /// else the first. <paramref name="plural"/>: that number follows "Questions".
        /// </summary>
        private static long? WordedNumber(string name, int questionCount, out bool plural)
        {
            plural = false;
            long? first = null;
            bool firstPlural = false;
            foreach (Match match in NumberAfterTheWord.Matches(name ?? string.Empty))
            {
                long? value = ValueOf(match.Groups["digits"]);
                if (!value.HasValue || (value.Value >= NotAQuestionNumber && value.Value > questionCount))
                {
                    continue;
                }

                if (value.Value <= questionCount)
                {
                    plural = match.Groups["plural"].Success;
                    return value;
                }

                if (!first.HasValue)
                {
                    first = value;
                    firstPlural = match.Groups["plural"].Success;
                }
            }

            plural = firstPlural;
            return first;
        }
    }

    /// <summary>
    /// Where a text can be cut without breaking a character in two. A character can be more than
    /// one <see cref="char"/>: the two halves of a surrogate pair (an emoji, a rare kanji); a letter
    /// with a combining mark behind it (an accent, or the voicing mark of a kana, which a Mac
    /// stores apart from its letter in file names); a sign with a variation selector or a skin
    /// tone; signs joined into one picture by U+200D (a family); the two signs of a flag; a Korean
    /// syllable written in single letters.
    /// </summary>
    public static class TextCut
    {
        private const char Joiner = '\u200D';

        private const string Dots = "...";

        /// <summary>
        /// The last place at or before <paramref name="index"/> where the text can be cut, counted
        /// in <see cref="char"/>s from the start; 0 when there is none.
        /// </summary>
        public static int Before(string text, int index)
        {
            if (string.IsNullOrEmpty(text) || index <= 0)
            {
                return 0;
            }

            if (index >= text.Length)
            {
                return text.Length;
            }

            int place = index;
            while (place > 0 && Joined(text, place))
            {
                place--;
            }

            return place;
        }

        /// <summary>The first place at or after <paramref name="index"/> where the text can be cut.</summary>
        public static int After(string text, int index)
        {
            if (string.IsNullOrEmpty(text) || index <= 0)
            {
                return 0;
            }

            int place = Math.Min(index, text.Length);
            while (place < text.Length && Joined(text, place))
            {
                place++;
            }

            return place;
        }

        /// <summary>
        /// The beginning of a text: the text itself when it has no more than <paramref name="length"/>
        /// <see cref="char"/>s, else as many whole characters as that length holds (which can be none:
        /// of a text that begins with one very long joined character - a letter with a hundred accents,
        /// a long row of signs joined by U+200D - nothing is kept).
        /// </summary>
        public static string Beginning(string text, int length)
        {
            if (text == null)
            {
                return string.Empty;
            }

            return text.Length <= length ? text : text.Substring(0, Before(text, length));
        }

        /// <summary>The end of a text, cut like <see cref="Beginning"/>.</summary>
        public static string End(string text, int length)
        {
            if (text == null)
            {
                return string.Empty;
            }

            return text.Length <= length ? text : text.Substring(After(text, text.Length - Math.Max(length, 0)));
        }

        /// <summary>
        /// A text of no more than <paramref name="most"/> <see cref="char"/>s: the text itself when it
        /// is that short, else its beginning and its end with three dots between them ("Question 05
        /// a long long ...end of it.txt"). The end gets two fifths of the room. A beginning or an end that
        /// is one very long joined character is left out, as in <see cref="Beginning"/>. A length below 5
        /// has no room for the dots and a sign on either side: there the text comes back whole,
        /// however long it is.
        /// </summary>
        public static string Middle(string text, int most)
        {
            if (text == null)
            {
                return string.Empty;
            }

            if (text.Length <= most || most < Dots.Length + 2)
            {
                return text;
            }

            int end = Math.Max(1, (most - Dots.Length) * 2 / 5);
            int start = most - Dots.Length - end;
            return Beginning(text, start) + Dots + End(text, end);
        }

        /// <summary>True when the <see cref="char"/> at that place (1 or more) belongs to the character before it.</summary>
        private static bool Joined(string text, int index)
        {
            char before = text[index - 1];
            char here = text[index];
            if (char.IsLowSurrogate(here))
            {
                return char.IsHighSurrogate(before);
            }

            // The half-width voicing marks of katakana are letters by their category, not marks.
            if (here == Joiner || before == Joiner || here == '\uFF9E' || here == '\uFF9F')
            {
                return true;
            }

            switch (CharUnicodeInfo.GetUnicodeCategory(text, index))
            {
                case UnicodeCategory.NonSpacingMark:
                case UnicodeCategory.SpacingCombiningMark:
                case UnicodeCategory.EnclosingMark:
                    return true;
            }

            // The skin tone of an emoji; the tag characters that spell out some flags.
            int code = CodeAt(text, index);
            if ((code >= 0x1F3FB && code <= 0x1F3FF) || (code >= 0xE0020 && code <= 0xE007F))
            {
                return true;
            }

            if (IsFlagSign(code))
            {
                // A flag is two such signs: the cut must not fall inside a pair.
                int signs = 0;
                for (int k = index; k >= 2 && IsFlagSign(CodeAt(text, k - 2)); k -= 2)
                {
                    signs++;
                }

                return signs % 2 == 1;
            }

            // A Korean syllable in single letters: a leading consonant belongs to the leading consonant
            // or the whole syllable behind it ...
            if (IsLeadingConsonant(before) && (IsLeadingConsonant(here) || (here >= '\uAC00' && here <= '\uD7A3')))
            {
                return true;
            }

            // ... and a vowel or a final consonant to what stands before it.
            bool vowelOrFinal = (here >= '\u1160' && here <= '\u11FF') || (here >= '\uD7B0' && here <= '\uD7FF');
            bool letterBefore = (before >= '\u1100' && before <= '\u11FF') || (before >= '\uA960' && before <= '\uA97F')
                                || (before >= '\uAC00' && before <= '\uD7FF');
            return vowelOrFinal && letterBefore;
        }

        private static bool IsLeadingConsonant(char c)
        {
            return (c >= '\u1100' && c <= '\u115F') || (c >= '\uA960' && c <= '\uA97C');
        }

        private static bool IsFlagSign(int code)
        {
            return code >= 0x1F1E6 && code <= 0x1F1FF;
        }

        /// <summary>The character that begins at that place: both halves of a surrogate pair as one number.</summary>
        private static int CodeAt(string text, int index)
        {
            return char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1])
                ? char.ConvertToUtf32(text[index], text[index + 1])
                : text[index];
        }
    }

    /// <summary>
    /// Compares strings so that runs of digits are ordered by value ("Q2" before "Q10"). A digit of
    /// any width or script below U+10000 is ordered as the plain digit it stands for, wherever it meets
    /// another character (the mathematical digits above are ordered as signs): otherwise names with full-width digits would have no order at all (the
    /// full-width 9 before "10" by its value, "10" before "A", and "A" before the full-width 9).
    /// </summary>
    public sealed class NaturalStringComparer : IComparer<string>
    {
        public static readonly NaturalStringComparer Instance = new NaturalStringComparer();

        /// <summary>A character as it is ordered: a digit as the plain digit, a letter as its capital.</summary>
        private static char Plain(char c)
        {
            return char.IsDigit(c) ? (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)) : char.ToUpperInvariant(c);
        }

        /// <summary>The digits from <paramref name="start"/> up to <paramref name="end"/> as plain digits.</summary>
        private static string PlainDigits(string text, int start, int end)
        {
            var digits = new char[end - start];
            for (int k = start; k < end; k++)
            {
                digits[k - start] = Plain(text[k]);
            }

            return new string(digits);
        }

        public int Compare(string x, string y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x == null)
            {
                return -1;
            }

            if (y == null)
            {
                return 1;
            }

            int i = 0;
            int j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int startI = i;
                    int startJ = j;
                    while (i < x.Length && char.IsDigit(x[i]))
                    {
                        i++;
                    }

                    while (j < y.Length && char.IsDigit(y[j]))
                    {
                        j++;
                    }

                    string a = PlainDigits(x, startI, i).TrimStart('0');
                    string b = PlainDigits(y, startJ, j).TrimStart('0');
                    if (a.Length != b.Length)
                    {
                        return a.Length < b.Length ? -1 : 1;
                    }

                    int byDigits = string.CompareOrdinal(a, b);
                    if (byDigits != 0)
                    {
                        return byDigits < 0 ? -1 : 1;
                    }
                }
                else
                {
                    int byChar = Plain(x[i]).CompareTo(Plain(y[j]));
                    if (byChar != 0)
                    {
                        return byChar < 0 ? -1 : 1;
                    }

                    i++;
                    j++;
                }
            }

            int remainder = (x.Length - i).CompareTo(y.Length - j);
            return remainder != 0 ? remainder : string.CompareOrdinal(x, y);
        }
    }
}
