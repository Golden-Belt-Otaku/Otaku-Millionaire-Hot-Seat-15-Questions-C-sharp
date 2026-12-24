using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Tests
{
    public static class QuestionFileTests
    {
        /// <summary>A file exactly as the original Visual Basic version expects it: thirteen lines.</summary>
        private const string OriginalFormat =
            "Anime Studios\r\n" +
            "Which studio produced the film\r\n" +
            "\"Spirited Away\"?\r\n" +
            "\r\n" +
            "Studio Ghibli\r\n" +
            "Toei Animation\r\n" +
            "Madhouse\r\n" +
            "Kyoto Animation\r\n" +
            "Studio Ghibli\r\n" +
            "13\r\n" +
            "14\r\n" +
            "8\r\n" +
            "15\r\n";

        [Test]
        public static void ReadsTheOriginalThirteenLineFormat()
        {
            QuestionFileResult result = QuestionFile.Parse(OriginalFormat, "Q01.txt");
            Check.True(result.IsValid, "valid: " + string.Join(" | ", result.Errors));
            Check.Equal(0, result.Warnings.Count, "warnings");
            Question q = result.Question;
            Check.Equal("Anime Studios", q.Topic, "topic");
            Check.Sequence(new[] { "Which studio produced the film", "\"Spirited Away\"?", string.Empty }, q.Lines, "lines");
            Check.Sequence(new[] { "Studio Ghibli", "Toei Animation", "Madhouse", "Kyoto Animation" }, q.Choices, "choices");
            Check.Equal(AnswerChoice.A, q.Correct, "correct answer");
            Check.Equal("Q01.txt", q.SourcePath, "source");
            Check.Equal("Which studio produced the film \"Spirited Away\"?", q.FullText, "full text");
        }

        [Test]
        public static void NineLinesAreEnoughAndLineEndingsDoNotMatter()
        {
            string nine = "Topic\nLine one\nLine two\nLine three\nAlpha\nBravo\nCharlie\nDelta\nCharlie";
            foreach (string text in new[] { nine, nine.Replace("\n", "\r\n"), nine.Replace("\n", "\r"), nine + "\n\n\n  \n" })
            {
                QuestionFileResult result = QuestionFile.Parse(text, "x.txt");
                Check.True(result.IsValid, "valid: " + string.Join(" | ", result.Errors));
                Check.Equal(AnswerChoice.C, result.Question.Correct, "correct answer");
                Check.Equal("Line three", result.Question.Lines[2], "third line");
            }
        }

        [Test]
        public static void TheAnswerMayBeALetterOrALooseMatch()
        {
            string body = "Topic\nQuestion\n\n\nAlpha\nBravo  Two\nCharlie\nDelta\n";
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(body + "B", "x").Question.Correct, "letter B");
            Check.Equal(AnswerChoice.D, QuestionFile.Parse(body + "d", "x").Question.Correct, "letter d");
            Check.Equal(AnswerChoice.A, QuestionFile.Parse(body + "A.", "x").Question.Correct, "letter with a full stop");
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(body + "Answer: C", "x").Question.Correct, "answer prefix");
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(body + "bravo two", "x").Question.Correct, "case and spacing");
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(body + "  Charlie  ", "x").Question.Correct, "surrounding spaces");

            // In a file in the original thirteen-line layout line 9 is the text of a choice, as the original
            // program read it, even when that text is a single letter.
            string letters = "Grades\nWhich grade is best?\n\n\nD\nC\nB\nA\nA\n1\n1\n1\n1";
            Check.Equal(AnswerChoice.D, QuestionFile.Parse(letters, "x").Question.Correct, "original layout: text");
        }

        [Test]
        public static void ALetterThatIsAlsoTheTextOfAChoiceMustNotBeGuessed()
        {
            string[] head = { "Blood Types", "Which blood type is the rarest", "of these four?", "" };

            // "B" names the first choice by its text and the second by its letter: refuse to guess.
            QuestionFileResult unclear = QuestionFile.Parse(
                string.Join("\r\n", head.Concat(new[] { "B", "A", "AB", "O", "B" })), "blood.txt");
            Check.False(unclear.IsValid, "two readings");
            Check.Contains("single letter", unclear.Errors[0], "says why");
            Check.False(unclear.Errors[0].Contains("AB"), "does not quote the choices");

            // Both readings name the same choice: fine.
            QuestionFileResult agree = QuestionFile.Parse(
                string.Join("\r\n", head.Concat(new[] { "A", "B", "AB", "O", "B" })), "blood.txt");
            Check.True(agree.IsValid, "same choice either way");
            Check.Equal(AnswerChoice.B, agree.Question.Correct, "choice B");

            // Letter and text together settle it: choice A, whose text is "B".
            QuestionFileResult settled = QuestionFile.Parse(
                string.Join("\r\n", head.Concat(new[] { "B", "A", "AB", "O", "A: B" })), "blood.txt");
            Check.True(settled.IsValid, "letter and text");
            Check.Equal(AnswerChoice.A, settled.Question.Correct, "choice A");

            // A lower-case letter is still a letter.
            QuestionFileResult lower = QuestionFile.Parse(
                string.Join("\r\n", head.Concat(new[] { "Zero", "One", "Two", "Three", "c" })), "n.txt");
            Check.Equal(AnswerChoice.C, lower.Question.Correct, "letter c");
        }

        [Test]
        public static void FileNamesWithASecondNumberStillFindTheirQuestion()
        {
            Func<string, QuestionFileResult> load = path => QuestionFile.Parse(
                "T\r\nQ\r\n\r\n\r\nw\r\nx\r\ny\r\nz\r\nw", path);

            // The show's number comes first and a title with a number follows: "3 - Area 88".
            var titles = new List<string>();
            for (int i = 1; i <= 15; i++)
            {
                titles.Add(i == 3 ? "C:\\q\\3 - Area 88.txt" : "C:\\q\\" + i + " - Title.txt");
            }

            titles.Reverse();
            ImportPlan plan = QuestionImport.Plan(titles, 15, load);
            for (int i = 0; i < 15; i++)
            {
                Check.True(
                    Path.GetFileName(plan.Slots[i].SourcePath).StartsWith((i + 1) + " ", StringComparison.Ordinal),
                    "file " + (i + 1) + " in place " + (i + 1));
            }

            // A year in front and the question number last: "2026 Question 3".
            var years = new List<string>();
            for (int i = 15; i >= 1; i--)
            {
                years.Add("C:\\q\\2026 Question " + i + ".txt");
            }

            plan = QuestionImport.Plan(years, 15, load);
            for (int i = 0; i < 15; i++)
            {
                Check.Equal("2026 Question " + (i + 1) + ".txt", Path.GetFileName(plan.Slots[i].SourcePath), "place " + (i + 1));
            }

            // Two files for one question number: one is used for that question, the other is left out and named.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 2 old.txt", "C:\\q\\Question 2 new.txt" }, 15, load);
            Check.Equal("Question 2 new.txt", Path.GetFileName(plan.Slots[1].SourcePath), "question 2");
            Check.Equal(1, plan.Slots.Count(s => s != null), "nothing else is touched");
            Check.Sequence(new[] { "C:\\q\\Question 2 old.txt" }, plan.Skipped, "the other one is left out");
            Check.Contains("Question 2 old.txt", plan.EarlierNote(), "and the remark names it");
        }

        [Test]
        public static void AFileGoesToTheQuestionItsNameSays()
        {
            Func<string, QuestionFileResult> load = path => QuestionFile.Parse(
                "T\r\nQ\r\n\r\n\r\nw\r\nx\r\ny\r\nz\r\nw", path);
            Func<string, int> placeOf = name =>
            {
                ImportPlan one = QuestionImport.Plan(new[] { "C:\\q\\" + name }, 15, load);
                for (int i = 0; i < 15; i++)
                {
                    if (one.Slots[i] != null)
                    {
                        return i + 1;
                    }
                }

                return 0;
            };

            // The number after "Question" or "Q" counts, whatever else the name holds.
            Check.Equal(3, placeOf("Question 3 v2.txt"), "a second version");
            Check.Equal(1, placeOf("Question 1 (2).txt"), "a second download");
            Check.Equal(3, placeOf("Question 3 - Copy (2).txt"), "a copy of a copy");
            Check.Equal(6, placeOf("Question 6 (Level 2).txt"), "the level in brackets");
            Check.Equal(12, placeOf("2026 show Q12 final.txt"), "Q and a number");
            Check.Equal(5, placeOf("question_05.txt"), "underscore and a leading zero");

            // Without the word, a number at the start of the name comes before a later one.
            Check.Equal(4, placeOf("4 - Final Fantasy 7.txt"), "number in front, title with a number");
            Check.Equal(3, placeOf("3 - Apollo 13.txt"), "number in front, later number in range");
            Check.Equal(5, placeOf("05 - Top 10 anime.txt"), "number in front with a zero");
            Check.Equal(9, placeOf("Round two - 9.txt"), "number at the end");
            Check.Equal(1, placeOf("Final.txt"), "no number: the first free question");

            // One file without a number among fourteen with one: it takes the place that is left.
            var set = Enumerable.Range(1, 14).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
            set.Add("C:\\q\\Final Question.txt");
            ImportPlan plan = QuestionImport.Plan(set, 15, load);
            for (int i = 0; i < 14; i++)
            {
                Check.Equal("Question " + (i + 1).ToString("00") + ".txt", Path.GetFileName(plan.Slots[i].SourcePath), "question " + (i + 1));
            }

            Check.Equal("Final Question.txt", Path.GetFileName(plan.Slots[14].SourcePath), "the last question");
            Check.Contains("Final Question.txt", plan.EarlierNote(), "the remark says where the odd file went");
            Check.Contains("Question 15", plan.EarlierNote(), "and names the question");

            // A number written as a word: the same.
            set = Enumerable.Range(1, 15).Where(i => i != 9).Select(i => "C:\\q\\Question " + i + ".txt").ToList();
            set.Add("C:\\q\\Question nine.txt");
            plan = QuestionImport.Plan(set, 15, load);
            Check.Equal("Question nine.txt", Path.GetFileName(plan.Slots[8].SourcePath), "question 9");
            Check.Equal("Question 10.txt", Path.GetFileName(plan.Slots[9].SourcePath), "question 10 stays 10");

            // A sixteenth file that is no part of the set is left out; the fifteen keep their places.
            foreach (string spare in new[] { "Bonus question.txt", "Question 1 (2).txt", "Question 07 - Copy.txt" })
            {
                set = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
                set.Add("C:\\q\\" + spare);
                plan = QuestionImport.Plan(set, 15, load);
                for (int i = 0; i < 15; i++)
                {
                    Check.Equal("Question " + (i + 1).ToString("00") + ".txt", Path.GetFileName(plan.Slots[i].SourcePath), spare + ": question " + (i + 1));
                }

                Check.Sequence(new[] { "C:\\q\\" + spare }, plan.Skipped, spare + " is left out");
                Check.Contains(spare, plan.EarlierNote(), spare + " is named in the remark");
            }

            // Full-width digits are digits.
            Check.Equal(12, placeOf("Question \uFF11\uFF12.txt"), "full-width digits after the word");
            Check.Equal(7, placeOf("\uFF10\uFF17 - title.txt"), "full-width digits in front");

            // A number that is no question of the game is no question number.
            Check.Equal(1, placeOf("Question 16.txt"), "sixteen: the first free question");
            Check.Equal(1, placeOf("Question 0.txt"), "a single file numbered 0: the first free question");
            Check.Equal(1, placeOf("Question 99999999999999999999.txt"), "a number far too large");
            set = Enumerable.Range(1, 14).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
            set.Add("C:\\q\\Question 16.txt");
            plan = QuestionImport.Plan(set, 15, load);
            Check.Equal("Question 16.txt", Path.GetFileName(plan.Slots[14].SourcePath), "sixteen takes the place that is left");
            Check.Contains("no question number from 1 to 15", plan.EarlierNote(), "and the remark says why");

            // A set that counts from 0: every file is taken one higher, and the remark says so.
            set = Enumerable.Range(0, 15).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
            plan = QuestionImport.Plan(set, 15, load);
            for (int i = 0; i < 15; i++)
            {
                Check.Equal("Question " + i.ToString("00") + ".txt", Path.GetFileName(plan.Slots[i].SourcePath), "counted from 0, question " + (i + 1));
            }

            Check.Contains("start at 0", plan.EarlierNote(), "the remark says the names count from 0");
            Check.Equal(0, plan.Skipped.Count, "nothing is left out");

            // Three of such a set.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Q2.txt", "C:\\q\\Q0.txt", "C:\\q\\Q1.txt" }, 15, load);
            Check.Equal("Q0.txt", Path.GetFileName(plan.Slots[0].SourcePath), "Q0 is question 1");
            Check.Equal("Q2.txt", Path.GetFileName(plan.Slots[2].SourcePath), "Q2 is question 3");

            // A practice question numbered 0 next to the full set 1 to 15: the set stays as numbered.
            set = Enumerable.Range(0, 16).Select(i => "C:\\q\\Question " + i + ".txt").ToList();
            plan = QuestionImport.Plan(set, 15, load);
            for (int i = 0; i < 15; i++)
            {
                Check.Equal("Question " + (i + 1) + ".txt", Path.GetFileName(plan.Slots[i].SourcePath), "one to fifteen, question " + (i + 1));
            }

            Check.Sequence(new[] { "C:\\q\\Question 0.txt" }, plan.Skipped, "the practice question is left out");
            Check.False(plan.EarlierNote().Contains("start at 0"), "and nothing is said about counting from 0");

            // Episode and question number: the reading that gives every file a number of its own is used.
            set = Enumerable.Range(1, 15).Select(i => "C:\\q\\12-" + i.ToString("00") + ".txt").ToList();
            plan = QuestionImport.Plan(set, 15, load);
            for (int i = 0; i < 15; i++)
            {
                Check.Equal("12-" + (i + 1).ToString("00") + ".txt", Path.GetFileName(plan.Slots[i].SourcePath), "episode 12, question " + (i + 1));
            }

            // Files named after their topics: a number in one or two titles is not a question number.
            string[] topics =
            {
                "Akira.txt", "Bleach.txt", "Cowboy Bebop.txt", "Death Note.txt", "Evangelion.txt", "Final Fantasy 7.txt",
                "Gundam.txt", "Haikyu.txt", "Inuyasha.txt", "JoJo.txt", "Kill la Kill.txt", "Lupin.txt", "Monster.txt",
                "Naruto.txt", "Persona 5.txt"
            };
            plan = QuestionImport.Plan(topics.Reverse().Select(t => "C:\\q\\" + t), 15, load);
            for (int i = 0; i < 15; i++)
            {
                Check.Equal(topics[i], Path.GetFileName(plan.Slots[i].SourcePath), "name order, place " + (i + 1));
            }

            // Such a batch is no longer taken without a word: nothing else says why the files stand in this order.
            Check.Equal(InNameOrderCounts, plan.EarlierNote(), "the remark for topics");
        }

        [Test]
        public static void AFewFilesWithoutNumbersOnlyGoWhereNoFileIsYet()
        {
            Func<string, QuestionFileResult> load = path => QuestionFile.Parse(
                "T\r\nQ\r\n\r\n\r\nw\r\nx\r\ny\r\nz\r\nw", path);
            var full = Enumerable.Repeat(true, 15).ToArray();

            // The list is full: a file whose name says nothing is not put anywhere, and the remark says so.
            ImportPlan plan = QuestionImport.Plan(new[] { "C:\\q\\Final.txt" }, 15, load, full);
            Check.Equal(0, plan.Slots.Count(s => s != null), "nothing is replaced");
            Check.Sequence(new[] { "C:\\q\\Final.txt" }, plan.Skipped, "the file is left out");
            Check.Contains("Browse", plan.EarlierNote(), "the remark says what to do");

            // A named file still replaces its question.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 3 v2.txt" }, 15, load, full);
            Check.Equal("Question 3 v2.txt", Path.GetFileName(plan.Slots[2].SourcePath), "question 3");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // Questions 1 to 5 are there: three more files go to 6, 7 and 8.
            bool[] five = Enumerable.Range(0, 15).Select(i => i < 5).ToArray();
            plan = QuestionImport.Plan(new[] { "C:\\q\\c.txt", "C:\\q\\a.txt", "C:\\q\\b.txt" }, 15, load, five);
            Check.Equal("a.txt", Path.GetFileName(plan.Slots[5].SourcePath), "question 6");
            Check.Equal("c.txt", Path.GetFileName(plan.Slots[7].SourcePath), "question 8");
            Check.Equal(3, plan.Slots.Count(s => s != null), "three files");

            // One free question, two files: the first in name order gets it.
            bool[] oneFree = Enumerable.Range(0, 15).Select(i => i != 8).ToArray();
            plan = QuestionImport.Plan(new[] { "C:\\q\\b.txt", "C:\\q\\a.txt" }, 15, load, oneFree);
            Check.Equal("a.txt", Path.GetFileName(plan.Slots[8].SourcePath), "question 9");
            Check.Sequence(new[] { "C:\\q\\b.txt" }, plan.Skipped, "the other is left out");

            // A complete set replaces the list whatever it held.
            List<string> fifteen = Enumerable.Range(0, 15).Select(i => "C:\\q\\" + (char)('a' + i) + ".txt").ToList();
            plan = QuestionImport.Plan(fifteen, 15, load, full);
            Check.Equal(15, plan.Slots.Count(s => s != null), "all fifteen questions");
            Check.Equal("o.txt", Path.GetFileName(plan.Slots[14].SourcePath), "in name order");
        }

        [Test]
        public static void AnImportBatchIsAssignedToTheRightQuestions()
        {
            const string good = "T\nQ\n\n\nOsaka\nKyoto\nNara\nKamakura\nB\n";
            Func<string, QuestionFileResult> load = path =>
                QuestionFile.Parse(path.IndexOf("topic", StringComparison.OrdinalIgnoreCase) >= 0 ? "One\nTwo\nThree" : good, path);

            // Two numbered files go to their own questions and leave the rest alone.
            ImportPlan two = QuestionImport.Plan(new[] { @"C:\q\Question 13.txt", @"C:\q\Question 12.txt" }, 15, load);
            Check.Equal(15, two.Slots.Count, "one slot per question");
            Check.True(two.Slots[11] != null && two.Slots[11].SourcePath.EndsWith("Question 12.txt"), "question 12");
            Check.True(two.Slots[12] != null && two.Slots[12].SourcePath.EndsWith("Question 13.txt"), "question 13");
            Check.Equal(2, two.Slots.Count(s => s != null), "nothing else is touched");
            Check.Equal(string.Empty, two.EarlierNote(), "no remark");

            // Names without usable numbers fill the questions from the top in name order.
            ImportPlan named = QuestionImport.Plan(new[] { @"C:\q\bravo.txt", @"C:\q\alpha.txt" }, 15, load);
            Check.True(named.Slots[0].SourcePath.EndsWith("alpha.txt") && named.Slots[1].SourcePath.EndsWith("bravo.txt"), "name order from question 1");

            // Sixteen files as the earlier version needed: the topic file is left out.
            var sixteen = new List<string> { @"C:\q\Topics.txt" };
            for (int i = 15; i >= 1; i--)
            {
                sixteen.Add(@"C:\q\Question " + i + ".txt");
            }

            ImportPlan old = QuestionImport.Plan(sixteen, 15, load);
            Check.True(old.Slots.All(s => s != null && s.IsValid), "fifteen usable questions");
            Check.True(old.Slots[6].SourcePath.EndsWith("Question 7.txt"), "in question order");
            Check.Sequence(new[] { @"C:\q\Topics.txt" }, old.Skipped, "the topic file is skipped");
            Check.Contains("Topics.txt", old.EarlierNote(), "and named in the remark");

            // Too many question files: the first fifteen in name order.
            var twenty = new List<string>();
            for (int i = 1; i <= 20; i++)
            {
                twenty.Add(@"C:\q\Q" + i + ".txt");
            }

            ImportPlan many = QuestionImport.Plan(twenty, 15, load);
            Check.True(many.Slots[14].SourcePath.EndsWith("Q15.txt"), "first fifteen");
            Check.Equal(5, many.Skipped.Count, "five left out");
            Check.Contains("20 files", many.EarlierNote(), "remark");

            // The same file chosen twice counts once.
            ImportPlan twice = QuestionImport.Plan(new[] { @"C:\q\Q1.txt", @"c:\Q\q1.TXT" }, 15, load);
            Check.Equal(1, twice.Slots.Count(s => s != null), "duplicates are dropped");
        }

        [Test]
        public static void ChoicesAreShownWithTheirLetters()
        {
            var plain = new Question("T", new[] { "Q", "", "" }, new[] { "Osaka", "Kyoto", "Nara", "D.Gray-man" }, AnswerChoice.B, "f.txt");
            Check.False(plain.ChoicesCarryLetters, "plain choices");
            Check.Equal("A: Osaka", plain.ChoiceLabel(AnswerChoice.A), "letter added");
            Check.Equal("D: D.Gray-man", plain.ChoiceLabel(AnswerChoice.D), "a title that starts with its own letter still gets one");

            var lettered = new Question("T", new[] { "Q", "", "" }, new[] { "A: Osaka", "b. Kyoto", "C) Nara", "D - Kamakura" }, AnswerChoice.B, "f.txt");
            Check.True(lettered.ChoicesCarryLetters, "lettered choices");
            Check.Equal("b. Kyoto", lettered.ChoiceLabel(AnswerChoice.B), "shown as written");
        }

        [Test]
        public static void TheAnswerLineMayCarryOrLackTheLetterOfItsChoice()
        {
            QuestionFileResult a = QuestionFile.Parse("T\nQ\n\n\nOsaka\nKyoto\nNara\nKamakura\nB: Kyoto\n", "a.txt");
            Check.True(a.IsValid, "lettered answer, plain choices");
            Check.Equal(AnswerChoice.B, a.Question.Correct, "choice B");

            QuestionFileResult b = QuestionFile.Parse("T\nQ\n\n\nA: Osaka\nB: Kyoto\nC: Nara\nD: Kamakura\nnara\n", "b.txt");
            Check.True(b.IsValid, "plain answer, lettered choices");
            Check.Equal(AnswerChoice.C, b.Question.Correct, "choice C");

            QuestionFileResult c = QuestionFile.Parse("T\nQ\n\n\nOsaka\nKyoto\nNara\nKamakura\nTokyo\n", "c.txt");
            Check.False(c.IsValid, "an answer that is none of the choices");
            Check.False(string.Join(" ", c.Errors).Contains("Tokyo"), "the message does not repeat the answer line");
        }

        [Test]
        public static void ALetterAndATextThatDisagreeAreRefused()
        {
            const string plain = "T\nQ\n\n\nKyoto\nOsaka\nNara\nKamakura\n";
            const string lettered = "T\nQ\n\n\nA: Kyoto\nB: Osaka\nC: Nara\nD: Kamakura\n";
            foreach (string answer in new[] { "B: Kyoto", "C) Kyoto", "d. kyoto", "B - Kyoto" })
            {
                foreach (string body in new[] { plain, lettered })
                {
                    QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                    Check.False(result.IsValid, answer + ": the letter says one choice, the text another");
                    Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, answer + ": kind");
                    Check.False(result.Errors[0].Contains("Kyoto"), answer + ": the message does not repeat the answer");
                }
            }

            // The letter and the text of the same choice are fine, in any dress.
            foreach (string answer in new[] { "A: Kyoto", "a) kyoto", "A. Kyoto", "A - Kyoto" })
            {
                foreach (string body in new[] { plain, lettered })
                {
                    QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                    Check.True(result.IsValid, answer + " agrees");
                    Check.Equal(AnswerChoice.A, result.Question.Correct, answer + ": choice A");
                }
            }
        }

        [Test]
        public static void TheAnswerLineIsReadTheWayPeopleWriteIt()
        {
            const string body = "T\nQ\n\n\nKyoto\nOsaka\nNara\nKamakura\n";
            var readings = new Dictionary<string, AnswerChoice>
            {
                { "(b)", AnswerChoice.B }, { "(B)", AnswerChoice.B }, { "[C]", AnswerChoice.C }, { "d)", AnswerChoice.D },
                { "Choice B", AnswerChoice.B }, { "option c", AnswerChoice.C }, { "Answer: (D)", AnswerChoice.D },
                { "Answer: Kyoto", AnswerChoice.A }, { "Correct answer - Osaka", AnswerChoice.B },
                { "The answer is Nara", AnswerChoice.C }, { "answer = kamakura", AnswerChoice.D },
                { "Kyoto.", AnswerChoice.A }, { "\"Osaka\"", AnswerChoice.B }, { "\u201CNara\u201D", AnswerChoice.C },
                { "Answer: \"Kamakura\".", AnswerChoice.D }
            };
            foreach (KeyValuePair<string, AnswerChoice> reading in readings)
            {
                QuestionFileResult result = QuestionFile.Parse(body + reading.Key, "x.txt");
                Check.True(result.IsValid, reading.Key + " is understood: " + string.Join(" ", result.Errors));
                Check.Equal(reading.Value, result.Question.Correct, reading.Key);
            }

            // What is still not a choice stays refused.
            foreach (string answer in new[] { "2", "Tokyo", "Answer:", "E", "B or C", "Kyoto and Osaka" })
            {
                Check.False(QuestionFile.Parse(body + answer, "x.txt").IsValid, answer + " is not a choice");
            }

            // A choice whose text reads like one of these forms: the line then names one choice by its text
            // and another by its letter, and that is not guessed at ...
            QuestionFileResult own = QuestionFile.Parse("T\nQ\n\n\nOption B\nOption A\nNeither\nBoth\nOption B", "x.txt");
            Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, own.Problems, "the text of one choice, the letter of another");

            // ... unless both readings name the same choice.
            QuestionFileResult same = QuestionFile.Parse("T\nQ\n\n\nOption A\nOption B\nNeither\nBoth\nOption B", "x.txt");
            Check.True(same.IsValid, "text and letter of the same choice");
            Check.Equal(AnswerChoice.B, same.Question.Correct, "choice B");

            // A dressed-up letter that is also the text of another choice is as unclear as a bare one.
            QuestionFileResult unclear = QuestionFile.Parse("T\nQ\n\n\nB\nA\nAB\nO\n(B)", "x.txt");
            Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, unclear.Problems, "letter or text");
        }

        [Test]
        public static void AFileThatIsNotPlainTextSaysSo()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Func<string, byte[], QuestionFileResult> load = (name, bytes) =>
                {
                    string path = Path.Combine(folder, name);
                    File.WriteAllBytes(path, bytes);
                    return QuestionFile.Load(path);
                };
                Func<byte[], byte[]> padded = start => start.Concat(new byte[600]).ToArray();

                QuestionFileResult word = load("Question 01.docx", padded(new byte[] { 0x50, 0x4B, 0x03, 0x04, 0x14, 0x00 }));
                Check.Sequence(new[] { QuestionFileProblem.NotPlainText }, word.Problems, "a Word document");
                Check.Contains("Word document", word.Errors[0], "says what it looks like");
                Check.Contains("Plain Text", word.Errors[0], "and what to do");

                QuestionFileResult oldWord = load("old.doc", padded(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }));
                Check.Sequence(new[] { QuestionFileProblem.NotPlainText }, oldWord.Problems, "an old Word document");

                QuestionFileResult rich = load("rich.rtf", Encoding.ASCII.GetBytes("{\\rtf1\\ansi Topic\\par Question\\par }"));
                Check.Sequence(new[] { QuestionFileProblem.NotPlainText }, rich.Problems, "a Rich Text document");
                Check.Contains("Rich Text", rich.Errors[0], "says what it looks like");

                QuestionFileResult picture = load("picture.txt", padded(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
                Check.Sequence(new[] { QuestionFileProblem.NotPlainText }, picture.Problems, "a picture with a .txt name");

                var noise = new byte[2000];
                for (int i = 0; i < noise.Length; i++)
                {
                    noise[i] = (byte)(i * 37 % 7 == 0 ? 0 : 1 + i * 31 % 250);
                }

                Check.Sequence(new[] { QuestionFileProblem.NotPlainText }, load("noise.txt", noise).Problems, "bytes that are no text");

                // Text saved two bytes a character is text, with or without the mark that says so.
                const string good = "Topic\r\nQuestion\r\n\r\n\r\nKyoto\r\nOsaka\r\nNara\r\nKamakura\r\nKyoto\r\n";
                Check.True(load("marked.txt", Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(good)).ToArray()).IsValid, "UTF-16 with its mark");
                QuestionFileResult bare = load("bare.txt", Encoding.Unicode.GetBytes(good));
                Check.True(bare.IsValid, "UTF-16 without its mark: " + string.Join(" ", bare.Errors));
                Check.Equal("Topic", bare.Question.Topic, "and read correctly");
                Check.True(load("bare-be.txt", Encoding.BigEndianUnicode.GetBytes(good)).IsValid, "big-endian UTF-16 without its mark");
                Check.True(load("plain.txt", Encoding.UTF8.GetBytes(good)).IsValid, "plain text stays plain text");
                Check.True(
                    load("padded.txt", Encoding.UTF8.GetBytes(good).Concat(new byte[2000]).ToArray()).IsValid,
                    "text followed by zero bytes is still that text");
                Check.False(load("zeros.txt", new byte[500]).IsValid, "a file of zero bytes only is no question");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void AFileInAVeryDeepFolderIsRead()
        {
            // Windows turns down paths of 260 characters and more unless they are written in a special way.
            string root = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            string deep = root;
            while (deep.Length < 300)
            {
                deep = Path.Combine(deep, "a folder with a rather long name " + deep.Length);
            }

            string file = Path.Combine(deep, "Question 01.txt");
            Check.True(file.Length > 260, "the path is long (" + file.Length + " characters)");
            Directory.CreateDirectory(@"\\?\" + deep);
            try
            {
                File.WriteAllText(@"\\?\" + file, "Topic\nQuestion\n\n\nKyoto\nOsaka\nNara\nKamakura\nKyoto\n");
                QuestionFileResult loaded = QuestionFile.Load(file);
                Check.True(loaded.IsValid, "read: " + string.Join(" ", loaded.Errors));
                Check.Equal(file, loaded.SourcePath, "the path is reported as it was given");
                Check.Equal(@"C:\short\file.txt", QuestionFile.ForFileAccess(@"C:\short\file.txt"), "short paths are left alone");
                Check.Sequence(
                    new[] { QuestionFileProblem.NotFound },
                    QuestionFile.Load(Path.Combine(deep, "missing.txt")).Problems,
                    "a file that is not there is still not found");
            }
            finally
            {
                Directory.Delete(@"\\?\" + root, true);
            }
        }

        [Test]
        public static void ProblemsAreReportedInPlainWords()
        {
            QuestionFileResult empty = QuestionFile.Parse(string.Empty, "x");
            Check.False(empty.IsValid, "empty file");
            Check.Contains("empty", empty.Errors[0], "empty file message");

            QuestionFileResult shortFile = QuestionFile.Parse("Topic\nQuestion\nA\nB\nC\nD\nA", "x");
            Check.False(shortFile.IsValid, "short file");
            Check.Contains("7 lines", shortFile.Errors[0], "short file message");
            Check.Contains("needs 9", shortFile.Errors[0], "short file message");

            QuestionFileResult noMatch = QuestionFile.Parse("Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nEcho", "x");
            Check.False(noMatch.IsValid, "answer not among the choices");
            Check.Contains("Line 9", noMatch.Errors[0], "no match message");
            Check.False(noMatch.Errors[0].Contains("Echo"), "the message keeps the answer line to itself");

            QuestionFileResult blankChoice = QuestionFile.Parse("Topic\nQuestion\n\n\nAlpha\nBravo\n\nDelta\nAlpha", "x");
            Check.False(blankChoice.IsValid, "blank choice");
            Check.Contains("choice C", blankChoice.Errors[0], "blank choice message");
            Check.Contains("Line 7", blankChoice.Errors[0], "blank choice line number");

            QuestionFileResult blankQuestion = QuestionFile.Parse("Topic\n\n\n\nAlpha\nBravo\nCharlie\nDelta\nAlpha", "x");
            Check.False(blankQuestion.IsValid, "blank question");
            Check.Contains("Lines 2 to 4", blankQuestion.Errors[0], "blank question message");

            QuestionFileResult blankAnswer = QuestionFile.Parse("Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\n\nextra", "x");
            Check.False(blankAnswer.IsValid, "blank answer");
            Check.Contains("Line 9", blankAnswer.Errors[0], "blank answer message");

            QuestionFileResult ambiguous = QuestionFile.Parse("Topic\nQuestion\n\n\nAlpha\nAlpha\nCharlie\nDelta\nAlpha", "x");
            Check.False(ambiguous.IsValid, "duplicate correct answer");
            Check.Contains("more than one", ambiguous.Errors[0], "ambiguous message");

            QuestionFileResult duplicateWrong = QuestionFile.Parse("Topic\nQuestion\n\n\nAlpha\nBravo\nBravo\nDelta\nAlpha", "x");
            Check.True(duplicateWrong.IsValid, "duplicate wrong answers still load");
            Check.Equal(1, duplicateWrong.Warnings.Count, "duplicate warning");

            QuestionFileResult blankTopic = QuestionFile.Parse("\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nAlpha", "x");
            Check.True(blankTopic.IsValid, "a blank topic still loads");
            Check.Contains("topic", blankTopic.Warnings[0], "blank topic warning");
        }

        [Test]
        public static void EveryProblemCarriesItsKind()
        {
            Func<string, QuestionFileProblem[]> kinds = text =>
            {
                QuestionFileResult result = QuestionFile.Parse(text, "x");
                Check.Equal(result.Errors.Count, result.Problems.Count, "one kind for each sentence");
                Check.Equal(result.Problems.Count == 0, result.IsValid, "usable exactly when there is no problem");
                return result.Problems.ToArray();
            };

            Check.Sequence(new[] { QuestionFileProblem.Empty }, kinds(string.Empty), "empty file");
            Check.Sequence(new[] { QuestionFileProblem.Empty }, kinds("\r\n \r\n"), "only blank lines");
            Check.Sequence(new[] { QuestionFileProblem.TooFewLines }, kinds("Topic\nQuestion\nA\nB\nC\nD\nA"), "short file");
            Check.Sequence(
                new[] { QuestionFileProblem.NoQuestionText },
                kinds("Topic\n\n\n\nAlpha\nBravo\nCharlie\nDelta\nAlpha"),
                "no question text");
            Check.Sequence(
                new[] { QuestionFileProblem.ChoiceABlank },
                kinds("Topic\nQuestion\n\n\n\nBravo\nCharlie\nDelta\nBravo"),
                "choice A");
            Check.Sequence(
                new[] { QuestionFileProblem.ChoiceBBlank },
                kinds("Topic\nQuestion\n\n\nAlpha\n\nCharlie\nDelta\nAlpha"),
                "choice B");
            Check.Sequence(
                new[] { QuestionFileProblem.ChoiceCBlank },
                kinds("Topic\nQuestion\n\n\nAlpha\nBravo\n\nDelta\nAlpha"),
                "choice C");
            Check.Sequence(
                new[] { QuestionFileProblem.ChoiceDBlank },
                kinds("Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\n\nAlpha"),
                "choice D");
            Check.Sequence(
                new[] { QuestionFileProblem.NoAnswer },
                kinds("Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\n\nextra"),
                "no answer");
            Check.Sequence(
                new[] { QuestionFileProblem.AnswerUnclear },
                kinds("Topic\nQuestion\n\n\nAlpha\nAlpha\nCharlie\nDelta\nAlpha"),
                "two choices fit the answer");
            Check.Sequence(
                new[] { QuestionFileProblem.AnswerUnclear },
                kinds("Topic\nQuestion\n\n\nD\nC\nB\nA\nA"),
                "a letter that is also the text of a choice");
            Check.Sequence(
                new[] { QuestionFileProblem.AnswerNotAChoice },
                kinds("Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nEcho"),
                "none of the choices");
            Check.Sequence(
                new[] { QuestionFileProblem.ChoiceBBlank, QuestionFileProblem.ChoiceDBlank, QuestionFileProblem.NoAnswer },
                kinds("Topic\nQuestion\n\n\nAlpha\n\nCharlie\n\n\nextra"),
                "several problems, in the order of the sentences");
            Check.Sequence(
                new QuestionFileProblem[0],
                kinds("Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nAlpha"),
                "a good file has none");

            string nowhere = Path.Combine(Path.GetTempPath(), "omhs no such folder 5f3a", "nothing.txt");
            Check.Sequence(new[] { QuestionFileProblem.NotFound }, QuestionFile.Load(nowhere).Problems, "a file that is not there");
            Check.Sequence(new[] { QuestionFileProblem.NoFileChosen }, QuestionFile.Load("  ").Problems, "no file named");
            Check.Sequence(new[] { QuestionFileProblem.NoFileChosen }, QuestionFile.Load(null).Problems, "no file at all");
        }

        [Test]
        public static void TheRemarkNamesOnlyAFewLeftOutFiles()
        {
            const string good = "T\nQ\n\n\nOsaka\nKyoto\nNara\nKamakura\nB\n";
            Func<string, QuestionFileResult> load = path => QuestionFile.Parse(good, path);
            var sixty = new List<string>();
            for (int i = 1; i <= 60; i++)
            {
                sixty.Add(@"C:\q\A rather long name for a question file, number " + i + ".txt");
            }

            ImportPlan plan = QuestionImport.Plan(sixty, 15, load);
            Check.Equal(45, plan.Skipped.Count, "forty-five left out");
            Check.Contains("60 files", plan.EarlierNote(), "how many were chosen");
            Check.Contains("number 16.txt", plan.EarlierNote(), "the first left-out file is named");
            Check.Contains("number 20.txt", plan.EarlierNote(), "the fifth left-out file is named");
            Check.False(plan.EarlierNote().Contains("number 21.txt"), "the sixth is not");
            Check.Contains("and 40 more", plan.EarlierNote(), "the rest are counted");
            Check.True(plan.EarlierNote().Length < 500, "the remark stays short (" + plan.EarlierNote().Length + " characters)");

            // Up to five left-out files are all named.
            ImportPlan twenty = QuestionImport.Plan(sixty.Take(20), 15, load);
            Check.Contains("number 20.txt", twenty.EarlierNote(), "all five named");
            Check.False(twenty.EarlierNote().Contains(" more"), "nothing left to count");
        }

        [Test]
        public static void AShiftedFileIsCaught()
        {
            // A stray blank first line shifts everything down by one, so line 9 no longer names a choice.
            QuestionFileResult shifted = QuestionFile.Parse("\r\n" + OriginalFormat, "x");
            Check.False(shifted.IsValid, "shifted file");
        }

        [Test]
        public static void DecodesCommonTextEncodings()
        {
            string text = "Pokémon ¥1,000 アニメ";
            Check.Equal(text, QuestionFile.Decode(Encoding.UTF8.GetBytes(text)), "UTF-8 without a byte order mark");
            Check.Equal(text, QuestionFile.Decode(WithPreamble(new UTF8Encoding(true), text)), "UTF-8 with a byte order mark");
            Check.Equal(text, QuestionFile.Decode(WithPreamble(Encoding.Unicode, text)), "UTF-16 little endian");
            Check.Equal(text, QuestionFile.Decode(WithPreamble(Encoding.BigEndianUnicode, text)), "UTF-16 big endian");
            Check.Equal(text, QuestionFile.Decode(WithPreamble(new UTF32Encoding(false, true), text)), "UTF-32");
            Check.Equal(string.Empty, QuestionFile.Decode(new byte[0]), "empty");
            Check.Equal(string.Empty, QuestionFile.Decode(null), "null");

            // Not valid UTF-8: falls back to the Windows ANSI code page instead of showing replacement marks.
            byte[] ansi = { (byte)'P', (byte)'o', (byte)'k', 0xE9, (byte)'m', (byte)'o', (byte)'n' };
            string decoded = QuestionFile.Decode(ansi);
            Check.Equal(Encoding.Default.GetString(ansi), decoded, "ANSI fallback");
            Check.Equal(7, decoded.Length, "ANSI length");
            Check.False(decoded.Contains("\uFFFD"), "no replacement characters");
        }

        [Test]
        public static void LoadsFilesFromDiskAndNeverThrows()
        {
            string folder = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string good = Path.Combine(folder, "good.txt");
                File.WriteAllText(good, OriginalFormat, new UTF8Encoding(true));
                QuestionFileResult loaded = QuestionFile.Load(good);
                Check.True(loaded.IsValid, "good file: " + string.Join(" | ", loaded.Errors));
                Check.Equal("Anime Studios", loaded.Question.Topic, "topic survives the byte order mark");
                Check.Equal(good, loaded.Question.SourcePath, "source path");

                string unicode = Path.Combine(folder, "unicode.txt");
                File.WriteAllText(unicode, OriginalFormat, Encoding.Unicode);
                Check.True(QuestionFile.Load(unicode).IsValid, "UTF-16 file");

                QuestionFileResult missing = QuestionFile.Load(Path.Combine(folder, "missing.txt"));
                Check.False(missing.IsValid, "missing file");
                Check.Contains("could not be found", missing.Errors[0], "missing file message");

                Check.False(QuestionFile.Load(null).IsValid, "null path");
                Check.False(QuestionFile.Load("   ").IsValid, "blank path");
                Check.False(QuestionFile.Load(folder).IsValid, "a folder is not a question file");
                Check.False(QuestionFile.Load("C:\\bad<>|name?.txt").IsValid, "illegal path characters");

                string huge = Path.Combine(folder, "huge.txt");
                File.WriteAllBytes(huge, new byte[QuestionFile.MaximumFileBytes + 1]);
                QuestionFileResult tooBig = QuestionFile.Load(huge);
                Check.False(tooBig.IsValid, "oversized file");
                Check.Contains("too large", tooBig.Errors[0], "oversized file message");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public static void ImportOrderFollowsQuestionNumbers()
        {
            Check.Sequence(
                new[] { @"C:\q\Q1.txt", @"C:\q\Q2.txt", @"C:\q\Q10.txt" },
                QuestionImport.OrderForImport(new[] { @"C:\q\Q10.txt", @"C:\q\Q2.txt", @"C:\q\Q1.txt" }),
                "numbers in names");

            List<string> fifteen = Enumerable.Range(1, 15).Select(i => @"C:\show\Question " + i + ".txt").ToList();
            var shuffled = fifteen.OrderBy(p => p, StringComparer.Ordinal).ToList();
            Check.False(fifteen.SequenceEqual(shuffled), "plain text order differs from question order");
            Check.Sequence(fifteen, QuestionImport.OrderForImport(shuffled), "fifteen files");

            List<string> padded = Enumerable.Range(1, 15).Select(i => @"C:\show\Q" + i.ToString("00") + ".txt").ToList();
            Check.Sequence(padded, QuestionImport.OrderForImport(padded.AsEnumerable().Reverse()), "zero padded");

            Check.Sequence(
                new[] { "Question 1 v2.txt", "Question 3 v2.txt", "Question 12 v2.txt" },
                QuestionImport.OrderForImport(new[] { "Question 3 v2.txt", "Question 12 v2.txt", "Question 1 v2.txt" }),
                "the same trailing number falls back to name order");

            Check.Sequence(
                new[] { "alpha.txt", "Bravo.txt", "charlie.txt" },
                QuestionImport.OrderForImport(new[] { "charlie.txt", "alpha.txt", "Bravo.txt" }),
                "names without numbers");

            Check.Equal(0, QuestionImport.OrderForImport(new string[0]).Count, "empty");
            Check.Throws<ArgumentNullException>(() => QuestionImport.OrderForImport(null), "null");
        }

        [Test]
        public static void NaturalOrderComparesNumbersByValue()
        {
            NaturalStringComparer c = NaturalStringComparer.Instance;
            Check.True(c.Compare("Q2", "Q10") < 0, "Q2 before Q10");
            Check.True(c.Compare("Q10", "Q2") > 0, "Q10 after Q2");
            Check.True(c.Compare("q2", "Q2a") < 0, "prefix first");
            Check.Equal(0, c.Compare("Q2", "Q2"), "equal");
            Check.True(c.Compare("Q02", "Q2") != 0, "different spellings are ordered consistently");
            Check.Equal(-c.Compare("Q02", "Q2"), c.Compare("Q2", "Q02"), "antisymmetric");
            Check.True(c.Compare(null, "a") < 0, "null first");
            Check.True(c.Compare("a", null) > 0, "null first (reversed)");
            Check.True(c.Compare("File 99999999999999999999999", "File 100000000000000000000000") < 0, "very long numbers");
        }

        private static byte[] WithPreamble(Encoding encoding, string text)
        {
            return encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray();
        }

        private static readonly Func<string, QuestionFileResult> AnyQuestion = path => QuestionFile.Parse(
            "T\r\nQ\r\n\r\n\r\nw\r\nx\r\ny\r\nz\r\nw", path);

        private static string NameIn(ImportPlan plan, int question)
        {
            QuestionFileResult slot = plan.Slots[question - 1];
            return slot == null ? null : Path.GetFileName(slot.SourcePath);
        }

        [Test]
        public static void TheReadmeExamplesOfTheNameAndAnswerRulesHold()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();

            // A "Q05" behind a year; a count behind the plural in a name that begins with a number.
            ImportPlan plan = QuestionImport.Plan(new[] { "C:\\q\\Anime Questions 2026 Q05.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Anime Questions 2026 Q05.txt", NameIn(plan, 5), "'Anime Questions 2026 Q05' is question 5");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one file");
            plan = QuestionImport.Plan(new[] { "C:\\q\\05 - Anime Questions 50.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("05 - Anime Questions 50.txt", NameIn(plan, 5), "'05 - Anime Questions 50' is question 5");

            // "Question 16" is left out, and the remark says so.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 16.txt" }, 15, AnyQuestion, full, listed);
            Check.True(plan.Slots.All(s => s == null), "'Question 16' is put with no question");
            Check.Equal("Question 16.txt", string.Join(", ", plan.Skipped.Select(Path.GetFileName)), "it is left out");
            Check.Contains("Question 16.txt", plan.EarlierNote(), "and the remark names it");

            // A file that begins with its number keeps it; two files that begin with the same number do not.
            plan = QuestionImport.Plan(new[] { "C:\\q\\4 - Final Fantasy 7.txt", "C:\\q\\Persona 5.txt" }, 15, AnyQuestion);
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 4), "'4 - Final Fantasy 7' is question 4");
            plan = QuestionImport.Plan(new[] { "C:\\q\\12-00.txt", "C:\\q\\12-03.txt" }, 15, AnyQuestion);
            Check.True(NameIn(plan, 12) == null, "'12-00' and '12-03' are not question 12");

            // A full-width letter on line 9, as a Japanese keyboard types it.
            QuestionFileResult wide = QuestionFile.Parse("T\nQ\n\n\nKyoto\nOsaka\nNara\nKobe\n\uFF22", "x.txt");
            Check.True(wide.IsValid, "a full-width B is the letter B: " + string.Join(" | ", wide.Errors));
            Check.Equal(AnswerChoice.B, wide.Question.Correct, "choice B");

            // Choices that were moved after they were lettered, and a single letter: the row says what to write instead.
            QuestionFileResult moved = QuestionFile.Parse("T\nQ\n\n\nB: Naruto\nA: Bleach\nD: One Piece\nC: Akira\nB", "x.txt");
            Check.False(moved.IsValid, "'B' is the second choice or the one lettered B");
            Check.Contains("copy the whole line of the correct choice to line 9", string.Join(" | ", moved.Errors), "the message says what to write");

            // A line of more than 1,000 characters.
            QuestionFileResult longLine = QuestionFile.Parse("T\n" + new string('x', 1001) + "\n\n\nKyoto\nOsaka\nNara\nKobe\nB", "x.txt");
            Check.False(longLine.IsValid, "a line of 1,001 characters");
            Check.Contains("a line can have 1,000 characters at most", string.Join(" | ", longLine.Errors), "the message gives the limit");
            Check.True(QuestionFile.Parse("T\n" + new string('x', 1000) + "\n\n\nKyoto\nOsaka\nNara\nKobe\nB", "x.txt").IsValid, "a line of 1,000 characters");
        }

        [Test]
        public static void ANumberAfterTheWordQuestionAlwaysCounts()
        {
            // The two examples of the README, imported together.
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\q\\Question 3 v2.txt", "C:\\q\\4 - Final Fantasy 7.txt" }, 15, AnyQuestion);
            Check.Equal("Question 3 v2.txt", NameIn(plan, 3), "question 3");
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 4), "question 4");
            Check.Equal(2, plan.Slots.Count(s => s != null), "two files");
            Check.Equal(
                "4 - Final Fantasy 7.txt was taken for Question 4 by the number it begins with, and not for Question 7 by the later number in its name.",
                plan.EarlierNote(), "the remark says which of the two numbers was taken");
            Check.False(plan.CompleteSet, "two files are not a complete set");

            // A title with a number next to a set of "Question" files: its 5 is not a second file for
            // Question 5. The file takes the question that is still free, and the remark says why.
            var files = new List<string>();
            for (int i = 1; i <= 15; i++)
            {
                if (i != 7)
                {
                    files.Add("C:\\q\\Question " + i.ToString("00") + ".txt");
                }
            }

            files.Add("C:\\q\\Persona 5.txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Equal("Question 05.txt", NameIn(plan, 5), "question 5 keeps its own file");
            Check.Equal("Persona 5.txt", NameIn(plan, 7), "the title goes to the free question");
            Check.Equal(0, plan.Skipped.Count, "nothing is left out");
            Check.Contains("Persona 5.txt has no question number of its own", plan.EarlierNote(), "the remark says why");
            Check.Contains("Question 7.", plan.EarlierNote(), "and where it went");

            // The numbers behind the names, without the files.
            Check.Sequence(
                new int?[] { 3, 4 },
                QuestionImport.QuestionNumbers(new[] { "Question 3 v2", "4 - Final Fantasy 7" }),
                "the README examples");
            Check.Sequence(
                new int?[] { 5, null, 6 },
                QuestionImport.QuestionNumbers(new[] { "Question 05", "Persona 5", "Q6 - Area 88" }),
                "a number after the word counts whatever follows it; the title's 5 is set aside");
            Check.Sequence(
                new int?[] { 12 },
                QuestionImport.QuestionNumbers(new[] { "12 - final round" }),
                "a single file with a number in front");
            Check.Sequence(
                new int?[] { null, 2 },
                QuestionImport.QuestionNumbers(new[] { "Anime", "Top 2" }),
                "one number among two names counts: half of them carry one");
            Check.Sequence(
                new int?[] { null, null, null },
                QuestionImport.QuestionNumbers(new[] { "Anime", "Manga", "Persona 5" }),
                "one number among three names is taken for part of a title");
            Check.Sequence(
                new int?[] { null, 3, null, 5 },
                QuestionImport.QuestionNumbers(new[] { "Anime", "3 Manga", "Games", "5 Music" }),
                "two numbers among four names count");
        }

        [Test]
        public static void ACompleteSetReplacesTheWholeList()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();

            // Fifteen files, two of them for Question 14 and none for Question 15.
            var files = new List<string>();
            for (int i = 1; i <= 14; i++)
            {
                files.Add("C:\\q\\Question " + i + ".txt");
            }

            files.Add("C:\\q\\Question 14 copy.txt");
            ImportPlan plan = QuestionImport.Plan(files, 15, AnyQuestion, full);
            Check.True(plan.CompleteSet, "fifteen files are a complete set");
            Check.True(plan.Slots[14] == null, "question 15 has no file");
            Check.Equal("Question 14.txt", NameIn(plan, 14), "the plainer name is used");
            Check.Sequence(new[] { "C:\\q\\Question 14 copy.txt" }, plan.Skipped, "the other one is left out");
            Check.Contains("No chosen file is for Question 15, which has no file now.", plan.EarlierNote(), "the remark says so");

            // Several questions without a file.
            files = new List<string>();
            for (int i = 1; i <= 15; i++)
            {
                files.Add("C:\\q\\Question " + (i <= 12 ? i : 12) + (i <= 12 ? string.Empty : " v" + i) + ".txt");
            }

            plan = QuestionImport.Plan(files, 15, AnyQuestion, full);
            Check.Contains("No chosen file is for Questions 13, 14 and 15, which have no file now.", plan.EarlierNote(), "three questions");
            Check.Equal(12, plan.Slots.Count(s => s != null), "twelve questions have a file");

            // A few files are not a complete set and leave the rest of the list alone.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 2.txt" }, 15, AnyQuestion, full);
            Check.False(plan.CompleteSet, "one file");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one question is replaced");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");
        }

        [Test]
        public static void AListCountedFromZeroKeepsCountingFromZero()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();

            // "Question 00" to "Question 14" are Questions 1 to 15 ...
            List<string> files = Enumerable.Range(0, 15).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
            ImportPlan plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.True(plan.CountedFromZero, "counted from 0");
            Check.Equal("Question 00.txt", NameIn(plan, 1), "question 1");
            Check.Equal("Question 14.txt", NameIn(plan, 15), "question 15");
            Check.Contains("start at 0", plan.EarlierNote(), "the remark says so");

            // ... and a corrected file that is added to that list later is taken one higher as well.
            plan = QuestionImport.Plan(new[] { "C:\\other\\Question 03 v2.txt" }, 15, AnyQuestion, full, null, true);
            Check.Equal("Question 03 v2.txt", NameIn(plan, 4), "question 4");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one file");
            Check.True(plan.CountedFromZero, "still counted from 0");
            Check.Contains("numbered from 0", plan.EarlierNote(), "the remark says which rule was used");

            // Not when the new files have a 15 among them: those count from 1.
            plan = QuestionImport.Plan(
                new[] { "C:\\other\\Question 15.txt", "C:\\other\\Question 03.txt" }, 15, AnyQuestion, full, null, true);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Question 15.txt", NameIn(plan, 15), "question 15");
            Check.False(plan.CountedFromZero, "counted from 1");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // Without such a list, "Question 03" is Question 3.
            plan = QuestionImport.Plan(new[] { "C:\\other\\Question 03 v2.txt" }, 15, AnyQuestion, full, null, false);
            Check.Equal("Question 03 v2.txt", NameIn(plan, 3), "question 3");
            Check.False(plan.CountedFromZero, "counted from 1");
        }

        [Test]
        public static void AFileThatIsAlreadyInTheListIsReadAgainWhereItStands()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question " + i + ".txt").ToArray();
            listed[6] = "C:\\q\\Question 2 extra.txt";

            // The file stands at Question 7 (put there with Browse...), whatever its name says.
            ImportPlan plan = QuestionImport.Plan(new[] { "c:\\Q\\question 2 EXTRA.txt" }, 15, AnyQuestion, full, listed);
            Check.True(plan.Slots[6] != null, "read again at question 7");
            Check.True(plan.Slots[1] == null, "question 2 is left alone");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one file");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // In a list that counts from 0 it stays where it is too, and no remark about the counting is needed.
            listed = Enumerable.Range(0, 15).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToArray();
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 03.txt" }, 15, AnyQuestion, full, listed, true);
            Check.Equal("Question 03.txt", NameIn(plan, 4), "question 4, where the list has it");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // A file the list holds for two questions is read again for the first of them.
            listed = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question " + i + ".txt").ToArray();
            listed[6] = "C:\\q\\Question 2.txt";
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 2.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Question 2.txt", NameIn(plan, 2), "question 2");
            Check.True(plan.Slots[6] == null, "question 7 is left alone");

            // Together with another file for the same question: one is used, and the remark does not
            // claim that the listed file is "named for" that question.
            listed = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question " + i + ".txt").ToArray();
            listed[6] = "C:\\q\\Final round.txt";
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\Final round.txt", "C:\\new\\Question 7.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal(1, plan.Slots.Count(s => s != null), "one file for question 7");
            Check.Equal(1, plan.Skipped.Count, "the other is left out");
            Check.Contains("2 of the chosen files are for Question 7", plan.EarlierNote(), "the remark");

            // A complete set does not look at the list.
            List<string> fifteen = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question " + i + ".txt").ToList();
            listed = fifteen.ToArray();
            listed[0] = fifteen[14];
            listed[14] = fifteen[0];
            plan = QuestionImport.Plan(fifteen, 15, AnyQuestion, full, listed);
            Check.Equal("Question 1.txt", NameIn(plan, 1), "question 1 by its name");
            Check.Equal("Question 15.txt", NameIn(plan, 15), "question 15 by its name");
        }

        [Test]
        public static void AChoiceThatBeginsLikeALetterIsStillFound()
        {
            const string plain = "T\nQ\n\n\nNaruto\nD.Gray-man\nBleach\nOne Piece\n";
            const string lettered = "T\nQ\n\n\nA: Naruto\nB: D.Gray-man\nC: Bleach\nD: One Piece\n";
            foreach (string answer in new[] { "D.Gray-man", "d.gray-man", "B: D.Gray-man", "b) D.Gray-man", "B" })
            {
                foreach (string body in new[] { plain, lettered })
                {
                    QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                    Check.True(result.IsValid, answer + " is the second choice" + (body == plain ? string.Empty : " (lettered choices)"));
                    Check.Equal(AnswerChoice.B, result.Question.Correct, answer + ": choice B");
                }
            }

            // The same beginning on both sides is part of the title, not a letter that could disagree.
            QuestionFileResult spaced = QuestionFile.Parse(plain + "D. Gray-man", "x.txt");
            Check.True(spaced.IsValid, "D. Gray-man for the choice D.Gray-man");
            Check.Equal(AnswerChoice.B, spaced.Question.Correct, "D. Gray-man: choice B");

            const string droids = "T\nQ\n\n\nR2-D2\nBB-8\nC-3PO\nK-2SO\n";
            foreach (string answer in new[] { "C-3PO", "C: C-3PO", "c-3po", "C" })
            {
                QuestionFileResult result = QuestionFile.Parse(droids + answer, "x.txt");
                Check.True(result.IsValid, answer + " is the third choice");
                Check.Equal(AnswerChoice.C, result.Question.Correct, answer + ": choice C");
            }

            // A letter that contradicts the place of the text is still refused.
            foreach (string answer in new[] { "D: D.Gray-man", "A: D.Gray-man", "C) D.Gray-man" })
            {
                foreach (string body in new[] { plain, lettered })
                {
                    QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                    Check.False(result.IsValid, answer + ": the letter says one choice, the text another");
                    Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, answer + ": kind");
                }
            }

            QuestionFileResult wrongDroid = QuestionFile.Parse(droids + "B: C-3PO", "x.txt");
            Check.False(wrongDroid.IsValid, "B: C-3PO when C-3PO is the third choice");
        }

        [Test]
        public static void TheRemarkCountsOneOtherAndSeveralOthers()
        {
            // One named file and seven without a number: they take Questions 2 to 8.
            var files = new List<string> { "C:\\q\\Question 1.txt" };
            foreach (char c in "abcdefg")
            {
                files.Add("C:\\q\\" + c + ".txt");
            }

            ImportPlan plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Equal(8, plan.Slots.Count(s => s != null), "eight files");
            Check.Contains("Questions 2, 3, 4, 5, 6, 7 and 1 other.", plan.EarlierNote(), "one more question than the remark names");
            Check.Contains("and 2 more", plan.EarlierNote(), "two more files than the remark names");

            files.Add("C:\\q\\h.txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Contains("Questions 2, 3, 4, 5, 6, 7 and 2 others.", plan.EarlierNote(), "two more questions");
        }

        [Test]
        public static void TheNumberOfATitleDoesNotMoveTheFilesThatSayWhichQuestionTheyAreFor()
        {
            // "Jujutsu Kaisen 0" does not make "Question 03" count from 0.
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\q\\Question 03.txt", "C:\\q\\Jujutsu Kaisen 0.txt" }, 15, AnyQuestion);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "question 3");
            Check.False(plan.CountedFromZero, "not counted from 0");
            Check.Equal(2, plan.Slots.Count(s => s != null), "both files are used");
            Check.True(NameIn(plan, 4) == null, "nothing went to question 4");

            // Nor do two titles with numbers at their ends.
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\Question 03.txt", "C:\\q\\Jujutsu Kaisen 0.txt", "C:\\q\\Persona 5.txt" }, 15, AnyQuestion);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "question 3, with two titles beside it");
            Check.False(plan.CountedFromZero, "not counted from 0");

            // Fourteen numbered files and a title with a 15 in it.
            List<string> files = Enumerable.Range(1, 14).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
            files.Add("C:\\q\\Top 15 anime.txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            for (int i = 1; i <= 14; i++)
            {
                Check.Equal("Question " + i.ToString("00") + ".txt", NameIn(plan, i), "question " + i);
            }

            Check.Equal("Top 15 anime.txt", NameIn(plan, 15), "the title takes the question that is left");
            Check.False(plan.CountedFromZero, "not counted from 0");

            // "Question 00" to "Question 13" count from 0 although a title beside them has a 15 in it.
            files = Enumerable.Range(0, 14).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToList();
            files.Add("C:\\q\\Top 15 anime.txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            for (int i = 0; i <= 13; i++)
            {
                Check.Equal("Question " + i.ToString("00") + ".txt", NameIn(plan, i + 1), "question " + (i + 1));
            }

            Check.Equal("Top 15 anime.txt", NameIn(plan, 15), "the title takes the question that is left");
            Check.True(plan.CountedFromZero, "counted from 0");

            // A list that counts from 0: a file that is added later is read the same way, whatever
            // title comes with it.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(0, 15).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToArray();
            plan = QuestionImport.Plan(
                new[] { "C:\\new\\Question 03.txt", "C:\\new\\Top 15 anime.txt" }, 15, AnyQuestion, full, listed, true);
            Check.Equal("Question 03.txt", NameIn(plan, 4), "question 4, as in the list");
            Check.Contains("numbered from 0", plan.EarlierNote(), "and the remark says so");

            // The cases that counted from 0 before still do.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 00.txt", "C:\\q\\01 - x.txt" }, 15, AnyQuestion);
            Check.Equal("Question 00.txt", NameIn(plan, 1), "question 1");
            Check.Equal("01 - x.txt", NameIn(plan, 2), "question 2");
            files = Enumerable.Range(0, 14).Select(i => "C:\\q\\" + i.ToString("00") + " - x.txt").ToList();
            files.Add("C:\\q\\Question 14 (final).txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Equal("00 - x.txt", NameIn(plan, 1), "a numbered set from 00: question 1");
            Check.Equal("13 - x.txt", NameIn(plan, 14), "question 14");
            Check.Equal("Question 14 (final).txt", NameIn(plan, 15), "and its last file is question 15");
            Check.True(plan.CountedFromZero, "counted from 0");
        }

        [Test]
        public static void ADressedUpLetterIsUnclearWhenALetteredChoiceHasThatLetterAsItsText()
        {
            const string body = "T\nQ\n\n\nA: B\nB: A\nC: AB\nD: O\n";
            foreach (string answer in new[] { "B", "Answer: B", "B.", "(B)", "Choice B", "b)" })
            {
                QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                Check.False(result.IsValid, "'" + answer + "' could be choice B or the text of choice A");
            }

            // With its letter the line says which one is meant.
            QuestionFileResult clear = QuestionFile.Parse(body + "B: A", "x.txt");
            Check.True(clear.IsValid, "'B: A' is the second choice");
            Check.Equal(AnswerChoice.B, clear.Question.Correct, "choice B");

            // A letter that is not the text of another choice stays what it was.
            foreach (string answer in new[] { "Answer: B", "(B)", "Choice B" })
            {
                QuestionFileResult plain = QuestionFile.Parse("T\nQ\n\n\nA: Naruto\nB: Bleach\nC: AB\nD: O\n" + answer, "x.txt");
                Check.True(plain.IsValid, "'" + answer + "' with ordinary choices");
                Check.Equal(AnswerChoice.B, plain.Question.Correct, "choice B");
            }
        }

        [Test]
        public static void FilesThatAreOnlyReadAgainWhereTheyStandDoNotMakeTheListCountFromZero()
        {
            // The list was filled by hand: "Question 00.txt" stands at Question 5 and "Question 01.txt"
            // at Question 9. Read again, they stay there, and nothing was counted from 0.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\q\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[4] = "C:\\q\\Question 00.txt";
            listed[8] = "C:\\q\\Question 01.txt";
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\q\\Question 00.txt", "C:\\q\\Question 01.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Question 00.txt", NameIn(plan, 5), "read again at question 5");
            Check.Equal("Question 01.txt", NameIn(plan, 9), "read again at question 9");
            Check.Equal(2, plan.Slots.Count(s => s != null), "two files");
            Check.False(plan.CountedFromZero, "nothing was counted from 0");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // With a new file beside them that is taken one higher, the batch does count from 0.
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\Question 00.txt", "C:\\q\\Question 01.txt", "C:\\new\\Question 02.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Question 02.txt", NameIn(plan, 3), "the new file is question 3");
            Check.True(plan.CountedFromZero, "counted from 0");
        }

        [Test]
        public static void ANumberInBracketsAfterTheWordQuestionCounts()
        {
            string[] names =
            {
                "C:\\q\\Question (7) - Persona 5.txt",
                "C:\\q\\Question [8] Bleach.txt",
                "C:\\q\\Q(9) One Piece.txt",
                "C:\\q\\Questions 10 Naruto 2.txt",
                "C:\\q\\Question \u2013 11.txt"
            };
            ImportPlan plan = QuestionImport.Plan(names, 15, AnyQuestion);
            Check.Equal("Question (7) - Persona 5.txt", NameIn(plan, 7), "question 7");
            Check.Equal("Question [8] Bleach.txt", NameIn(plan, 8), "question 8");
            Check.Equal("Q(9) One Piece.txt", NameIn(plan, 9), "question 9");
            Check.Equal("Questions 10 Naruto 2.txt", NameIn(plan, 10), "question 10");
            Check.Equal("Question \u2013 11.txt", NameIn(plan, 11), "question 11");
            Check.Equal(5, plan.Slots.Count(s => s != null), "five files, each with a question of its own");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // What File Explorer makes of fifteen files that are renamed together.
            List<string> renamed = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question (" + i + ").txt").ToList();
            plan = QuestionImport.Plan(renamed, 15, AnyQuestion);
            for (int i = 1; i <= 15; i++)
            {
                Check.Equal("Question (" + i + ").txt", NameIn(plan, i), "question " + i);
            }

            // A word that merely ends in q is not the word.
            int?[] numbers = QuestionImport.QuestionNumbers(new[] { "FAQ (2).txt", "Iraq [3].txt" });
            Check.True(numbers.All(n => n == 2 || n == 3 || n == null), "bare numbers at most");
        }

        [Test]
        public static void AFileThatStandsInTwoRowsIsReadAgainInTheFirstOfThem()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\q\\Question " + i + ".txt").ToArray();
            listed[6] = "C:\\other\\Question 2.txt";
            listed[8] = "C:\\other\\Question 2.txt";
            ImportPlan plan = QuestionImport.Plan(new[] { "C:\\other\\Question 2.txt" }, 15, AnyQuestion, full, listed);
            Check.True(plan.Slots[6] != null, "read again at question 7, the first row that holds it");
            Check.True(plan.Slots[1] == null, "question 2 keeps its own file, whatever the name says");
            Check.True(plan.Slots[8] == null, "question 9 is shown the same reading by the page");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one row in the plan");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");
        }

        [Test]
        public static void TheNumberOfATitleDoesNotMoveASetThatIsNumberedInFront()
        {
            // "01 - Naruto" to "14 - Naruto" count from 1: the 0 at the end of a title beside them
            // does not make them count from 0.
            List<string> files = Enumerable.Range(1, 14).Select(i => "C:\\q\\" + i.ToString("00") + " - Naruto.txt").ToList();
            files.Add("C:\\q\\Jujutsu Kaisen 0.txt");
            ImportPlan plan = QuestionImport.Plan(files, 15, AnyQuestion);
            for (int i = 1; i <= 14; i++)
            {
                Check.Equal(i.ToString("00") + " - Naruto.txt", NameIn(plan, i), "question " + i);
            }

            Check.Equal("Jujutsu Kaisen 0.txt", NameIn(plan, 15), "the title takes the question that is left");
            Check.False(plan.CountedFromZero, "not counted from 0");
            Check.False(plan.TakenOneHigher.Any(higher => higher), "no file was taken one higher");

            // One numbered file and the title, onto a list that is full.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\03 - Bleach.txt", "C:\\q\\Jujutsu Kaisen 0.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("03 - Bleach.txt", NameIn(plan, 3), "question 3");
            Check.True(NameIn(plan, 4) == null, "nothing went to question 4");
            Check.True(NameIn(plan, 1) == null, "and the title did not become question 1");
            Check.False(plan.CountedFromZero, "not counted from 0");

            // The other way round: a set from 00 with a title that ends in 15 beside it.
            files = Enumerable.Range(0, 14).Select(i => "C:\\q\\" + i.ToString("00") + " - x.txt").ToList();
            files.Add("C:\\q\\Top 15 anime.txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            for (int i = 0; i <= 13; i++)
            {
                Check.Equal(i.ToString("00") + " - x.txt", NameIn(plan, i + 1), "question " + (i + 1));
            }

            Check.Equal("Top 15 anime.txt", NameIn(plan, 15), "the title takes the question that is left");
            Check.True(plan.CountedFromZero, "counted from 0");

            // A list that counts from 0: a file numbered in front is taken one higher, whatever title comes with it.
            string[] zeroList = Enumerable.Range(0, 15).Select(i => "C:\\q\\" + i.ToString("00") + " - x.txt").ToArray();
            plan = QuestionImport.Plan(
                new[] { "C:\\new\\03 - Bleach.txt", "C:\\new\\Top 15 anime.txt" }, 15, AnyQuestion, full, zeroList, true);
            Check.Equal("03 - Bleach.txt", NameIn(plan, 4), "question 4, as in the list");
            Check.True(NameIn(plan, 3) == null, "not question 3");

            // What counted from 0 before still does: numbers at the end of every name ...
            files = Enumerable.Range(0, 15).Select(i => "C:\\q\\Anime " + i.ToString("00") + ".txt").ToList();
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Equal("Anime 00.txt", NameIn(plan, 1), "numbers at the end: question 1");
            Check.Equal("Anime 14.txt", NameIn(plan, 15), "question 15");
            Check.True(plan.CountedFromZero, "counted from 0");

            // ... and at the start.
            files = Enumerable.Range(0, 15).Select(i => "C:\\q\\" + i.ToString("00") + " - x.txt").ToList();
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Equal("00 - x.txt", NameIn(plan, 1), "numbers at the start: question 1");
            Check.Equal("14 - x.txt", NameIn(plan, 15), "question 15");
            Check.True(plan.CountedFromZero, "counted from 0");
            Check.True(plan.TakenOneHigher.All(higher => higher), "every file was taken one higher");
        }

        [Test]
        public static void AYearAfterTheWordQuestionsIsNotAQuestionNumber()
        {
            // "05 - Anime Questions 2026": the 2026 is no question number, the 05 is.
            List<string> files = Enumerable.Range(1, 15)
                .Select(i => "C:\\q\\" + i.ToString("00") + " - Anime Questions 2026.txt").ToList();
            ImportPlan plan = QuestionImport.Plan(files, 15, AnyQuestion);
            for (int i = 1; i <= 15; i++)
            {
                Check.Equal(i.ToString("00") + " - Anime Questions 2026.txt", NameIn(plan, i), "question " + i);
            }

            Check.Equal(string.Empty, plan.EarlierNote(), "no remark");

            // One such file onto a full list, with the number in front, behind the year, and the year in brackets.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            foreach (string name in new[]
            {
                "05 - Anime Questions 2026.txt",
                "Quiz Questions 2026 - 05.txt",
                "Anime Questions (2026) 05.txt",
                "Question (2026) 05.txt",
                "Questions 100 - 5.txt"
            })
            {
                plan = QuestionImport.Plan(new[] { "C:\\q\\" + name }, 15, AnyQuestion, full, listed);
                Check.Equal(name, NameIn(plan, 5), "'" + name + "' is question 5");
                Check.Equal(1, plan.Slots.Count(s => s != null), "'" + name + "': one file");
            }

            // A number from 16 to 99 behind the word is a question number that no question has: the
            // file is not put with the question of another number in its name.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 16 - Persona 5.txt" }, 15, AnyQuestion, full, listed);
            Check.True(plan.Slots.All(s => s == null), "'Question 16 - Persona 5' is not question 5");

            // And a number after the word still counts before any other.
            plan = QuestionImport.Plan(new[] { "C:\\q\\2026 Question 7.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("2026 Question 7.txt", NameIn(plan, 7), "question 7");
        }

        [Test]
        public static void AFileInSeveralRowsIsReadAgainInARowNoNewFileIsNamedFor()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\q\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[2] = "C:\\other\\Shared.txt";
            listed[7] = "C:\\other\\Shared.txt";
            listed[11] = "C:\\other\\Shared.txt";

            // The file of rows 3, 8 and 12 together with a new file for question 3.
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\other\\Shared.txt", "C:\\new\\Question 03.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "the new file takes question 3");
            Check.Equal("Shared.txt", NameIn(plan, 8), "the file of the list is read again at question 8, its next row");
            Check.Equal(2, plan.Slots.Count(s => s != null), "two rows in the plan");
            Check.Equal(0, plan.Skipped.Count, "nothing is left out");

            // In whichever order the two are chosen.
            plan = QuestionImport.Plan(
                new[] { "C:\\new\\Question 03.txt", "C:\\other\\Shared.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "the new file takes question 3 (chosen first)");
            Check.Equal("Shared.txt", NameIn(plan, 8), "the file of the list is read again at question 8 (chosen second)");
            Check.Equal(0, plan.Skipped.Count, "nothing is left out");

            // With new files for questions 3 and 8 it is read again at question 12.
            plan = QuestionImport.Plan(
                new[] { "C:\\other\\Shared.txt", "C:\\new\\Question 03.txt", "C:\\new\\Question 08.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Question 08.txt", NameIn(plan, 8), "question 8");
            Check.Equal("Shared.txt", NameIn(plan, 12), "read again at question 12");
            Check.Equal(0, plan.Skipped.Count, "nothing is left out");

            // Alone, it is read again in the first of its rows, as before.
            plan = QuestionImport.Plan(new[] { "C:\\other\\Shared.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Shared.txt", NameIn(plan, 3), "read again at question 3");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one row in the plan");
        }

        [Test]
        public static void ThePlanSaysWhichFilesWereTakenOneHigher()
        {
            // A new file onto a list that counts from 0 is taken one higher; a file that is only read
            // again where it stands is not.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(0, 15).Select(i => "C:\\q\\Question " + i.ToString("00") + ".txt").ToArray();
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\new\\Question 03.txt", "C:\\q\\Question 07.txt" }, 15, AnyQuestion, full, listed, true);
            Check.Equal("Question 03.txt", NameIn(plan, 4), "the new file is question 4");
            Check.True(plan.TakenOneHigher[3], "and was taken one higher");
            Check.Equal("Question 07.txt", NameIn(plan, 8), "the file of the list is read again at question 8");
            Check.False(plan.TakenOneHigher[7], "which is where it stood, not one higher");
            Check.Equal(1, plan.TakenOneHigher.Count(higher => higher), "one file was taken one higher");
            Check.Equal(15, plan.TakenOneHigher.Count, "one entry for every question");

            // Counted from 1, no file is.
            plan = QuestionImport.Plan(new[] { "C:\\new\\Question 03.txt" }, 15, AnyQuestion, full, null, false);
            Check.Equal("Question 03.txt", NameIn(plan, 3), "question 3");
            Check.False(plan.TakenOneHigher.Any(higher => higher), "no file was taken one higher");
        }

        [Test]
        public static void ALetterIsUnclearHoweverAChoiceWritesItsOwnLetter()
        {
            string[][] styles =
            {
                new[] { "(A) B", "(B) A", "(C) AB", "(D) O" },
                new[] { "[A] B", "[B] A", "[C] AB", "[D] O" },
                new[] { "A\uFF1A B", "B\uFF1A A", "C\uFF1A AB", "D\uFF1A O" },
                new[] { "\uFF08A\uFF09B", "\uFF08B\uFF09A", "\uFF08C\uFF09AB", "\uFF08D\uFF09O" },
                new[] { "A) B", "B) A", "C) AB", "D) O" }
            };
            foreach (string[] style in styles)
            {
                string body = "T\nQ\n\n\n" + string.Join("\n", style) + "\n";
                foreach (string answer in new[] { "B", "(B)", "Answer: B", "Choice B" })
                {
                    QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                    Check.False(result.IsValid, "'" + answer + "' with the choice '" + style[0] + "' could be choice B or the text of choice A");
                    Check.True(result.Problems.Contains(QuestionFileProblem.AnswerUnclear), "'" + answer + "' / '" + style[0] + "': the answer is unclear");
                }
            }

            // Bracketed letters with ordinary texts behind them: the letter says which choice is meant.
            foreach (string answer in new[] { "B", "(B)", "Answer: B" })
            {
                QuestionFileResult plain = QuestionFile.Parse("T\nQ\n\n\n(A) Naruto\n(B) Bleach\n(C) AB\n(D) O\n" + answer, "x.txt");
                Check.True(plain.IsValid, "'" + answer + "' with ordinary texts behind bracketed letters");
                Check.Equal(AnswerChoice.B, plain.Question.Correct, "choice B");
            }
        }

        [Test]
        public static void AFileNumberedInFrontKeepsThatNumberBesideATitleWithANumber()
        {
            // The number at the end of "4 - Final Fantasy 7" belongs to the title, also when a
            // file beside it is read by the number at the end of its name.
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\q\\4 - Final Fantasy 7.txt", "C:\\q\\Persona 5.txt" }, 15, AnyQuestion);
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 4), "question 4");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.True(NameIn(plan, 7) == null, "nothing went to question 7");
            Check.Equal(2, plan.Slots.Count(s => s != null), "two files");

            plan = QuestionImport.Plan(new[] { "C:\\q\\3 - Apollo 13.txt", "C:\\q\\Persona 5.txt" }, 15, AnyQuestion);
            Check.Equal("3 - Apollo 13.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.True(NameIn(plan, 13) == null, "nothing went to question 13");

            Check.Sequence(
                new int?[] { 4, 5 },
                QuestionImport.QuestionNumbers(new[] { "4 - Final Fantasy 7", "Persona 5" }, 15),
                "the numbers of the two names");

            // A title that ends in the number of a file numbered in front is no second file for
            // that question, and the remark does not say that it has no number.
            plan = QuestionImport.Plan(new[] { "C:\\q\\05 - Naruto.txt", "C:\\q\\Persona 5.txt" }, 15, AnyQuestion);
            Check.Equal("05 - Naruto.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Persona 5.txt", NameIn(plan, 1), "the title takes the first free question");
            Check.Contains("of its own", plan.EarlierNote(), "the remark about the title");
            Check.False(plan.EarlierNote().Contains("from 1 to 15"), "the remark does not say that the name has no number");

            List<string> files = Enumerable.Range(1, 14).Select(i => "C:\\q\\" + i.ToString("00") + " - Naruto.txt").ToList();
            files.Add("C:\\q\\Persona 5.txt");
            plan = QuestionImport.Plan(files, 15, AnyQuestion);
            Check.Equal("05 - Naruto.txt", NameIn(plan, 5), "question 5 of the set");
            Check.Equal("Persona 5.txt", NameIn(plan, 15), "the title takes the question that is left");
            Check.Contains("Persona 5.txt has no question number of its own in its name", plan.EarlierNote(), "the remark beside a set numbered in front");

            // Two files that share a number in front are not numbered there: "12-00" and "12-03"
            // are questions 0 and 3 of episode 12, and count from 0.
            plan = QuestionImport.Plan(new[] { "C:\\q\\12-00.txt", "C:\\q\\12-03.txt" }, 15, AnyQuestion);
            Check.Equal("12-00.txt", NameIn(plan, 1), "question 1");
            Check.Equal("12-03.txt", NameIn(plan, 4), "question 4");
            Check.True(NameIn(plan, 12) == null, "nothing went to question 12");
            Check.True(plan.CountedFromZero, "counted from 0");
            Check.Equal(string.Empty, string.Join(", ", plan.Skipped.Select(Path.GetFileName)), "no file was left out");
        }

        [Test]
        public static void OnlyFilesThatAreNumberedAlikeSayWhetherASetCountsFromZero()
        {
            // "Anime Quiz 01" to "Anime Quiz 14" count from 1 whatever title stands beside them.
            foreach (string stem in new[] { "Anime Quiz ", "No. ", "anime_" })
            {
                List<string> files = Enumerable.Range(1, 14).Select(i => "C:\\q\\" + stem + i.ToString("00") + ".txt").ToList();
                files.Add("C:\\q\\Jujutsu Kaisen 0.txt");
                ImportPlan plan = QuestionImport.Plan(files, 15, AnyQuestion);
                for (int i = 1; i <= 14; i++)
                {
                    Check.Equal(stem + i.ToString("00") + ".txt", NameIn(plan, i), "'" + stem + "': question " + i);
                }

                Check.Equal("Jujutsu Kaisen 0.txt", NameIn(plan, 15), "'" + stem + "': the title takes the question that is left");
                Check.False(plan.CountedFromZero, "'" + stem + "': not counted from 0");
                Check.False(plan.EarlierNote().Contains("start at 0"), "'" + stem + "': nothing is said about counting from 0");
            }

            // "Anime Quiz 00" to "Anime Quiz 13" count from 0 although a title beside them has a 15 in it.
            List<string> zero = Enumerable.Range(0, 14).Select(i => "C:\\q\\Anime Quiz " + i.ToString("00") + ".txt").ToList();
            zero.Add("C:\\q\\Top 15 anime.txt");
            ImportPlan fromZero = QuestionImport.Plan(zero, 15, AnyQuestion);
            for (int i = 0; i <= 13; i++)
            {
                Check.Equal("Anime Quiz " + i.ToString("00") + ".txt", NameIn(fromZero, i + 1), "question " + (i + 1));
            }

            Check.Equal("Top 15 anime.txt", NameIn(fromZero, 15), "the title takes the question that is left");
            Check.True(fromZero.CountedFromZero, "counted from 0");

            // Files that are each numbered in a way of their own, none of them in front: there is
            // no set to tell a title from, and a 0 among the numbers says that they count from 0.
            ImportPlan loose = QuestionImport.Plan(
                new[] { "C:\\q\\Naruto 00.txt", "C:\\q\\Bleach 01.txt", "C:\\q\\Akira 02.txt" }, 15, AnyQuestion);
            Check.Equal("Naruto 00.txt", NameIn(loose, 1), "question 1");
            Check.Equal("Bleach 01.txt", NameIn(loose, 2), "question 2");
            Check.Equal("Akira 02.txt", NameIn(loose, 3), "question 3");
            Check.True(loose.CountedFromZero, "counted from 0");

            // One file numbered in front, a title that ends in 0 and a file without a number, onto
            // a full list: the 0 does not move the numbered file one question up. With so few
            // numbers nothing is taken by number, and the remark says so.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\" + i.ToString("00") + " - Naruto.txt").ToArray();
            ImportPlan few = QuestionImport.Plan(
                new[] { "C:\\q\\03 - Bleach.txt", "C:\\q\\Jujutsu Kaisen 0.txt", "C:\\q\\Akira.txt" }, 15, AnyQuestion, full, listed);
            Check.True(few.Slots.All(s => s == null), "no file was put with a question");
            Check.False(few.CountedFromZero, "not counted from 0");
            Check.False(few.EarlierNote().Contains("start at 0"), "nothing is said about counting from 0");
            Check.Contains("03 - Bleach.txt begins with a number that was not taken for a question number", few.EarlierNote(), "the remark about the number in front");
            Check.Contains("no question number that counts", few.EarlierNote(), "the remark does not say that the names have no number");
            Check.False(few.EarlierNote().Contains("from 1 to 15"), "the remark does not say 'no number from 1 to 15'");

            // The same three into an empty list: placed in name order, and the remark says why.
            few = QuestionImport.Plan(
                new[] { "C:\\q\\03 - Bleach.txt", "C:\\q\\Jujutsu Kaisen 0.txt", "C:\\q\\Akira.txt" }, 15, AnyQuestion);
            Check.Equal("03 - Bleach.txt", NameIn(few, 1), "question 1");
            Check.Equal("Akira.txt", NameIn(few, 2), "question 2");
            Check.Equal("Jujutsu Kaisen 0.txt", NameIn(few, 3), "question 3");
            Check.False(few.CountedFromZero, "not counted from 0");
            Check.Contains("03 - Bleach.txt begins with a number that was not taken for a question number", few.EarlierNote(), "the remark about the number in front");

            // A numbered file alone goes where its number says.
            ImportPlan alone = QuestionImport.Plan(new[] { "C:\\q\\09 - Monster.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("09 - Monster.txt", NameIn(alone, 9), "question 9");
            Check.Equal(1, alone.Slots.Count(s => s != null), "one file");

            // The other way round, onto a list that counts from 0: the 15 of a title does not keep
            // the numbered file from being taken one higher - and with so few numbers it is not
            // taken at all, never for the question of its bare number.
            string[] zeroList = Enumerable.Range(0, 15).Select(i => "C:\\old\\" + i.ToString("00") + " - x.txt").ToArray();
            ImportPlan mirror = QuestionImport.Plan(
                new[] { "C:\\q\\03 - Bleach.txt", "C:\\q\\Top 15 anime.txt", "C:\\q\\Akira.txt" }, 15, AnyQuestion, full, zeroList, true);
            Check.True(NameIn(mirror, 3) == null, "the numbered file is not put with question 3");
            Check.True(mirror.Slots.All(s => s == null), "no file was put with a question");
            Check.Contains("03 - Bleach.txt begins with a number that was not taken for a question number", mirror.EarlierNote(), "the remark about the number in front");
        }

        [Test]
        public static void ASetThatCountsFromZeroIsReadFromZeroWhateverItsTopics()
        {
            // Round 7, N-1. Sets that count from 0 whose files do not share all their words: a topic
            // behind the number, a topic before it (two of the files share one), a word behind the
            // first number only, another sign before it.
            string[][] sets =
            {
                SetOf(0, 14, (i, topic) => "Quiz " + i.ToString("00") + " - " + (i == 14 ? "Bleach" : topic)),
                SetOf(0, 14, (i, topic) => (i == 14 ? "Bleach" : topic) + " " + i.ToString("00")),
                SetOf(0, 14, (i, topic) => "Anime Quiz " + i.ToString("00") + (i == 0 ? " final" : string.Empty)),
                SetOf(0, 14, (i, topic) => (i == 0 ? "Quiz_" : "Quiz ") + i.ToString("00")),
                SetOf(0, 14, (i, topic) => "No. " + i.ToString("00") + (i == 0 ? " (new)" : string.Empty)),
            };
            foreach (string[] set in sets)
            {
                ImportPlan plan = PlanOf(set);
                CheckSet(plan, set, 1, "'" + set[0] + "'");
                Check.True(plan.CountedFromZero, "'" + set[0] + "': counted from 0");
                Check.Equal(StartAtZero, plan.EarlierNote(), "'" + set[0] + "': the remark");
            }

            // A title beside such a set is no second file for the question of its number: it takes
            // the question that is left.
            foreach (string[] set in new[]
                     {
                         SetOf(0, 13, (i, topic) => "Anime Quiz " + i.ToString("00")),
                         SetOf(0, 13, (i, topic) => "Quiz " + i.ToString("00") + " - " + topic),
                     })
            {
                ImportPlan plan = PlanOf(With(set, "7 Seeds"));
                CheckSet(plan, set, 1, "'" + set[0] + "' with a title");
                Check.Equal("7 Seeds.txt", NameIn(plan, 15), "'" + set[0] + "': the title takes the question that is left");
                Check.Equal(StartAtZero + " 7 Seeds.txt" + string.Format(OwnPlaceOne, 15), plan.EarlierNote(), "'" + set[0] + "': the remark");
            }

            // Topics with a number at the end count from 0 as well, although a title beside them
            // has a 15 in it: that number is not written like theirs.
            string[] topics = SetOf(0, 13, (i, topic) => topic + " " + i.ToString("00"));
            ImportPlan withTitle = PlanOf(With(topics, "Top 15 anime"));
            CheckSet(withTitle, topics, 1, "topics from 00");
            Check.Equal("Top 15 anime.txt", NameIn(withTitle, 15), "the title takes the question that is left");
            Check.True(withTitle.CountedFromZero, "counted from 0");
            Check.Equal(
                StartAtZero + " Top 15 anime.txt has no question number from 0 to 14 in its name and was put at the first free place: Question 15.",
                withTitle.EarlierNote(), "the remark");
        }

        [Test]
        public static void ATitleThatEndsInZeroDoesNotMoveASetAndIsSpokenOf()
        {
            // Round 7, N-3 (a). Sets that count from 1 - with a topic in every name, or without a
            // leading zero - and one title that ends in 0: the set stays, the title takes the
            // question that is left, and the host is told that the 0 was not taken for the
            // beginning of the counting.
            string[][] sets =
            {
                SetOf(1, 14, (i, topic) => "Quiz " + i.ToString("00") + " - " + topic),
                SetOf(1, 14, (i, topic) => "No. " + i.ToString("00") + " - " + topic),
                SetOf(1, 14, (i, topic) => topic + " " + i.ToString("00")),
                SetOf(1, 14, (i, topic) => "Anime Quiz " + i.ToString("00")),
                SetOf(1, 14, (i, topic) => "Anime Quiz " + i),
            };
            foreach (string[] set in sets)
            {
                ImportPlan plan = PlanOf(With(set, "Jujutsu Kaisen 0"));
                CheckSet(plan, set, 1, "'" + set[0] + "'");
                Check.Equal("Jujutsu Kaisen 0.txt", NameIn(plan, 15), "'" + set[0] + "': the title takes the question that is left");
                Check.False(plan.CountedFromZero, "'" + set[0] + "': not counted from 0");
                Check.Equal(
                    "Jujutsu Kaisen 0.txt has no question number from 1 to 15 in its name and was put at the first free place: Question 15."
                    + " Jujutsu Kaisen 0.txt" + ZeroOne,
                    plan.EarlierNote(), "'" + set[0] + "': the remark");
            }

            // Two such titles.
            string[] thirteen = SetOf(1, 13, (i, topic) => "Anime Quiz " + i.ToString("00"));
            ImportPlan two = PlanOf(With(thirteen, "Jujutsu Kaisen 0", "Steins;Gate 0"));
            CheckSet(two, thirteen, 1, "two titles");
            Check.Equal(
                "Jujutsu Kaisen 0.txt, Steins;Gate 0.txt have no question number from 1 to 15 in their names and were put at the first free"
                + " places: Questions 14 and 15. Jujutsu Kaisen 0.txt, Steins;Gate 0.txt" + ZeroSeveral,
                two.EarlierNote(), "the remark for two titles");

            // A few files of such a set, onto a full list.
            ImportPlan few = PlanOntoAFullList("Quiz 03 - Naruto", "Quiz 08 - Bleach", "Jujutsu Kaisen 0");
            Check.Equal("Quiz 03 - Naruto.txt", NameIn(few, 3), "question 3");
            Check.Equal("Quiz 08 - Bleach.txt", NameIn(few, 8), "question 8");
            Check.Equal(2, few.Slots.Count(s => s != null), "two files");
            Check.Equal("Jujutsu Kaisen 0.txt" + NotImportedNoNumber + " Jujutsu Kaisen 0.txt" + ZeroOne, few.EarlierNote(), "the remark onto a full list");

            // One numbered file and the title: no two numbers are written alike, and nothing says
            // that the names count from 0.
            few = PlanOntoAFullList("Anime Quiz 03", "Jujutsu Kaisen 0");
            Check.Equal("Anime Quiz 03.txt", NameIn(few, 3), "question 3");
            Check.Equal(1, few.Slots.Count(s => s != null), "one file");
            Check.Equal("Jujutsu Kaisen 0.txt" + NotImportedNoNumber + " Jujutsu Kaisen 0.txt" + ZeroOne, few.EarlierNote(), "the remark for one file and the title");

            // Two files of a set and the title, written with a zero or without.
            foreach (string[] pair in new[] { new[] { "Anime Quiz 01", "Anime Quiz 02" }, new[] { "Anime Quiz 1", "Anime Quiz 2" } })
            {
                ImportPlan small = PlanOf(With(pair, "Jujutsu Kaisen 0"));
                CheckSet(small, pair, 1, "'" + pair[0] + "'");
                Check.Equal("Jujutsu Kaisen 0.txt", NameIn(small, 3), "'" + pair[0] + "': the title takes the first free question");
                Check.Equal(
                    "Jujutsu Kaisen 0.txt has no question number from 1 to 15 in its name and was put at the first free place: Question 3."
                    + " Jujutsu Kaisen 0.txt" + ZeroOne,
                    small.EarlierNote(), "'" + pair[0] + "': the remark");
            }

            // Three files of which two share a topic: those two speak for the batch, and the host
            // is told of the third (three topics of their own count from 0, see the test above).
            ImportPlan three = PlanOf("Naruto 00", "Bleach 01", "Bleach 02");
            Check.Equal("Bleach 01.txt", NameIn(three, 1), "question 1");
            Check.Equal("Bleach 02.txt", NameIn(three, 2), "question 2");
            Check.Equal("Naruto 00.txt", NameIn(three, 3), "the first free question");
            Check.Equal(
                "Naruto 00.txt has no question number from 1 to 15 in its name and was put at the first free place: Question 3. Naruto 00.txt" + ZeroOne,
                three.EarlierNote(), "the remark for the third file");

            // Beside a number in front that stays, the 0 is spoken of too.
            few = PlanOntoAFullList("03 - Bleach", "Jujutsu Kaisen 0", "Persona 5");
            Check.Equal("03 - Bleach.txt", NameIn(few, 3), "question 3");
            Check.Equal("Persona 5.txt", NameIn(few, 5), "question 5");
            Check.Equal("Jujutsu Kaisen 0.txt" + NotImportedNoNumber + " Jujutsu Kaisen 0.txt" + ZeroOne, few.EarlierNote(), "the remark beside a number in front");

            // The other way round: onto a list that counts from 0, the 15 in a title does not stop
            // a numbered file from being taken one higher, like the files of the list.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] zeroList = Enumerable.Range(0, 15).Select(i => "C:\\old\\" + i.ToString("00") + " - x.txt").ToArray();
            ImportPlan onto = QuestionImport.Plan(
                new[] { "C:\\q\\Anime Quiz 03.txt", "C:\\q\\Top 15 anime.txt" }, 15, AnyQuestion, full, zeroList, true);
            Check.Equal("Anime Quiz 03.txt", NameIn(onto, 4), "one higher, like the files of the list");
            Check.Equal(1, onto.Slots.Count(s => s != null), "one file");
            Check.Equal(
                // One of the two files only has such a number.
                "The files in the list are numbered from 0, so the numbered file was again taken for the question one higher than the number in the name."
                + " Top 15 anime.txt was not imported: its name has no question number from 0 to 14 and no question was free."
                + " Use a question's Browse... button to replace its file, or Clear All to start a new list.",
                onto.EarlierNote(), "the remark onto a list that counts from 0");
        }

        [Test]
        public static void ATitleThatCarriesANumberGivesWayToTheFileOfASet()
        {
            // A title beside a set that is numbered behind its words: it is no second file for the
            // question of its number, as it was none beside files with the word "Question".
            string[] quiz = SetOf(1, 14, (i, topic) => "Anime Quiz " + i.ToString("00"));
            foreach (string title in new[] { "Persona 5", "7 Seeds" })
            {
                ImportPlan plan = PlanOf(With(quiz, title));
                CheckSet(plan, quiz, 1, "'" + title + "' beside 'Anime Quiz 01' to '14'");
                Check.Equal(title + ".txt", NameIn(plan, 15), "'" + title + "' takes the question that is left");
                Check.Equal(title + ".txt" + string.Format(OwnPlaceOne, 15), plan.EarlierNote(), "'" + title + "': the remark");
            }

            ImportPlan worded = PlanOf(With(Enumerable.Range(1, 12).Select(i => "Question " + i).ToArray(), "3-gatsu no Lion", "7 Seeds"));
            for (int i = 1; i <= 12; i++)
            {
                Check.Equal("Question " + i + ".txt", NameIn(worded, i), "beside two titles: question " + i);
            }

            Check.Equal("3-gatsu no Lion.txt", NameIn(worded, 13), "the first title");
            Check.Equal("7 Seeds.txt", NameIn(worded, 14), "the second title");
            Check.Equal(
                "3-gatsu no Lion.txt, 7 Seeds.txt have no question number of their own in their names and were put at the first free places:"
                + " Questions 13 and 14.",
                worded.EarlierNote(), "the remark for the two titles");

            // Beside a set that is numbered in front, a title that begins with a number is known by
            // the signs around the number, or by the zero that a single digit is written with.
            var cases = new[]
            {
                new { Set = SetOf(1, 14, (i, topic) => i.ToString("00") + " - " + topic), Title = "7 Seeds" },
                new { Set = SetOf(1, 14, (i, topic) => i + ". " + topic), Title = "7 Seeds" },
                new { Set = SetOf(1, 14, (i, topic) => i.ToString("00") + " " + topic), Title = "7 Seeds" },
                new { Set = SetOf(1, 14, (i, topic) => "(" + i + ") " + topic), Title = "7 Seeds" },
                new { Set = SetOf(1, 14, (i, topic) => "#" + i + " " + topic), Title = "7 Seeds" },
                new { Set = SetOf(1, 14, (i, topic) => i + " - " + topic), Title = "3-gatsu no Lion" },
                new { Set = SetOf(1, 14, (i, topic) => i.ToString("00") + " - " + topic), Title = "11eyes" },
                new { Set = SetOf(1, 14, (i, topic) => i.ToString("00")), Title = "7 Seeds" },
            };
            foreach (var item in cases)
            {
                string what = "'" + item.Title + "' beside '" + item.Set[0] + "'";
                ImportPlan plan = PlanOf(With(item.Set, item.Title));
                CheckSet(plan, item.Set, 1, what);
                Check.Equal(item.Title + ".txt", NameIn(plan, 15), what + ": the title takes the question that is left");
                Check.Equal(item.Title + ".txt" + string.Format(OwnPlaceOne, 15), plan.EarlierNote(), what + ": the remark");
            }

            // Onto a full list the title is not imported.
            ImportPlan onto = PlanOntoAFullList("7 Seeds", "07 - Naruto", "08 - Bleach");
            Check.Equal("07 - Naruto.txt", NameIn(onto, 7), "question 7");
            Check.Equal("08 - Bleach.txt", NameIn(onto, 8), "question 8");
            Check.Equal(2, onto.Slots.Count(s => s != null), "two files");
            Check.Equal("7 Seeds.txt" + NotImportedOwn, onto.EarlierNote(), "the remark onto a full list");

            // All fifteen files of a set and a title.
            string[] all = SetOf(1, 15, (i, topic) => i.ToString("00") + " - " + topic);
            ImportPlan sixteen = PlanOf(With(all, "7 Seeds"));
            CheckSet(sixteen, all, 1, "fifteen files and a title");
            // The remark says why this file, and not another, was left out.
            Check.Equal(
                "16 files were chosen but a game has 15 questions. 7 Seeds.txt was left out: another of the chosen files is named for Question 7.",
                sixteen.EarlierNote(), "the remark for sixteen files");

            // Two titles of one form do not vouch for each other beside a set.
            string[] plain = SetOf(1, 14, (i, topic) => i + " - " + topic);
            sixteen = PlanOf(With(plain, "7 Seeds", "5 Centimeters per Second"));
            CheckSet(sixteen, plain, 1, "a set and two titles");
            Check.Equal("5 Centimeters per Second.txt", NameIn(sixteen, 15), "one title takes the question that is left");
            Check.Equal(
                "16 files were chosen but a game has 15 questions. 5 Centimeters per Second.txt" + string.Format(OwnPlaceOne, 15)
                + " 7 Seeds.txt was left out: another of the chosen files is named for Question 7.",
                sixteen.EarlierNote(), "the remark for a set and two titles");

            // A second file for a question, written with other signs than the set, gives way in the same manner.
            string[] padded = SetOf(1, 14, (i, topic) => i.ToString("00") + " - " + topic);
            ImportPlan second = PlanOf(With(padded, "07_Naruto (old)"));
            CheckSet(second, padded, 1, "a set and a second file for question 7");
            Check.Equal("07_Naruto (old).txt", NameIn(second, 15), "the second file takes the question that is left");
            Check.Equal("07_Naruto (old).txt" + string.Format(OwnPlaceOne, 15), second.EarlierNote(), "the remark for the second file");

            // Where nothing tells the title from the set, both are named for the question and the
            // host is told, as before: the same signs and no zero ...
            string[] bare = SetOf(1, 14, (i, topic) => i + " " + topic);
            ImportPlan unclear = PlanOf(With(bare, "7 Seeds"));
            Check.Equal("7 Seeds.txt", NameIn(unclear, 7), "the same signs: the title was used");
            Check.Equal(
                "2 of the chosen files are named for Question 7: 7 Seeds.txt was used and 7 Haikyu.txt was left out."
                + " No chosen file is for Question 15, which has no file now.",
                unclear.EarlierNote(), "the same signs: the remark");

            // ... two files only ...
            unclear = PlanOntoAFullList("7 Seeds", "07 - Naruto");
            Check.Equal(
                "2 of the chosen files are named for Question 7: 7 Seeds.txt was used and 07 - Naruto.txt was left out.",
                unclear.EarlierNote(), "two files only: the remark");

            // ... three files that are each written in a way of their own ...
            unclear = PlanOntoAFullList("7 Seeds", "07 - Naruto", "8. Bleach");
            Check.Equal("8. Bleach.txt", NameIn(unclear, 8), "question 8");
            Check.Equal(
                "2 of the chosen files are named for Question 7: 7 Seeds.txt was used and 07 - Naruto.txt was left out.",
                unclear.EarlierNote(), "three files, each in a way of its own: the remark");

            // ... and a title with a file of the same number, none of them in front.
            unclear = PlanOntoAFullList("Anime Quiz 05", "Persona 5");
            Check.Equal(
                "2 of the chosen files are named for Question 5: Persona 5.txt was used and Anime Quiz 05.txt was left out.",
                unclear.EarlierNote(), "'Anime Quiz 05' and 'Persona 5': the remark");

            // Titles alone are taken by their numbers, as before. Nothing else is said of them; the last
            // sentence of the remark says that they went by those numbers (see
            // AFileTakenByABareNumberThatIsNotInFrontIsAlwaysNamed).
            Check.Equal(string.Empty, PlanOntoAFullList("Persona 5").EarlierNote(), "one title alone");
            ImportPlan titles = PlanOntoAFullList("5 Centimeters per Second", "7 Seeds");
            Check.Equal("5 Centimeters per Second.txt", NameIn(titles, 5), "question 5");
            Check.Equal("7 Seeds.txt", NameIn(titles, 7), "question 7");
            Check.Equal(string.Empty, titles.EarlierNote(), "two titles alone");
        }

        [Test]
        public static void TheFirstNumbersAreTakenWhereMoreFilesAreNumberedAlikeByThem()
        {
            // "Quiz 03 - Akira" and "Quiz 04 - Final Fantasy 7": the 7 belongs to a title. One of
            // the files has no other number, which shows what is meant: nothing is remarked.
            ImportPlan plan = PlanOntoAFullList("Quiz 03 - Akira", "Quiz 04 - Final Fantasy 7");
            Check.Equal("Quiz 03 - Akira.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Quiz 04 - Final Fantasy 7.txt", NameIn(plan, 4), "question 4, not 7");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");

            plan = PlanOntoAFullList("Quiz 03 - Akira", "Quiz 04 - Final Fantasy 7", "Quiz 05 - Persona 4");
            Check.Equal("Quiz 04 - Final Fantasy 7.txt", NameIn(plan, 4), "three files: question 4");
            Check.Equal("Quiz 05 - Persona 4.txt", NameIn(plan, 5), "three files: question 5");
            Check.Equal(string.Empty, plan.EarlierNote(), "three files: nothing to remark");

            // Round 9: "v2" and "v3" are read as versions and no longer as numbers a question could
            // have, so there is nothing to remark.
            plan = PlanOntoAFullList("Quiz 03 v2", "Quiz 04 v3");
            Check.Equal("Quiz 03 v2.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Quiz 04 v3.txt", NameIn(plan, 4), "question 4");
            Check.Equal(string.Empty, plan.EarlierNote(), "no remark for 'Quiz 03 v2' and 'Quiz 04 v3'");

            // Where every file has a second number that a question could have, and the last numbers
            // number as many files as the first, the host is told which were taken.
            plan = PlanOntoAFullList("Quiz 03 - Persona 2", "Quiz 04 - Persona 3");
            Check.Equal("Quiz 03 - Persona 2.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Quiz 04 - Persona 3.txt", NameIn(plan, 4), "question 4");
            Check.Equal("Quiz 03 - Persona 2.txt, Quiz 04 - Persona 3.txt" + ByFirstSeveral, plan.EarlierNote(), "the remark for 'Quiz 03 - Persona 2'");

            // Round 9: no words between the two numbers, so the first can be that of a series ("Final
            // Fantasy 7 03" is written the same way) and the last numbers stand, as before round 8.
            plan = PlanOntoAFullList("Vol 1 - 03", "Vol 2 - 04", "Vol 3 - 05");
            Check.Equal("Vol 1 - 03.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Vol 3 - 05.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Vol 1 - 03.txt, Vol 2 - 04.txt, Vol 3 - 05.txt" + ByLastSeveral, plan.EarlierNote(), "the remark for 'Vol 1 - 03' to 'Vol 3 - 05'");

            // Last numbers that do not number the files are no other reading: nothing is remarked.
            plan = PlanOntoAFullList("Quiz 04 v2", "Quiz 05 v2", "Quiz 06 v2");
            Check.Equal("Quiz 04 v2.txt", NameIn(plan, 4), "question 4");
            Check.Equal("Quiz 06 v2.txt", NameIn(plan, 6), "question 6");
            Check.Equal(string.Empty, plan.EarlierNote(), "the same last number in every name");

            string[] versions = Enumerable.Range(1, 15).Select(i => "Quiz " + i.ToString("00") + " v2").ToArray();
            plan = PlanOf(versions);
            CheckSet(plan, versions, 1, "'Quiz 01 v2' to 'Quiz 15 v2'");
            Check.Equal(string.Empty, plan.EarlierNote(), "a whole set with the same last number");

            // First numbers that are the same in every name are not the questions' (as before).
            plan = PlanOf("Ep 1 - 03", "Ep 1 - 04", "Ep 1 - 05");
            Check.Equal("Ep 1 - 03.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Ep 1 - 05.txt", NameIn(plan, 5), "question 5");
            Check.Equal(string.Empty, plan.EarlierNote(), "the same first number in every name");

            // Without words that are shared, the last numbers stand as before - and the host is told.
            plan = PlanOntoAFullList("Naruto 2 - 03", "Bleach 4 - 05");
            Check.Equal("Naruto 2 - 03.txt", NameIn(plan, 3), "question 3");
            Check.Equal("Bleach 4 - 05.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Bleach 4 - 05.txt, Naruto 2 - 03.txt" + ByLastSeveral, plan.EarlierNote(), "the remark for the last numbers");
        }

        [Test]
        public static void AFileTakenByAnotherNumberThanTheOneInFrontIsNamedAlsoWhereThatNumberIsShared()
        {
            // Round 7, N-4 (a): a title that begins with a number no longer takes the force from
            // the numbers in front.
            ImportPlan plan = PlanOntoAFullList("03 - Top 10 anime", "05 - Persona 4", "3-gatsu no Lion");
            Check.Equal("03 - Top 10 anime.txt", NameIn(plan, 3), "question 3, not 10");
            Check.Equal("05 - Persona 4.txt", NameIn(plan, 5), "question 5, not 4");
            Check.Equal(2, plan.Slots.Count(s => s != null), "two files");
            Check.Equal("3-gatsu no Lion.txt" + NotImportedOwn, plan.EarlierNote(), "the remark for the title");

            // N-4 (b) to (d): two files begin with the same number, so the numbers in front are not
            // taken for those of the questions - and the host is told, with that reason.
            string[] set = SetOf(1, 13, (i, topic) => i.ToString("00") + " - " + topic);
            plan = PlanOf(With(set, "04 - Final Fantasy 14", "Top 15 anime"));
            CheckSet(plan, set, 1, "thirteen files, a second 04 and a title");
            Check.Equal("04 - Final Fantasy 14.txt", NameIn(plan, 14), "the second 04");
            Check.Equal("Top 15 anime.txt", NameIn(plan, 15), "the title");
            Check.Equal("04 - Final Fantasy 14.txt" + string.Format(PassedOverSharedOne, 14, 4), plan.EarlierNote(), "the remark for the second 04");

            plan = PlanOntoAFullList("4 - Final Fantasy 7", "4 - Persona 5");
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 7), "question 7");
            Check.Equal("4 - Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.Equal("4 - Final Fantasy 7.txt, 4 - Persona 5.txt" + string.Format(PassedOverSharedSeveral, 4), plan.EarlierNote(), "the remark for two files that begin with 4");

            plan = PlanOntoAFullList("03 - One Piece 2", "04 - Final Fantasy 7", "04 - Persona 5");
            Check.Equal("03 - One Piece 2.txt", NameIn(plan, 2), "question 2");
            Check.Equal(
                "03 - One Piece 2.txt, 04 - Final Fantasy 7.txt, 04 - Persona 5.txt" + string.Format(PassedOverSharedSeveral, 4), plan.EarlierNote(),
                "the remark names the file with a number of its own too");

            plan = PlanOntoAFullList("04 - Final Fantasy 7", "04 - Persona 5", "06 - Naruto");
            Check.Equal("06 - Naruto.txt", NameIn(plan, 6), "question 6");
            Check.Equal("04 - Final Fantasy 7.txt, 04 - Persona 5.txt" + string.Format(PassedOverSharedSeveral, 4), plan.EarlierNote(), "the file that is where its only number says is not named");

            // Where the shared number plainly is not the question's - the number each file was
            // taken by is written like another file's - nothing is said of the files that share it ...
            Check.Equal(StartAtZero, PlanOf("12-00", "12-03").EarlierNote(), "'12-00' and '12-03'");
            plan = PlanOntoAFullList("05-2026 Quiz 03", "05-2026 Quiz 04");
            Check.Equal("05-2026 Quiz 03.txt", NameIn(plan, 3), "question 3");
            Check.Equal("05-2026 Quiz 04.txt", NameIn(plan, 4), "question 4");
            Check.Equal(string.Empty, plan.EarlierNote(), "'05-2026 Quiz 03' and '05-2026 Quiz 04'");

            // ... but of a file beside them that begins with another number.
            plan = PlanOf("12-00", "12-03", "11-05");
            Check.Equal("12-00.txt", NameIn(plan, 1), "question 1");
            Check.Equal("12-03.txt", NameIn(plan, 4), "question 4");
            Check.Equal("11-05.txt", NameIn(plan, 6), "question 6");
            Check.Equal(StartAtZero + " 11-05.txt" + string.Format(PassedOverSharedOne, 6, 12), plan.EarlierNote(), "the remark for '11-05'");

            // A file that keeps the number it begins with, although its name ends in another, is
            // named as before - and titles beside the set no longer change where it goes.
            string[] twelve = SetOf(1, 12, (i, topic) => i == 7 ? "07 - Apollo 13" : i.ToString("00") + " - " + topic);
            plan = PlanOf(With(twelve, "3-gatsu no Lion", "Top 15 anime", "Akira 2"));
            CheckSet(plan, twelve, 1, "twelve files of a set and three titles");
            Check.Equal("3-gatsu no Lion.txt", NameIn(plan, 13), "the first free question");
            Check.Equal("Akira 2.txt", NameIn(plan, 14), "the second free question");
            Check.Equal("Top 15 anime.txt", NameIn(plan, 15), "question 15");
            Check.Equal(
                "3-gatsu no Lion.txt, Akira 2.txt have no question number of their own in their names and were put at the first free places:"
                + " Questions 13 and 14. 07 - Apollo 13.txt" + string.Format(ByItsStartOne, 7, 13),
                plan.EarlierNote(), "the remarks");
        }

        [Test]
        public static void AFileTakenByOneOfTwoNumbersThatAreNotInFrontIsNamed()
        {
            // One file with two numbers that a question could have, neither of them in front: the
            // last is taken, and the host is told.
            var alone = new[]
            {
                new { Name = "No. 04 - Final Fantasy 7", Question = 7, Other = 4 },
                new { Name = "S01E03", Question = 3, Other = 1 },
                new { Name = "Final Fantasy 7 05", Question = 5, Other = 7 },
                new { Name = "Anime Quiz 7 (1)", Question = 1, Other = 7 },
            };
            foreach (var item in alone)
            {
                ImportPlan plan = PlanOntoAFullList(item.Name);
                Check.Equal(item.Name + ".txt", NameIn(plan, item.Question), "'" + item.Name + "': the last number");
                Check.Equal(
                    item.Name + ".txt" + string.Format(ByLastOne, item.Question, item.Other), plan.EarlierNote(), "'" + item.Name + "': the remark");
            }

            // A number that no question has is no other number; nor is one that says the same question.
            Check.Equal(string.Empty, PlanOntoAFullList("Area 88 05").EarlierNote(), "'Area 88 05'");
            Check.Equal(string.Empty, PlanOntoAFullList("Quiz 5 - 05").EarlierNote(), "'Quiz 5 - 05'");

            // Several such files.
            ImportPlan several = PlanOntoAFullList("Final Fantasy 7 05", "Persona 5 06");
            Check.Equal("Final Fantasy 7 05.txt", NameIn(several, 5), "question 5");
            Check.Equal("Persona 5 06.txt", NameIn(several, 6), "question 6");
            Check.Equal("Final Fantasy 7 05.txt, Persona 5 06.txt" + ByLastSeveral, several.EarlierNote(), "the remark for two files");

            // Files with one number show which is meant when they are the greater part of the
            // numbered files ...
            several = PlanOntoAFullList("Naruto 07", "Bleach 08", "Final Fantasy 7 05");
            Check.Equal("Final Fantasy 7 05.txt", NameIn(several, 5), "question 5");
            Check.Equal(string.Empty, several.EarlierNote(), "two files with one number beside one with two");

            // ... and not when they are half of them or fewer.
            several = PlanOntoAFullList("Naruto 07", "Final Fantasy 7 05");
            Check.Equal("Final Fantasy 7 05.txt" + string.Format(ByLastOne, 5, 7), several.EarlierNote(), "one file with one number beside one with two");
            several = PlanOntoAFullList("Naruto 07", "Final Fantasy 7 05", "Persona 5 06");
            Check.Equal("Final Fantasy 7 05.txt, Persona 5 06.txt" + ByLastSeveral, several.EarlierNote(), "one file with one number beside two with two");
        }

        [Test]
        public static void AYearOrACountBehindTheWordDoesNotHideTheQuestionNumber()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();

            // After a year, a "Q05" later in the name is the question number.
            ImportPlan plan = QuestionImport.Plan(
                new[] { "C:\\q\\Anime Questions 2026 Q05 - Persona 4.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Anime Questions 2026 Q05 - Persona 4.txt", NameIn(plan, 5), "question 5");
            Check.True(NameIn(plan, 4) == null, "not question 4");
            Check.Equal(1, plan.Slots.Count(s => s != null), "one file");

            // A count or a short year from 16 to 99 behind "Questions": the number in front decides.
            foreach (string tail in new[] { " - Anime Questions 50.txt", " - Anime Questions 26.txt", " - Question 50.txt" })
            {
                List<string> files = Enumerable.Range(1, 15).Where(i => i != 7)
                    .Select(i => "C:\\q\\" + i.ToString("00") + tail).ToList();
                plan = QuestionImport.Plan(files, 15, AnyQuestion);
                for (int i = 1; i <= 15; i++)
                {
                    Check.Equal(i == 7 ? null : i.ToString("00") + tail, NameIn(plan, i), "'" + tail + "': question " + i);
                }

                plan = QuestionImport.Plan(new[] { "C:\\q\\05" + tail }, 15, AnyQuestion, full, listed);
                Check.Equal("05" + tail, NameIn(plan, 5), "'05" + tail + "' onto a full list is question 5");
                Check.Equal(1, plan.Slots.Count(s => s != null), "'05" + tail + "': one file");
            }

            // Behind the plural the count is passed over wherever the question number stands.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Anime Questions 50 - 08.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Anime Questions 50 - 08.txt", NameIn(plan, 8), "question 8");

            // "Question 16" stays what it says: a question that no game has.
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 16 - Persona 5.txt" }, 15, AnyQuestion, full, listed);
            Check.True(plan.Slots.All(s => s == null), "'Question 16 - Persona 5' is not question 5");
            plan = QuestionImport.Plan(new[] { "C:\\q\\Question 16.txt" }, 15, AnyQuestion, full, listed);
            Check.True(plan.Slots.All(s => s == null), "'Question 16' is no question of the game");
        }

        [Test]
        public static void TheAdviceForAnUnclearLetterWorksHoweverTheChoicesWriteTheirLetters()
        {
            string[][] styles =
            {
                new[] { "A: B", "B: A", "C: AB", "D: O" },
                new[] { "(A) B", "(B) A", "(C) AB", "(D) O" },
                new[] { "[A] B", "[B] A", "[C] AB", "[D] O" },
                new[] { "A\uFF1A B", "B\uFF1A A", "C\uFF1A AB", "D\uFF1A O" },
                new[] { "\uFF08A\uFF09B", "\uFF08B\uFF09A", "\uFF08C\uFF09AB", "\uFF08D\uFF09O" },
                new[] { "A) B", "B) A", "C) AB", "D) O" }
            };
            foreach (string[] style in styles)
            {
                string body = "T\nQ\n\n\n" + string.Join("\n", style) + "\n";

                // "B: " and the text of choice B, as the message advises.
                QuestionFileResult advised = QuestionFile.Parse(body + "B: A", "x.txt");
                Check.True(advised.IsValid, "'B: A' with the choice '" + style[1] + "': " + string.Join(" | ", advised.Errors));
                Check.Equal(AnswerChoice.B, advised.Question.Correct, "'B: A' with the choice '" + style[1] + "' is choice B");

                // The whole line of the choice, and the letter of the first choice with its text.
                QuestionFileResult whole = QuestionFile.Parse(body + style[1], "x.txt");
                Check.True(whole.IsValid, "the whole line '" + style[1] + "'");
                Check.Equal(AnswerChoice.B, whole.Question.Correct, "the whole line '" + style[1] + "' is choice B");
                QuestionFileResult first = QuestionFile.Parse(body + "(A) B", "x.txt");
                Check.True(first.IsValid, "'(A) B' with the choice '" + style[0] + "'");
                Check.Equal(AnswerChoice.A, first.Question.Correct, "'(A) B' with the choice '" + style[0] + "' is choice A");

                // A letter that goes with the text of another choice is still refused.
                QuestionFileResult crossed = QuestionFile.Parse(body + "B: B", "x.txt");
                Check.False(crossed.IsValid, "'B: B' with the choice '" + style[0] + "': letter B, text of choice A");
                Check.True(crossed.Problems.Contains(QuestionFileProblem.AnswerUnclear), "'B: B' / '" + style[0] + "': the answer is unclear");
            }
        }

        [Test]
        public static void ALetterIsUnclearWhenTheChoicesCarryTheirLettersInAnotherOrder()
        {
            // Lines that were moved after they were lettered.
            const string moved = "T\nQ\n\n\nB: Naruto\nA: Bleach\nD: One Piece\nC: Akira\n";
            foreach (string answer in new[] { "B", "(B)", "Answer: B", "b", "Choice B", "A", "D" })
            {
                QuestionFileResult result = QuestionFile.Parse(moved + answer, "x.txt");
                Check.False(result.IsValid, "'" + answer + "': the choice in that place or the choice with that letter?");
                Check.True(result.Problems.Contains(QuestionFileProblem.AnswerUnclear), "'" + answer + "': the answer is unclear");
                Check.Contains("letters of their own in another order", string.Join(" | ", result.Errors), "'" + answer + "': the message says why");
                Check.False(string.Join(" | ", result.Errors).Contains("Naruto") || string.Join(" | ", result.Errors).Contains("Bleach"),
                    "'" + answer + "': the message does not name a choice");
            }

            // The whole line says which choice is meant.
            QuestionFileResult whole = QuestionFile.Parse(moved + "B: Naruto", "x.txt");
            Check.True(whole.IsValid, "'B: Naruto' is the line of the first choice");
            Check.Equal(AnswerChoice.A, whole.Question.Correct, "the first choice");

            // Only two lines were swapped: a letter whose choice stands in its own place is clear.
            const string swapped = "T\nQ\n\n\nA: Naruto\nC: Bleach\nB: One Piece\nD: Akira\n";
            QuestionFileResult inPlace = QuestionFile.Parse(swapped + "A", "x.txt");
            Check.True(inPlace.IsValid, "'A' names the choice that is lettered A and stands first");
            Check.Equal(AnswerChoice.A, inPlace.Question.Correct, "choice A");
            Check.False(QuestionFile.Parse(swapped + "B", "x.txt").IsValid, "'B' could be the second choice or the one lettered B");

            // Letters in the order of the places are what they always were.
            QuestionFileResult ordered = QuestionFile.Parse("T\nQ\n\n\nA: Naruto\nB: Bleach\nC: One Piece\nD: Akira\nB", "x.txt");
            Check.True(ordered.IsValid, "'B' with choices lettered in order");
            Check.Equal(AnswerChoice.B, ordered.Question.Correct, "choice B");

            // Titles that only begin like letters are no lettering: two of four are not enough.
            QuestionFileResult titles = QuestionFile.Parse("T\nQ\n\n\nNaruto\nD.Gray-man\nBleach\nB-Daman\nB", "x.txt");
            Check.True(titles.IsValid, "'B' with the titles 'D.Gray-man' and 'B-Daman' among the choices: " + string.Join(" | ", titles.Errors));
            Check.Equal(AnswerChoice.B, titles.Question.Correct, "choice B");
        }

        [Test]
        public static void FullWidthLettersAreLettersToo()
        {
            const string plain = "T\nQ\n\n\nNaruto\nBleach\nAkira\nMonster\n";
            foreach (string answer in new[] { "\uFF22", "\uFF42", "\uFF08\uFF22\uFF09", "\uFF22\uFF0E", "(\uFF22)", "Answer: \uFF22", "Choice \uFF22" })
            {
                QuestionFileResult result = QuestionFile.Parse(plain + answer, "x.txt");
                Check.True(result.IsValid, "a full-width letter B on line 9 (" + answer.Length + " characters): " + string.Join(" | ", result.Errors));
                Check.Equal(AnswerChoice.B, result.Question.Correct, "choice B");
            }

            // Choices that are written with full-width letters and a full-width colon.
            const string lettered = "T\nQ\n\n\n\uFF21\uFF1ANaruto\n\uFF22\uFF1ABleach\n\uFF23\uFF1AAkira\n\uFF24\uFF1AMonster\n";
            foreach (string answer in new[] { "\uFF22", "B", "\uFF22\uFF1ABleach", "B: Bleach", "Bleach" })
            {
                QuestionFileResult result = QuestionFile.Parse(lettered + answer, "x.txt");
                Check.True(result.IsValid, "'" + answer.Length + " characters' with full-width lettering: " + string.Join(" | ", result.Errors));
                Check.Equal(AnswerChoice.B, result.Question.Correct, "choice B");
            }

            Check.False(QuestionFile.Parse(lettered + "\uFF21\uFF1ABleach", "x.txt").IsValid, "the letter A with the text of choice B is refused");

            // The doubt is the same in either width: a letter that is also the text of another choice.
            foreach (string body in new[]
            {
                "T\nQ\n\n\n\uFF22\nA\nAB\nO\n",
                "T\nQ\n\n\nA: \uFF22\nB: A\nC: AB\nD: O\n",
                "T\nQ\n\n\n\uFF21\uFF1A\uFF22\n\uFF22\uFF1A\uFF21\n\uFF23\uFF1AAB\n\uFF24\uFF1AO\n"
            })
            {
                foreach (string answer in new[] { "B", "\uFF22", "(B)" })
                {
                    QuestionFileResult result = QuestionFile.Parse(body + answer, "x.txt");
                    Check.False(result.IsValid, "a letter B that is also the text of the first choice, in either width");
                    Check.True(result.Problems.Contains(QuestionFileProblem.AnswerUnclear), "the answer is unclear");
                }
            }
        }

        [Test]
        public static void ALineOfMoreThanAThousandCharactersIsRefused()
        {
            Check.Equal(1000, QuestionFile.MaximumLineLength, "the longest line of a question file");
            string[] names =
            {
                "the topic", "the question", "the question", "the question", "choice A", "choice B", "choice C", "choice D", "the correct answer"
            };

            // A file with one of its nine lines of a given length. The long text is Japanese; where it is
            // a choice, line 9 names that choice by its letter; where it is line 9, it is the text of
            // choice B (as far as a choice can be that long).
            Func<int, int, string> file = (line, length) =>
            {
                string text = string.Concat(Enumerable.Range(0, length).Select(i => (char)('\u3042' + (i * 7 + line) % 80)));
                var lines = new List<string> { "Topic", "Question", "more", "and more", "Alpha", "Bravo", "Charlie", "Delta", "B" };
                lines[line] = text;
                if (line >= 4 && line <= 7)
                {
                    lines[8] = ((char)('A' + line - 4)).ToString();
                }
                else if (line == 8)
                {
                    lines[5] = text.Substring(0, Math.Min(length, QuestionFile.MaximumLineLength));
                }

                return string.Join("\r\n", lines);
            };

            for (int line = 0; line < 9; line++)
            {
                string label = "line " + (line + 1);
                QuestionFileResult longest = QuestionFile.Parse(file(line, QuestionFile.MaximumLineLength), "x.txt");
                Check.True(longest.IsValid, label + " of 1,000 characters is taken: " + string.Join(" | ", longest.Errors));
                if (line == 0)
                {
                    Check.Equal(QuestionFile.MaximumLineLength, longest.Question.Topic.Length, "the topic is whole");
                }

                // Round 9 (AN-3): line 9 has a limit of its own, 40 characters higher, so that a letter or a
                // label fits before a choice of 1,000 characters.
                int most = line == 8 ? QuestionFile.MaximumAnswerLength : QuestionFile.MaximumLineLength;
                foreach (int length in new[] { most + 1, 5000, 300000 })
                {
                    string text = file(line, length);
                    QuestionFileResult result = QuestionFile.Parse(text, "x.txt");
                    string what = label + " of " + length + " characters";
                    Check.False(result.IsValid, what + " is refused");
                    Check.True(result.Question == null, what + ": no question is made of the file");
                    Check.Sequence(new[] { QuestionFileProblem.LineTooLong }, result.Problems, what + ": the kind of the problem");
                    Check.Equal(1, result.Errors.Count, what + ": one sentence");
                    Check.Equal(
                        "Line " + (line + 1) + " (" + names[line] + ") is too long: "
                        + (line == 8 ? "it can have 1,040 characters at most." : "a line can have 1,000 characters at most.")
                        + (line >= 4 && line <= 7 ? AlsoLineNine : string.Empty),
                        result.Errors[0],
                        what + ": the sentence");
                    Check.Equal(0, result.Warnings.Count, what + ": nothing else is said");
                }
            }

            // The sentence gives neither a word nor the length of a line - least of all of line 9.
            QuestionFileResult answer = QuestionFile.Parse(file(8, 1234), "x.txt");
            Check.False(answer.Errors[0].Contains("\u3042") || answer.Errors[0].Contains("1234") || answer.Errors[0].Contains("1,234"),
                "the sentence about line 9 keeps the line and its length to itself");

            // Several lines.
            Func<int[], QuestionFileResult> severalLong = which =>
            {
                var lines = new List<string> { "Topic", "Question", "more", "and more", "Alpha", "Bravo", "Charlie", "Delta", "B" };
                foreach (int line in which)
                {
                    // (Longer than the limit of line 9 as well, which is the higher one since round 9.)
                    lines[line - 1] = new string((char)('a' + line), QuestionFile.MaximumAnswerLength + line);
                }

                return QuestionFile.Parse(string.Join("\n", lines), "x.txt");
            };
            Check.Equal("Lines 1 and 3 are too long: a line can have 1,000 characters at most.", severalLong(new[] { 1, 3 }).Errors[0], "two lines");
            Check.Equal("Lines 2, 3 and 9 are too long: a line can have 1,000 characters at most, and line 9 can have 1,040.", severalLong(new[] { 2, 3, 9 }).Errors[0], "three lines");
            Check.Equal(
                "Lines 2 and 5 are too long: a line can have 1,000 characters at most." + AlsoLineNine,
                severalLong(new[] { 2, 5, 9 }).Errors[0],
                "three lines, a choice among them: line 9 is not named");
            Check.Equal(
                "Lines 1, 2, 3, 4, 5, 6, 7 and 8 are too long: a line can have 1,000 characters at most." + AlsoLineNine,
                severalLong(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }).Errors[0],
                "all nine lines");
            Check.Sequence(new[] { QuestionFileProblem.LineTooLong }, severalLong(new[] { 2, 5, 9 }).Problems, "several lines are one problem");

            // Nothing else is said of such a file, whatever else is wrong with it.
            string overlong = new string('x', QuestionFile.MaximumLineLength + 1);
            QuestionFileResult alsoBlank = QuestionFile.Parse("Topic\n" + overlong + "\n\n\nAlpha\n\nCharlie\nDelta\nEcho", "x.txt");
            Check.Sequence(new[] { QuestionFileProblem.LineTooLong }, alsoBlank.Problems, "a blank choice and a wrong answer beside a line that is too long");

            // A file with too few lines is that, however long its lines.
            QuestionFileResult tooFew = QuestionFile.Parse("Topic\n" + overlong + "\nAlpha\nBravo", "x.txt");
            Check.Sequence(new[] { QuestionFileProblem.TooFewLines }, tooFew.Problems, "four lines, one of them very long");

            // Lines behind the ninth are not looked at.
            const string good = "Topic\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nBravo";
            QuestionFileResult behind = QuestionFile.Parse(good + "\n" + new string('x', 20000) + "\n14\n8\n15", "x.txt");
            Check.True(behind.IsValid, "a very long tenth line does not matter: " + string.Join(" | ", behind.Errors));
            Check.Equal(AnswerChoice.B, behind.Question.Correct, "the answer of that file");

            // Blanks around a line and characters that cannot be seen are not counted.
            string full = new string('y', QuestionFile.MaximumLineLength);
            QuestionFileResult padded = QuestionFile.Parse(
                new string(' ', 400) + full + new string('\t', 300) + "\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nBravo", "x.txt");
            Check.True(padded.IsValid, "1,000 characters between blanks and tabs: " + string.Join(" | ", padded.Errors));
            Check.Equal(full, padded.Question.Topic, "the topic without the blanks around it");
            QuestionFileResult unseen = QuestionFile.Parse(
                "\uFEFF" + full.Substring(0, 500) + new string('\u200B', 50) + full.Substring(500) + "\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nBravo", "x.txt");
            Check.True(unseen.IsValid, "1,000 characters and fifty that cannot be seen: " + string.Join(" | ", unseen.Errors));
            QuestionFileResult inside = QuestionFile.Parse(
                full.Substring(0, 500) + " " + full.Substring(500) + "\nQuestion\n\n\nAlpha\nBravo\nCharlie\nDelta\nBravo", "x.txt");
            Check.Sequence(new[] { QuestionFileProblem.LineTooLong }, inside.Problems, "a blank inside the line counts: 1,001 characters");

            // A file as large as a file can be, all of it one line, is read and refused at once.
            string dir = Path.Combine(Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "one line.txt");
                File.WriteAllText(path, "Topic\r\n" + new string('z', (int)QuestionFile.MaximumFileBytes - 200) + "\r\n\r\n\r\nAlpha\r\nBravo\r\nCharlie\r\nDelta\r\nBravo\r\n", new UTF8Encoding(false));
                var watch = System.Diagnostics.Stopwatch.StartNew();
                QuestionFileResult large = QuestionFile.Load(path);
                watch.Stop();
                Check.Sequence(new[] { QuestionFileProblem.LineTooLong }, large.Problems, "a file of nearly 1 MB whose second line is nearly all of it");
                Check.True(watch.ElapsedMilliseconds < 2000, "such a file is read and refused in less than two seconds (" + watch.ElapsedMilliseconds + " ms)");
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>The plan for files of these names (without folder and ending), chosen into an empty list.</summary>
        private static ImportPlan PlanOf(params string[] names)
        {
            return QuestionImport.Plan(names.Select(n => "C:\\q\\" + n + ".txt").ToArray(), 15, AnyQuestion);
        }

        /// <summary>The same onto a list that is full of other files.</summary>
        private static ImportPlan PlanOntoAFullList(params string[] names)
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            return QuestionImport.Plan(names.Select(n => "C:\\q\\" + n + ".txt").ToArray(), 15, AnyQuestion, full, listed);
        }

        private const string PassedOverOne =
            " begins with a number that was not taken for its question number: it was taken for Question {0} by another number in its name,"
            + " because too few of the files chosen with it begin with a number of their own.";

        private const string PassedOverSeveral =
            " begin with numbers that were not taken for their question numbers: they were taken by other numbers in their names,"
            + " because too few of the files chosen with them begin with a number of their own.";

        private const string ByItsStartOne =
            " was taken for Question {0} by the number it begins with, and not for Question {1} by the later number in its name.";

        private const string ByItsStartSeveral =
            " were taken by the numbers they begin with, and not by the later numbers in their names.";

        private const string NotTakenOne =
            " has a number in its name that was not taken for a question number: the files chosen with it are not numbered in the same way.";

        private const string NotTakenSeveral =
            " have numbers in their names that were not taken for question numbers: the files chosen with them are not numbered in the same way.";

        // "Each file" was not true of a batch with a file without a number, or with one that is read again in its place.
        private const string StartAtZero =
            "The numbers in the file names start at 0, so the numbered files were taken for the question one higher than the number in the name.";

        private const string InNameOrder = "None of the chosen files has a question number in its name, so they were taken in the order of their names.";

        private const string InNameOrderRange =
            "None of the chosen files has a question number from 1 to 15 in its name, so they were taken in the order of their names.";

        private const string InNameOrderCounts =
            "None of the chosen files has a question number that counts in its name, so they were taken in the order of their names.";

        private const string PassedOverSharedOne =
            " begins with a number that was not taken for its question number: it was taken for Question {0} by another number in its name,"
            + " because more than one of the chosen files begins with {1}.";   // The shared number, which may be another file's.

        private const string PassedOverSharedSeveral =
            " begin with numbers that were not taken for their question numbers: they were taken by other numbers in their names,"
            + " because more than one of the chosen files begins with {0}.";

        private const string ByLastOne =
            " was taken for Question {0} by the last number in its name, and not for Question {1} by the first.";

        private const string ByLastSeveral =
            " were taken by the last numbers in their names, and not by the first.";

        private const string ByFirstSeveral =
            " were taken by the first numbers in their names, and not by the last.";

        private const string ZeroOne =
            " carries the number 0, which no question has: the names were not read as counting from 0.";

        private const string ZeroSeveral =
            " carry the number 0, which no question has: the names were not read as counting from 0.";

        private const string OwnPlaceOne =
            " has no question number of its own in its name and was put at the first free place: Question {0}.";

        private const string NotImportedOwn =
            " was not imported: its name has no question number of its own and no question was free."
            + " Use a question's Browse... button to replace its file, or Clear All to start a new list.";

        private const string NotImportedNoNumber =
            " was not imported: its name has no question number from 1 to 15 and no question was free."
            + " Use a question's Browse... button to replace its file, or Clear All to start a new list.";

        /// <summary>Fifteen topics for the names of a set.</summary>
        private static readonly string[] Topics =
        {
            "Naruto", "Bleach", "Akira", "Monster", "Gundam", "Lupin", "Haikyu", "Trigun", "Berserk", "Pokemon", "Digimon", "Slayers",
            "Clannad", "Noragami", "Baccano"
        };

        /// <summary>The names of a set for the numbers from..to, each made from its number and a topic.</summary>
        private static string[] SetOf(int from, int to, Func<int, string, string> name)
        {
            return Enumerable.Range(from, to - from + 1).Select(i => name(i, Topics[i - from])).ToArray();
        }

        /// <summary>The names and some more.</summary>
        private static string[] With(string[] set, params string[] more)
        {
            return set.Concat(more).ToArray();
        }

        /// <summary>Checks that the files of a set stand at the questions from <paramref name="first"/> on, in their order.</summary>
        private static void CheckSet(ImportPlan plan, string[] set, int first, string what)
        {
            for (int i = 0; i < set.Length; i++)
            {
                Check.Equal(set[i] + ".txt", NameIn(plan, first + i), what + ": question " + (first + i));
            }
        }

        [Test]
        public static void ANumberInFrontThatIsPassedOverIsNamedInTheRemark()
        {
            // One file numbered in front, a title that ends in a number and a file without one: fewer
            // than half begin with a number and two of three end in one, so all are read by the last
            // number - and the remark names the file that began with another number.
            ImportPlan plan = PlanOf("4 - Final Fantasy 7", "Persona 5", "Akira");
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 7), "read by its last number");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Akira.txt", NameIn(plan, 1), "the file without a number takes the first free question");
            Check.Contains("4 - Final Fantasy 7.txt" + string.Format(PassedOverOne, 7), plan.EarlierNote(), "the remark names the file and the question");

            plan = PlanOf("3 - Apollo 13", "Persona 5", "Akira 7");
            Check.Equal("3 - Apollo 13.txt", NameIn(plan, 13), "read by its last number");
            Check.Equal("3 - Apollo 13.txt" + string.Format(PassedOverOne, 13), plan.EarlierNote(), "the remark, and nothing else");

            // A set that is numbered at the end, with a title that begins with a number.
            var files = new List<string> { "7 Seeds 12" };
            files.AddRange(Enumerable.Range(1, 15).Where(i => i != 12).Select(i => "Naruto " + i.ToString("00")));
            plan = PlanOf(files.ToArray());
            Check.Equal("7 Seeds 12.txt", NameIn(plan, 12), "question 12");
            Check.Equal("Naruto 07.txt", NameIn(plan, 7), "question 7");
            Check.Equal("7 Seeds 12.txt" + string.Format(PassedOverOne, 12), plan.EarlierNote(), "the remark beside a set numbered at the end");

            // Several such files.
            plan = PlanOf("3x3 Eyes 02", "11eyes 04", "Naruto 01", "Bleach 03", "Akira 05", "Monster 06");
            Check.Equal("3x3 Eyes 02.txt", NameIn(plan, 2), "question 2");
            Check.Equal("11eyes 04.txt", NameIn(plan, 4), "question 4");
            Check.Equal("3x3 Eyes 02.txt, 11eyes 04.txt" + PassedOverSeveral, plan.EarlierNote(), "the remark for two files");

            // Only a number that a question could have is spoken of: 1 to 15, or 0 to 14 beside names that count from 0.
            Check.Equal(string.Empty, PlanOf("88 - Area 03", "Naruto 01", "Bleach 02").EarlierNote(), "'88 - Area 03' beside files numbered at the end");
            Check.Equal(string.Empty, PlanOf("16 - Naruto 4", "Bleach 2", "Akira 3").EarlierNote(), "a file that begins with 16");
            Check.Equal(string.Empty, PlanOf("0 - Naruto 4", "Bleach 2", "Akira 3").EarlierNote(), "a file that begins with 0 beside names that count from 1");
            Check.Equal("15 - Naruto 4.txt" + string.Format(PassedOverOne, 4), PlanOf("15 - Naruto 4", "Bleach 2", "Akira 3").EarlierNote(), "a file that begins with 15");
            Check.Equal(
                StartAtZero + " 14 - Akira 02.txt" + string.Format(PassedOverOne, 3),
                PlanOf("Naruto 00", "Bleach 01", "14 - Akira 02").EarlierNote(), "a file that begins with 14 beside names that count from 0");
            Check.Equal(StartAtZero, PlanOf("Naruto 00", "Bleach 01", "15 - Akira 02").EarlierNote(), "a file that begins with 15 beside names that count from 0");

            // A file whose two numbers say the same question is where it says.
            Check.Equal(string.Empty, PlanOf("3 - Naruto 3", "Bleach 2", "Akira 1").EarlierNote(), "'3 - Naruto 3' read by its last number is question 3 all the same");

            // Where the numbers in front count, this remark is not made (another one may be: see the next test).
            Check.False(PlanOf("4 - Final Fantasy 7", "Persona 5").EarlierNote().Contains("not taken for"), "a file that keeps its number in front");
            plan = PlanOf("00 - Naruto", "01 - Bleach", "02 - Akira");
            Check.Equal(StartAtZero, plan.EarlierNote(), "a set that counts from 0 in front: only that is said");

            // Two files that begin with the same number are not numbered there, and are not named ...
            plan = PlanOf("12-00", "12-03");
            Check.Equal(StartAtZero, plan.EarlierNote(), "'12-00' and '12-03'");

            // ... but a file beside them that begins with a number of its own is.
            plan = PlanOf("12-00", "12-03", "5 - Naruto 9");
            Check.Equal("5 - Naruto 9.txt", NameIn(plan, 10), "counted from 0 like the two others");
            Check.Equal(
                StartAtZero + " 5 - Naruto 9.txt" + string.Format(PassedOverSharedOne, 10, 12), plan.EarlierNote(),
                "the remark names the third file only, with the reason that holds here");

            // A file with the word "Question" goes by the word and is not named; it does not count
            // as a second file that begins with the same number either.
            Check.Equal(string.Empty, PlanOntoAFullList("05 - Question 7").EarlierNote(), "'05 - Question 7'");
            plan = PlanOf("5 - Question 3", "5 - Naruto 9", "Akira 2", "Bleach 4");
            Check.Equal("5 - Question 3.txt", NameIn(plan, 3), "the word decides");
            Check.Equal("5 - Naruto 9.txt", NameIn(plan, 9), "read by its last number");
            Check.Equal("5 - Naruto 9.txt" + string.Format(PassedOverOne, 9), plan.EarlierNote(), "the file without the word is named");

            // A file that is only read again where the list has it is not named.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[2] = "C:\\q\\4 - Final Fantasy 7.txt";
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\4 - Final Fantasy 7.txt", "C:\\q\\Persona 5.txt", "C:\\q\\Akira 9.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 3), "read again in its row");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Akira 9.txt", NameIn(plan, 9), "question 9");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing is said of a file that stays where it is");
        }

        [Test]
        public static void ANumberThatWasNotCountedIsNotCalledNoNumber()
        {
            // A single number among files without numbers is as likely part of a title. The files are
            // taken in the order of their names, and that is said.
            ImportPlan plan = PlanOf("Akira 7", "Bleach", "Naruto", "Monster");
            Check.Equal("Akira 7.txt", NameIn(plan, 1), "name order");
            Check.True(NameIn(plan, 7) == null, "nothing went to question 7");
            Check.Equal(InNameOrderCounts, plan.EarlierNote(), "titles in the order of their names: nothing to remark");

            // Onto a full list such files are not imported, and the reason is not "no number from 1 to 15".
            plan = PlanOntoAFullList("Akira 7", "Bleach", "Naruto", "Monster");
            Check.True(plan.Slots.All(s => s == null), "no file was imported");
            Check.Equal(
                "Akira 7.txt, Bleach.txt, Monster.txt, Naruto.txt were not imported: their names have no question number that counts and no question was free."
                + " Use a question's Browse... button to replace its file, or Clear All to start a new list."
                + " Akira 7.txt" + NotTakenOne,
                plan.EarlierNote(), "the reason, and the remark about the number");

            plan = PlanOntoAFullList("Top 10 anime", "Akira 7", "Bleach", "Naruto", "Monster");
            Check.Contains("their names have no question number that counts and no question was free.", plan.EarlierNote(), "the reason for five files");
            Check.Contains(" Akira 7.txt, Top 10 anime.txt" + NotTakenSeveral, plan.EarlierNote(), "the remark for two files, in the order of their names");

            // A number no question has is no such number, and a name without a number neither.
            Check.Equal(InNameOrderRange, PlanOf("Area 88", "Bleach", "Naruto").EarlierNote(), "'Area 88'");
            plan = PlanOntoAFullList("Area 88", "Bleach", "Naruto");
            Check.Contains("their names have no question number from 1 to 15 and no question was free", plan.EarlierNote(), "files without a usable number");
            Check.False(plan.EarlierNote().Contains("not taken for"), "nothing about a number that was not taken");

            // A file whose number another file has is "of its own", as before, and is not named again.
            plan = PlanOf("Question 05", "Persona 5");
            Check.Contains("Persona 5.txt has no question number of its own in its name", plan.EarlierNote(), "the remark about the title");
            Check.False(plan.EarlierNote().Contains("not taken for"), "no second remark about that file");

            // ... also when another number of its name was simply not counted.
            plan = PlanOf("Question 05", "Persona 5 Part 2", "Bleach", "Naruto");
            Check.Equal(
                "Bleach.txt, Naruto.txt, Persona 5 Part 2.txt have no question number of their own in their names and were put at the first free places: Questions 1, 2 and 3.",
                plan.EarlierNote(), "a title with the number of another file and a second number");

            // A number in front has the remark of its own, and not this one as well.
            plan = PlanOf("03 - Bleach", "Akira", "Naruto", "Monster");
            Check.Equal(
                InNameOrderCounts + " 03 - Bleach.txt begins with a number that was not taken for a question number: too few of the files chosen with it begin with a number of their own.",
                plan.EarlierNote(), "the remark about a number in front");

            // Two alike titles beside a set numbered in front: their numbers would turn the set's
            // counting round, so they are not taken - and the remark does not say "no number".
            plan = PlanOf("01 - Naruto", "02 - Bleach", "Kaisen 0", "Kaisen 5");
            Check.Equal("01 - Naruto.txt", NameIn(plan, 1), "question 1");
            Check.Equal("02 - Bleach.txt", NameIn(plan, 2), "question 2");
            Check.False(plan.CountedFromZero, "the set in front counts from 1");
            Check.Contains("Kaisen 0.txt, Kaisen 5.txt have no question number that counts in their names", plan.EarlierNote(), "the two titles");
            Check.Contains("Kaisen 5.txt" + NotTakenOne, plan.EarlierNote(), "the 5 that was not taken");

            // Files put at free places beside a numbered file: "that counts" when one of them begins with a number.
            plan = PlanOf("Question 1", "03 - Bleach", "Akira", "Naruto");
            Check.Equal(
                "03 - Bleach.txt, Akira.txt, Naruto.txt have no question number that counts in their names and were put at the first free places: Questions 2, 3 and 4."
                + " 03 - Bleach.txt begins with a number that was not taken for a question number: too few of the files chosen with it begin with a number of their own.",
                plan.EarlierNote(), "the files that were put at free places, and the one remark about the number in front");

            // A number behind a number in front that no question has.
            plan = PlanOf("Question 2", "88 - Area 5", "Bleach", "Naruto", "Monster");
            Check.Equal(
                "88 - Area 5.txt, Bleach.txt, Monster.txt, Naruto.txt have no question number that counts in their names and were put at the first free places: Questions 1, 3, 4 and 5."
                + " 88 - Area 5.txt" + NotTakenOne,
                plan.EarlierNote(), "'88 - Area 5' beside a file with the word");

            // Beside a title that another file's number sets aside, the wording is "of their own".
            plan = PlanOf("Question 05", "Persona 5", "Akira 7", "Bleach", "Monster");
            Check.Equal(
                "Akira 7.txt, Bleach.txt, Monster.txt, Persona 5.txt have no question number of their own in their names and were put at the first free places: Questions 1, 2, 3 and 4."
                + " Akira 7.txt" + NotTakenOne,
                plan.EarlierNote(), "a title with the number of another file and a title with a number that was not taken");
            plan = PlanOf("Question 1", "88 - Area", "Akira", "Bleach");
            Check.Equal(
                "88 - Area.txt, Akira.txt, Bleach.txt have no question number from 1 to 15 in their names and were put at the first free places: Questions 2, 3 and 4.",
                plan.EarlierNote(), "a number in front that no question has is not remarked on");

            // Two files with numbers in front that were not counted.
            plan = PlanOf("03 - Bleach", "04 - Naruto", "Akira", "Monster", "Trigun");
            Check.Equal(
                InNameOrderCounts + " 03 - Bleach.txt, 04 - Naruto.txt begin with numbers that were not taken for question numbers: too few of the files chosen with them begin with a number of their own.",
                plan.EarlierNote(), "the remark for two files");

            // Beside names that count from 0 the usable numbers are 0 to 14.
            plan = PlanOf("Question 00", "Question 01", "Top 15 anime", "Akira");
            Check.Contains("Akira.txt, Top 15 anime.txt have no question number from 0 to 14 in their names", plan.EarlierNote(), "the 15 of a title beside a set that counts from 0");
            plan = PlanOf("Question 00", "Question 01", "Question 04", "Persona 4");
            Check.Equal("Question 04.txt", NameIn(plan, 5), "question 5");
            Check.Contains("Persona 4.txt has no question number of its own in its name", plan.EarlierNote(), "a title whose number, taken one higher, another file has");

            // A file that is read again where it stands is not remarked on.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[1] = "C:\\q\\Akira 7.txt";
            plan = QuestionImport.Plan(new[] { "C:\\q\\Akira 7.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Akira 7.txt", NameIn(plan, 2), "read again in its row");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing is said");
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\Akira 7.txt", "C:\\q\\Bleach.txt", "C:\\q\\Naruto.txt", "C:\\q\\Monster.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Akira 7.txt", NameIn(plan, 2), "read again in its row beside files without numbers");
            Check.False(plan.EarlierNote().Contains("Akira 7.txt has a number"), "the file that stays where it is is not remarked on");
        }

        [Test]
        public static void AFileTakenForTheNumberItBeginsWithIsNamedWhenTheBatchDoesNotShowIt()
        {
            // A title that begins with a number, in a pair numbered at the end: half of the files
            // begin with a number, so that number is taken - and the page says so.
            ImportPlan plan = PlanOf("7 Seeds 01", "Naruto 02");
            Check.Equal("7 Seeds 01.txt", NameIn(plan, 7), "taken for the number it begins with");
            Check.Equal("Naruto 02.txt", NameIn(plan, 2), "question 2");
            Check.Equal("7 Seeds 01.txt" + string.Format(ByItsStartOne, 7, 1), plan.EarlierNote(), "the remark names both questions");

            // The pair that cannot be told from it.
            plan = PlanOf("4 - Final Fantasy 7", "Persona 5");
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 4), "question 4");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.Equal("4 - Final Fantasy 7.txt" + string.Format(ByItsStartOne, 4, 7), plan.EarlierNote(), "the remark");

            // One file alone, and two such files.
            Check.Equal("4 - Final Fantasy 7.txt" + string.Format(ByItsStartOne, 4, 7), PlanOntoAFullList("4 - Final Fantasy 7").EarlierNote(), "one file alone");
            plan = PlanOf("7 Seeds 01", "11eyes 02", "Naruto 03", "Bleach 04");
            Check.Equal("7 Seeds 01.txt", NameIn(plan, 7), "question 7");
            Check.Equal("11eyes 02.txt", NameIn(plan, 11), "question 11");
            Check.Equal("7 Seeds 01.txt, 11eyes 02.txt" + ByItsStartSeveral, plan.EarlierNote(), "the remark for two files");

            // A batch that shows it is numbered in front: another file begins with its question
            // number and has no other one, and no file went by a number it does not begin with.
            Check.Equal(string.Empty, PlanOf("4 - Final Fantasy 7", "05 - Bleach", "06 - Akira").EarlierNote(), "beside files that are plainly numbered in front");

            Check.Equal(string.Empty, PlanOf("Question 3 v2", "4 - Final Fantasy 7", "05 - Bleach").EarlierNote(), "a file with the word beside them changes nothing");
            Check.Equal(StartAtZero, PlanOf("00 - Naruto 4", "01 - Bleach", "02 - Akira").EarlierNote(), "beside files that are plainly numbered in front, from 0");

            // Without such a file the batch does not show it ...
            Check.Equal(
                "4 - Final Fantasy 7.txt, 9 - Persona 5.txt" + ByItsStartSeveral,
                PlanOf("4 - Final Fantasy 7", "9 - Persona 5").EarlierNote(), "two files that both carry a later number");

            // ... and neither does a batch in which a file went by a number it does not begin with.
            plan = PlanOf("05 - Bleach", "7 Seeds 01", "Naruto 02");
            Check.Equal("7 Seeds 01.txt", NameIn(plan, 7), "question 7");
            Check.Equal("Naruto 02.txt", NameIn(plan, 2), "question 2");
            Check.Equal("7 Seeds 01.txt" + string.Format(ByItsStartOne, 7, 1), plan.EarlierNote(), "beside a file numbered in front and a file numbered at the end");

            // A file with the word "Question" shows nothing about the others.
            Check.Equal(
                "4 - Final Fantasy 7.txt" + string.Format(ByItsStartOne, 4, 7),
                PlanOf("Question 3 v2", "4 - Final Fantasy 7").EarlierNote(), "beside a file with the word");

            // Only a later number that a question could have, and that is another number, is spoken of.
            Check.Equal(string.Empty, PlanOf("4 - Area 88", "Persona 5").EarlierNote(), "'4 - Area 88': no question has 88");
            Check.Equal(string.Empty, PlanOf("4 - Final Fantasy 16", "Persona 5").EarlierNote(), "a later 16");
            Check.Equal("4 - Final Fantasy 15.txt" + string.Format(ByItsStartOne, 4, 15), PlanOf("4 - Final Fantasy 15", "Persona 5").EarlierNote(), "a later 15");
            Check.Equal(string.Empty, PlanOf("4 - Jujutsu Kaisen 0", "Persona 5").EarlierNote(), "a later 0 beside names that count from 1");
            Check.Equal(string.Empty, PlanOf("3 - Naruto 3", "Bleach 2").EarlierNote(), "the same number twice");

            // Beside names that count from 0 both questions are one higher than the numbers.
            plan = PlanOf("00 - Naruto 4", "01 - Bleach", "Akira 6");
            Check.Equal("00 - Naruto 4.txt", NameIn(plan, 1), "question 1");
            Check.Equal("Akira 6.txt", NameIn(plan, 7), "question 7");
            Check.Equal(StartAtZero + " 00 - Naruto 4.txt" + string.Format(ByItsStartOne, 1, 5), plan.EarlierNote(), "the remark beside names that count from 0");
            Check.Equal(
                StartAtZero + " 00 - Naruto 14.txt" + string.Format(ByItsStartOne, 1, 15),
                PlanOf("00 - Naruto 14", "01 - Bleach", "Akira 6").EarlierNote(), "a later 14 beside names that count from 0");
            Check.Equal(StartAtZero, PlanOf("00 - Naruto 15", "01 - Bleach", "Akira 6").EarlierNote(), "a later 15 beside names that count from 0");

            // Two files that begin with the same number are not taken by it, and are not named.
            Check.Equal(StartAtZero, PlanOf("12-00", "12-03").EarlierNote(), "'12-00' and '12-03'");

            // A file that is read again where the list has it is not named.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[2] = "C:\\q\\4 - Final Fantasy 7.txt";
            plan = QuestionImport.Plan(new[] { "C:\\q\\4 - Final Fantasy 7.txt", "C:\\q\\Persona 5.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 3), "read again in its row");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing is said of a file that stays where it is");
        }

        [Test]
        public static void FilesAreNumberedAlikeWhateverTheirCapitalsBlanksAndTopics()
        {
            // The same words around the number, written with other capitals and blanks: one set.
            ImportPlan plan = PlanOf("Anime quiz 01", "anime  Quiz 02", "ANIME quiz 03", "anime quiz 04", "Jujutsu Kaisen 0");
            Check.Equal("Anime quiz 01.txt", NameIn(plan, 1), "question 1");
            Check.Equal("anime quiz 04.txt", NameIn(plan, 4), "question 4");
            Check.False(plan.CountedFromZero, "the 0 of the title does not make the set count from 0");

            // Numbers in front are alike whatever follows them.
            plan = PlanOf("00 - Naruto", "01 - Bleach", "02 - Akira");
            Check.Equal("00 - Naruto.txt", NameIn(plan, 1), "question 1");
            Check.Equal("02 - Akira.txt", NameIn(plan, 3), "question 3");
            Check.True(plan.CountedFromZero, "a set in front with another topic in every name counts from 0");

            // A file that keeps its number in front holds that question against a title.
            plan = PlanOf("04 - Bleach", "05 - Naruto", "Persona 5", "Akira 7");
            Check.Equal("04 - Bleach.txt", NameIn(plan, 4), "question 4");
            Check.Equal("05 - Naruto.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Akira 7.txt", NameIn(plan, 7), "question 7");
            Check.Equal("Persona 5.txt", NameIn(plan, 1), "the title takes the first free question");
            Check.Equal(0, plan.Skipped.Count, "no file was left out");
            Check.Equal("Persona 5.txt has no question number of its own in its name and was put at the first free place: Question 1.", plan.EarlierNote(), "the remark");
        }

        [Test]
        public static void ACountBehindTheWordIsToldFromAQuestionNumberAtItsLimits()
        {
            // After a count from 16 to 99 a later "Q08" counts, as after a year.
            Check.Equal("Anime Question 50 Q08.txt", NameIn(PlanOntoAFullList("Anime Question 50 Q08"), 8), "'Anime Question 50 Q08' is question 8");

            // 100 is the first number that is a year or a count; 99 behind the singular stays what it says.
            Check.Equal("Question 100 - 5.txt", NameIn(PlanOntoAFullList("Question 100 - 5"), 5), "'Question 100 - 5' is question 5");
            Check.True(PlanOntoAFullList("Question 99 - 5").Slots.All(s => s == null), "'Question 99 - 5' is no question of the game");

            // A number in front helps only when a question can have it.
            Check.True(PlanOntoAFullList("2026 Question 16 - Persona 5").Slots.All(s => s == null), "'2026 Question 16 - Persona 5' is not question 5");
            Check.Equal("08 - Question 50.txt", NameIn(PlanOntoAFullList("08 - Question 50"), 8), "'08 - Question 50' is question 8");
        }

        [Test]
        public static void ALetterIsUnclearWhenAnotherChoiceIsWrittenWithIt()
        {
            // A letter that stands twice: the choice in that place, or the other one written with it?
            const string twice = "T\nQ\n\n\nB: Naruto\nB: Bleach\nC: Akira\nD: Monster\n";
            foreach (string answer in new[] { "B", "(B)", "Answer: B", "b" })
            {
                QuestionFileResult result = QuestionFile.Parse(twice + answer, "x.txt");
                Check.False(result.IsValid, "'" + answer + "' when two choices are written with a B");
                Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, "'" + answer + "': the answer is unclear");
                Check.Contains("(lines that were moved, or a letter that stands twice)", result.Errors[0], "'" + answer + "': the message says why");
                Check.Contains("copy the whole line of the correct choice to line 9", result.Errors[0], "'" + answer + "': the message says what to write");
                Check.False(result.Errors[0].Contains("Naruto") || result.Errors[0].Contains("Bleach"), "'" + answer + "': the message does not name a choice");
            }

            // A letter that no choice is written with can only be meant by its place; a letter that
            // only the choice in its place is written with is clear.
            QuestionFileResult first = QuestionFile.Parse(twice + "A", "x.txt");
            Check.True(first.IsValid, "'A' when no choice is written with an A: " + string.Join(" | ", first.Errors));
            Check.Equal(AnswerChoice.A, first.Question.Correct, "the first choice");
            QuestionFileResult third = QuestionFile.Parse(twice + "C", "x.txt");
            Check.True(third.IsValid, "'C' when only the third choice is written with a C");
            Check.Equal(AnswerChoice.C, third.Question.Correct, "the third choice");

            // The whole line says which of the two is meant.
            Check.Equal(AnswerChoice.A, QuestionFile.Parse(twice + "B: Naruto", "x.txt").Question.Correct, "'B: Naruto' is the first choice");
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(twice + "B: Bleach", "x.txt").Question.Correct, "'B: Bleach' is the second choice");

            // The letter of the last place twice.
            const string last = "T\nQ\n\n\nA: Naruto\nB: Bleach\nC: Akira\nC: Monster\n";
            Check.False(QuestionFile.Parse(last + "C", "x.txt").IsValid, "'C' when the third and the fourth choice are written with a C");
            QuestionFileResult fourth = QuestionFile.Parse(last + "D", "x.txt");
            Check.True(fourth.IsValid, "'D' when no choice is written with a D");
            Check.Equal(AnswerChoice.D, fourth.Question.Correct, "the fourth choice");

            // A choice that has lost its letter, among choices that stand in their places: every
            // letter is the choice in that place.
            const string lost = "T\nQ\n\n\nA: Osaka\nB: Kyoto\nC Nara\nD: Kamakura\n";
            for (int i = 0; i < 4; i++)
            {
                QuestionFileResult three = QuestionFile.Parse(lost + (char)('A' + i), "x.txt");
                Check.True(three.IsValid, "'" + (char)('A' + i) + "' when the third choice has lost its colon: " + string.Join(" | ", three.Errors));
                Check.Equal((AnswerChoice)i, three.Question.Correct, "the choice in that place");
            }

            // Three lettered choices are lettering: when two of them were moved, their letters are unclear ...
            const string movedThree = "T\nQ\n\n\nB: Naruto\nA: Bleach\nAkira\nD: Monster\n";
            foreach (string answer in new[] { "A", "B" })
            {
                QuestionFileResult result = QuestionFile.Parse(movedThree + answer, "x.txt");
                Check.False(result.IsValid, "'" + answer + "' when three choices are lettered and two of them were moved");
                Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, "'" + answer + "': the answer is unclear");
            }

            // ... and the letters of the two others are not.
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(movedThree + "C", "x.txt").Question.Correct, "'C' is the choice without a letter, in the third place");
            Check.Equal(AnswerChoice.D, QuestionFile.Parse(movedThree + "D", "x.txt").Question.Correct, "'D' is the choice written with a D, in its place");

            // Two choices that begin like letters are titles, wherever they stand.
            foreach (string titles in new[]
            {
                "T\nQ\n\n\nB-Daman\nNaruto\nBleach\nD.Gray-man\n",
                "T\nQ\n\n\nB-Daman\nA.I.\nBleach\nNaruto\n",
                "T\nQ\n\n\nNaruto\nBleach\nB-Daman\nB-Project\n"
            })
            {
                QuestionFileResult result = QuestionFile.Parse(titles + "B", "x.txt");
                Check.True(result.IsValid, "'B' with two titles that begin like letters among the choices: " + string.Join(" | ", result.Errors));
                Check.Equal(AnswerChoice.B, result.Question.Correct, "the second choice");
            }

            // Letters in brackets and in full width that were moved are letters in another order too.
            foreach (string moved in new[]
            {
                "T\nQ\n\n\n(B) Naruto\n(A) Bleach\n(D) One Piece\n(C) Akira\n",
                "T\nQ\n\n\n[B] Naruto\n[A] Bleach\n[D] One Piece\n[C] Akira\n",
                "T\nQ\n\n\n\uFF22\uFF1ANaruto\n\uFF21\uFF1ABleach\n\uFF24\uFF1AOne Piece\n\uFF23\uFF1AAkira\n",
                "T\nQ\n\n\n\uFF08\uFF22\uFF09Naruto\n\uFF08\uFF21\uFF09Bleach\n\uFF08\uFF24\uFF09One Piece\n\uFF08\uFF23\uFF09Akira\n"
            })
            {
                QuestionFileResult result = QuestionFile.Parse(moved + "B", "x.txt");
                Check.False(result.IsValid, "'B' with moved choices that begin with '" + moved.Substring(6, 3) + "'");
                Check.Contains("letters of their own in another order", result.Errors[0], "the message says why");

                // "B: Naruto" is the line of the first choice, whatever way that choice writes its B.
                QuestionFileResult whole = QuestionFile.Parse(moved + "B: Naruto", "x.txt");
                Check.True(whole.IsValid, "'B: Naruto' with moved choices that begin with '" + moved.Substring(6, 3) + "': " + string.Join(" | ", whole.Errors));
                Check.Equal(AnswerChoice.A, whole.Question.Correct, "the first choice");
            }
        }

        [Test]
        public static void TheLineLimitIsWrittenTheSameWayWhateverTheLanguageOfWindows()
        {
            var before = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                // German writes a thousand as "1.000", French as "1 000".
                foreach (string culture in new[] { "de-DE", "fr-FR", "ja-JP" })
                {
                    System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo(culture);
                    QuestionFileResult result = QuestionFile.Parse("T\n" + new string('x', 1001) + "\n\n\nKyoto\nOsaka\nNara\nKobe\nB", "x.txt");
                    Check.False(result.IsValid, "a line of 1,001 characters (" + culture + ")");
                    Check.Contains("a line can have 1,000 characters at most", string.Join(" | ", result.Errors), "the limit in the message (" + culture + ")");
                }
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = before;
            }
        }

        /// <summary>The reading of a file with these four choices and this line 9.</summary>
        private static QuestionFileResult WithAnswer(string[] choices, string answer)
        {
            return QuestionFile.Parse("T\nQ\n\n\n" + string.Join("\n", choices) + "\n" + answer, "x.txt");
        }

        /// <summary>What the messages of a check call a file: its choices and line 9, readable in any console.</summary>
        private static string Named(string[] choices, string answer)
        {
            return string.Concat(("'" + answer + "' with " + string.Join(" | ", choices))
                .Select(c => c < 127 ? c.ToString() : "\\u" + ((int)c).ToString("X4")));
        }

        private static void CheckAnswer(AnswerChoice expected, string answer, params string[] choices)
        {
            QuestionFileResult result = WithAnswer(choices, answer);
            Check.True(result.IsValid, Named(choices, answer) + " is read: " + string.Join(" | ", result.Errors));
            Check.Equal(expected, result.Question.Correct, Named(choices, answer));
        }

        private static void CheckRefused(QuestionFileProblem expected, string reason, string answer, params string[] choices)
        {
            QuestionFileResult result = WithAnswer(choices, answer);
            Check.Sequence(new[] { expected }, result.Problems, Named(choices, answer) + ": the kind of the problem");
            Check.Contains(reason, result.Errors[0], Named(choices, answer) + ": the reason");
        }

        private const string NoChoice = "is not the same as any of the four answer choices";
        private const string LetterOrTheText = "names one answer choice by its letter and another by its text";
        private const string LettersInAnotherOrder = "letters of their own in another order";

        [Test]
        public static void ASignBehindALabelBelongsToTheAnswerWhereAChoiceBeginsWithIt()
        {
            string[] numbers = { "5", "-5", "10", "0" };
            string[] wideNumbers = { "\uFF15", "\uFF0D\uFF15", "\uFF11\uFF10", "\uFF10" };
            const string wideAnswer = "\uFF21\uFF4E\uFF53\uFF57\uFF45\uFF52";   // "Answer" in full-width letters
            foreach (string label in new[] { "The answer is ", "Answer ", "Correct answer ", "The correct answer is ", wideAnswer + "\u3000", "Answer: ", "The answer is: " })
            {
                CheckAnswer(AnswerChoice.B, label + "-5", numbers);
                CheckAnswer(AnswerChoice.B, label + "\uFF0D\uFF15", wideNumbers);
                CheckAnswer(AnswerChoice.B, label + "\u20135", "5", "\u20135", "10", "0");
                CheckAnswer(AnswerChoice.B, label + "\u20145", "5", "\u20145", "10", "0");
                CheckAnswer(AnswerChoice.A, label + "5", numbers);
            }

            CheckAnswer(AnswerChoice.B, "The answer is -10 degrees", "10 degrees", "-10 degrees", "0 degrees", "-20 degrees");
            CheckAnswer(AnswerChoice.B, "Answer =LOVE", "LOVE", "=LOVE", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "Answer \uFF1DLOVE", "LOVE", "\uFF1DLOVE", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "Answer :re", "re", ":re", "Bleach", "Akira");
        }

        [Test]
        public static void ASignBehindALabelIsKeptUntilQuotesAndTheFullStopAreOff()
        {
            // The answer at the end of a sentence, or in quotation marks: still the choice with the sign.
            CheckAnswer(AnswerChoice.B, "The answer is =LOVE.", "LOVE", "=LOVE", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "The answer is \"=LOVE\".", "LOVE", "=LOVE", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "The answer is \"=LOVE.\"", "LOVE", "=LOVE", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "The answer is -5.", "5", "-5", "10", "0");

            // What stands behind the label is tried as it is written before anything is taken off.
            CheckAnswer(AnswerChoice.B, "Answer \"Another\"", "Another", "\"Another\"", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "Answer: \"Another\"", "Another", "\"Another\"", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "Answer: K.", "K", "K.", "Bleach", "Akira");
        }

        [Test]
        public static void ASignBehindALabelIsReadAlsoWithoutAnOppositeChoice()
        {
            string[] wide = { "\uFF2E\uFF41\uFF52\uFF55\uFF54\uFF4F", "\uFF0D\uFF11\uFF15", "\uFF1D\uFF2C\uFF2F\uFF36\uFF25", "\uFF11\uFF10" };
            foreach (string label in new[] { "Answer ", "The answer is " })
            {
                CheckAnswer(AnswerChoice.B, label + wide[1], wide);
                CheckAnswer(AnswerChoice.C, label + wide[2], wide);
            }
        }

        [Test]
        public static void ASignBehindALabelMayBeTypedInAnotherWayThanInTheChoice()
        {
            // In another width or as another dash it is still the sign of that choice, never one of the label.
            foreach (string label in new[] { "Answer ", "The answer is " })
            {
                CheckAnswer(AnswerChoice.B, label + "\uFF1DLOVE", "LOVE", "=LOVE", "Bleach", "Akira");
                CheckAnswer(AnswerChoice.B, label + "=love", "LOVE", "\uFF1DLOVE", "Bleach", "Akira");
                CheckAnswer(AnswerChoice.B, label + "\uFF1Are", "re", ":re", "Bleach", "Akira");
                foreach (string dash in new[] { "-", "\uFF0D", "\u2010", "\u2013", "\u2014", "\u2015", "\u2212" })
                {
                    CheckAnswer(AnswerChoice.B, label + dash + "$5", "$5", "-$5", "$10", "$0");
                    CheckAnswer(AnswerChoice.B, label + dash + "5", "5", "-5", "10", "0");
                    CheckAnswer(AnswerChoice.B, label + "-x", "x", dash + "x", "0", "1");
                    CheckAnswer(AnswerChoice.B, label + "\"" + dash + "x\".", "x", "-x", "0", "1");
                }

                CheckAnswer(AnswerChoice.B, label + "\uFF0D$5", "A: $5", "B: -$5", "C: $10", "D: $0");
            }

            // Two choices with that sign: nobody can say which.
            CheckRefused(QuestionFileProblem.AnswerUnclear, "matches more than one", "Answer \u2014x", "x", "-x", "\u2013x", "1");

            // Only the sign: what is behind it has to be written as in the choice, with and without a sign.
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "Answer \uFF0D\uFF15", "5", "-5", "10", "0");
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "Answer \uFF15", "5", "-5", "10", "0");

            // Without a label, and where no sign is there, the line stays what it was.
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "\uFF0Dx", "x", "-x", "0", "1");
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "Answer \uFF4C", "l", "-l", "0", "1");
        }

        [Test]
        public static void ALineThatIsUnclearWithoutItsSignIsRefusedAsUnclear()
        {
            CheckRefused(QuestionFileProblem.AnswerUnclear, LetterOrTheText, "Answer = B", "B", "A", "AB", "O");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "Answer = B", "B: Naruto", "A: Bleach", "C: Akira", "D: Monster");
        }

        [Test]
        public static void ASignThatTouchesTheLabelIsUnclearWhereBothReadingsAreChoices()
        {
            CheckRefused(QuestionFileProblem.AnswerUnclear, "matches more than one", "Answer:re", "re", ":re", "Bleach", "Akira");
            CheckRefused(QuestionFileProblem.AnswerUnclear, "matches more than one", "The answer is\uFF1Are", "re", ":re", "Bleach", "Akira");
            CheckRefused(QuestionFileProblem.AnswerUnclear, "matches more than one", "Answer=LOVE", "LOVE", "=LOVE", "Bleach", "Akira");

            // One of the two only, or a second sign: one meaning.
            CheckAnswer(AnswerChoice.B, "Answer:re", "Naruto", ":re", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.A, "Answer:re", "re", "Naruto", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "Answer::re", "re", ":re", "Bleach", "Akira");
            CheckAnswer(AnswerChoice.B, "Answer:-5", "5", "-5", "10", "0");
            CheckAnswer(AnswerChoice.B, "Answer\u3000:re", "re", ":re", "Bleach", "Akira");
        }

        [Test]
        public static void ASignBehindALabelIsTakenOffWhereNoChoiceBeginsWithIt()
        {
            string[] numbers = { "5", "-5", "10", "0" };
            CheckAnswer(AnswerChoice.A, "Answer - 5", numbers);
            CheckAnswer(AnswerChoice.A, "Answer \u2013 5", numbers);
            CheckAnswer(AnswerChoice.A, "Answer = 5", numbers);
            CheckAnswer(AnswerChoice.A, "Answer =5", numbers);
            foreach (string sign in new[] { ":", "-", "\u2013", "\u2014", "=", "\uFF1A", "\uFF0D", "\uFF1D" })
            {
                CheckAnswer(AnswerChoice.B, "Answer " + sign + "Bleach", "Naruto", "Bleach", "Akira", "Monster");
                CheckAnswer(AnswerChoice.B, "Answer " + sign + " \"Bleach\".", "Naruto", "Bleach", "Akira", "Monster");
            }
        }

        [Test]
        public static void ADashDirectlyBeforeADigitIsNeverTakenOff()
        {
            foreach (string answer in new[] { "Answer -5", "The answer is \u20135", "Answer \u20145", "Answer \uFF0D5", "Answer -\uFF15", "Answer: -5" })
            {
                CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, answer, "5", "10", "15", "20");
            }

            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "Answer -.5", ".5", "1", "2", "3");
        }

        [Test]
        public static void ADashBehindABlankAndBeforeADigitIsAMinusSignAndNotTheSignOfALetter()
        {
            // "A -5" is not the letter A in front of a 5: a 5 on line 9 was read as choice A, which
            // is minus five. Nothing is taken off such a choice, and the host is told that line 9
            // is none of the choices.
            string[] signed = { "A -5", "B 5", "C -10", "D 10" };
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "5", signed);
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "10", signed);
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "-5", signed);

            // The whole line of the choice, or its letter, says which one is meant.
            CheckAnswer(AnswerChoice.A, "A -5", signed);
            CheckAnswer(AnswerChoice.B, "B 5", signed);
            CheckAnswer(AnswerChoice.A, "A", signed);
            CheckAnswer(AnswerChoice.C, "C", signed);

            // The same for the other dashes people type for a minus sign, and for ".5".
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "5", "A \u20135", "B 5", "C \u201410", "D 10");
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, ".5", "A -.5", "B 5", "C -1", "D 1");

            // With a blank on both sides the dash is the sign of the letter, as before ...
            string[] spaced = { "A - 5", "B - 10", "C - 15", "D - 20" };
            CheckAnswer(AnswerChoice.A, "5", spaced);
            CheckAnswer(AnswerChoice.C, "15", spaced);
            CheckAnswer(AnswerChoice.B, "B", spaced);

            // ... and so it is without any blank, and in front of a word.
            CheckAnswer(AnswerChoice.A, "5", "A-5", "B-10", "C-15", "D-20");
            CheckAnswer(AnswerChoice.B, "Bleach", "A -Naruto", "B -Bleach", "C -Akira", "D -Monster");

            // Line 9 is read in the same way: "A -5" was taken for choice A with the text 5.
            string[] numbers = { "5", "-5", "10", "0" };
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "A -5", numbers);
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, "B -5", numbers);
            CheckAnswer(AnswerChoice.A, "A - 5", numbers);
            CheckAnswer(AnswerChoice.B, "B: -5", numbers);
        }

        [Test]
        public static void ASignIsNotTakenOffALineWithoutALabel()
        {
            foreach (string answer in new[] { "=Bleach", "- Bleach", ": Bleach" })
            {
                CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, answer, "Naruto", "Bleach", "Akira", "Monster");
            }
        }

        [Test]
        public static void AnAbbreviationOfTwoCapitalsIsNoLetter()
        {
            foreach (string answer in new[] { "C", "c)", "Answer: C", "(C)" })
            {
                CheckAnswer(AnswerChoice.C, answer, "Lelouch", "C.C.", "Suzaku", "Kallen");
                CheckAnswer(AnswerChoice.C, answer, "D.C.", "Kanon", "Clannad", "Air");
            }

            CheckAnswer(AnswerChoice.C, "C", "B.C.", "A.D.", "C.E.", "B.C.E.");
            CheckAnswer(AnswerChoice.D, "D", "B.C.", "A.D.", "C.E.", "B.C.E.");
            CheckAnswer(AnswerChoice.B, "C.C.", "Lelouch", "C.C.", "Suzaku", "Kallen");

            // Only this form: with a blank, in small letters, without the last full stop, with something
            // behind it, or in full-width letters it is still a letter behind a letter.
            foreach (string other in new[] { "C. C.", "c.c.", "C.c.", "C.C", "C) C.", "\uFF23\uFF0E\uFF23\uFF0E" })
            {
                foreach (string answer in new[] { "C", "(C)", "Answer: C" })
                {
                    CheckRefused(QuestionFileProblem.AnswerUnclear, LetterOrTheText, answer, "Lelouch", other, "Suzaku", "Kallen");
                }
            }
        }

        [Test]
        public static void ALetterOrALabelFitsBeforeAChoiceOfAThousandCharacters()
        {
            // Whatever the answer and however line 9 gives it, the file is taken: no message tells the
            // host that line 9 repeats the one very long choice.
            Check.Equal(1040, QuestionFile.MaximumAnswerLength, "the longest line 9");
            foreach (int length in new[] { 998, 999, 1000 })
            {
                var choices = new[] { new string('n', length), "Bleach", "Akira", "Monster" };
                for (int i = 0; i < 4; i++)
                {
                    string letter = ((char)('A' + i)).ToString();
                    foreach (string answer in new[]
                    {
                        letter, choices[i], letter + ": " + choices[i], "The correct answer is: " + choices[i],
                        "The correct answer is: \"(" + letter + "): " + choices[i] + "\"."
                    })
                    {
                        QuestionFileResult result = WithAnswer(choices, answer);
                        string what = "a choice of " + length + " characters, answer " + letter + " in " + answer.Length + " characters";
                        Check.True(result.IsValid, what + ": " + string.Join(" | ", result.Errors));
                        Check.Equal((AnswerChoice)i, result.Question.Correct, what);
                    }
                }
            }
        }

        [Test]
        public static void AMessageAboutALongLineDoesNotChangeWithTheAnswer()
        {
            // One choice (or the topic beside a choice of the longest length) is too long: one and the
            // same message, whichever choice line 9 names and however it is written.
            foreach (bool longTopic in new[] { false, true })
            {
                var choices = new[] { new string('n', longTopic ? 1000 : 1001), "Bleach", "Akira", "Monster" };
                var messages = new HashSet<string>();
                for (int i = 0; i < 4; i++)
                {
                    string letter = ((char)('A' + i)).ToString();
                    foreach (string answer in new[] { letter, choices[i], letter + ": " + choices[i], "The correct answer is: " + choices[i] })
                    {
                        QuestionFileResult result = QuestionFile.Parse(
                            (longTopic ? new string('t', 1001) : "T") + "\nQ\n\n\n" + string.Join("\n", choices) + "\n" + answer, "x.txt");
                        messages.Add(string.Join(" | ", result.Errors) + " / " + string.Join(" | ", result.Warnings));
                    }
                }

                Check.Equal(1, messages.Count, longTopic ? "the topic is too long: one message for every answer" : "choice A is too long: one message for every answer");
            }
        }

        [Test]
        public static void LineNineHasALimitOfItsOwn()
        {
            string[] choices = { "Naruto", "Bleach", "Akira", "Monster" };
            CheckRefused(QuestionFileProblem.AnswerNotAChoice, NoChoice, new string('x', 1040), choices);
            CheckRefused(
                QuestionFileProblem.LineTooLong,
                "Line 9 (the correct answer) is too long: it can have 1,040 characters at most.",
                new string('x', 1041),
                choices);

            // Written the same way whatever the language of Windows (German writes "1.040").
            var before = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                CheckRefused(QuestionFileProblem.LineTooLong, "it can have 1,040 characters at most.", new string('x', 1041), choices);
            }
            finally
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = before;
            }
        }

        [Test]
        public static void ALetterIsUnclearWhenMovedLinesAreLetteredInAnyOtherWay()
        {
            foreach (string[] moved in new[]
            {
                new[] { "B\uFF0DNaruto", "A\uFF0DBleach", "C\uFF0DAkira", "D\uFF0DMonster" },
                new[] { "\u3010B\u3011Naruto", "\u3010A\u3011Bleach", "\u3010C\u3011Akira", "\u3010D\u3011Monster" },
                new[] { "B\u3001Naruto", "A\u3001Bleach", "C\u3001Akira", "D\u3001Monster" },
                new[] { "Choice B: Naruto", "Choice A: Bleach", "choice C: Akira", "Choice D: Monster" },
                new[] { "B Naruto", "A Bleach", "C Akira", "D Monster" },
                new[] { "\uFF22\u3000Naruto", "\uFF21\u3000Bleach", "\uFF23\u3000Akira", "\uFF24\u3000Monster" },
                new[] { "- B: Naruto", "- A: Bleach", "- C: Akira", "- D: Monster" },
                new[] { "Naruto (B)", "Bleach (A)", "Akira (C)", "Monster (D)" },
                new[] { "Naruto - B", "Bleach - A", "Akira - C", "Monster - D" },
                new[] { "B/ Naruto", "A /Bleach", "C / Akira", "D/Monster" }
            })
            {
                foreach (string answer in new[] { "B", "(B)", "Answer: B", "\uFF22", "A" })
                {
                    CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, answer, moved);
                }

                // The whole line of a choice says which one is meant.
                CheckAnswer(AnswerChoice.B, moved[1], moved);
            }

            // "Option A" is a letter by itself, so here the letter and the text together are needed.
            string[] options = { "Option B", "Option A", "Option C", "Option D" };
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "B", options);
            CheckAnswer(AnswerChoice.B, "B: Option A", options);

            string[] classes = { "Class D", "Class A", "Class B", "Class C" };
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", classes);

            // One dash in full width and three plain ones; one line that has lost its text.
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "B", "B\uFF0DNaruto", "A-Bleach", "C\uFF0DAkira", "D\uFF0DMonster");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "B", "B\uFF01 Naruto", "A! Bleach", "C! Akira", "D! Monster");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "A", "B", "A Bleach", "C Akira", "D Monster");
            CheckAnswer(AnswerChoice.A, "Class D", classes);
        }

        [Test]
        public static void DoubledBlanksDoNotHideMovedLetters()
        {
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "B", "Choice  B: Naruto", "Choice A: Bleach", "Choice C: Akira", "Choice D: Monster");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", "Class D", "Class\u3000A", "Class B", "Class C");
        }

        [Test]
        public static void TheRefusalOfMovedLinesDoesNotTellWhichLettersWereMoved()
        {
            // Only A and B stand in each other's place. The answers C and D get the same message, or the
            // refusal would tell the host that the answer is A or B.
            string[] moved = { "Hepatitis B", "Hepatitis A", "Hepatitis C", "Hepatitis D" };
            string[] messages = new[] { "A", "B", "C", "D" }
                .Select(answer => string.Join(" ", WithAnswer(moved, answer).Errors)).Distinct().ToArray();
            Check.Equal(1, messages.Length, "the number of different messages");
            Check.Contains("a letter does not say for certain which one is meant", messages[0], "the message");
        }

        [Test]
        public static void TitlesThatOnlyEndInALetterAreNotLettered()
        {
            CheckAnswer(AnswerChoice.D, "D", "Initial D", "Vitamin A", "Plan B", "Hepatitis C");
            CheckAnswer(AnswerChoice.D, "D", "Initial D.", "Vitamin A.", "Plan B.", "Hepatitis C.");
            CheckAnswer(AnswerChoice.D, "D", "Vitamin D", "Hepatitis A", "Hepatitis B", "Vitamin C");

            // The same sign or word beside the letter, on either side, makes it a letter of the choice.
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", "Initial (D)", "Vitamin (A)", "Plan (B)", "Hepatitis (C)");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", "Initial - D.", "Vitamin - A.", "Plan - B.", "Hepatitis - C.");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", "Initial D)", "Vitamin A)", "Plan B)", "Hepatitis C)");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", "Naruto D rank", "Bleach A rank", "Akira B rank", "Monster C rank");
        }

        [Test]
        public static void ALetterInItsOwnPlaceIsUnclearOnlyWhereTheWayOfLetteringIsUnknown()
        {
            // Of moved lines whose lettering the reader does not know, no letter is taken.
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "C", "B Naruto", "A Bleach", "C Akira", "D Monster");
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "C", "Naruto (B)", "Bleach (A)", "D.Gray-man (C)", "Monster (D)");

            // A title that begins like the letter does not make up for the letter behind it.
            CheckRefused(QuestionFileProblem.AnswerUnclear, LettersInAnotherOrder, "D", "Naruto (B)", "Bleach (C)", "Akira (D)", "D.Gray-man (A)");

            // Where line 9 is the whole text of the choice in that place, it is that choice.
            CheckAnswer(AnswerChoice.B, "Choice B", "Choice C", "Choice B", "Choice A", "Choice D");

            // A letter in front that it knows, or a choice that is nothing but the letter, is clear.
            CheckAnswer(AnswerChoice.C, "C", "B: Naruto", "A: Bleach", "C: Akira", "D: Monster");
            CheckAnswer(AnswerChoice.C, "c)", "D) Naruto", "b)", "C) Akira", "A) Monster");
            CheckAnswer(AnswerChoice.C, "(C)", "B", "A", "C", "D");
            CheckAnswer(AnswerChoice.C, "Answer: C", "\"B\"", "\"A\"", "\"C\"", "\"D\"");
        }

        [Test]
        public static void ALetterStaysClearWhereTheChoicesAreNotLetteredAlikeOrStandInOrder()
        {
            // In the order of their letters.
            CheckAnswer(AnswerChoice.B, "B", "A Naruto", "B Bleach", "C Akira", "D Monster");
            CheckAnswer(AnswerChoice.B, "B", "Choice A: Naruto", "Choice B: Bleach", "Choice C: Akira", "Choice D: Monster");
            CheckAnswer(AnswerChoice.B, "B", "Naruto (A)", "Bleach (B)", "Akira (C)", "Monster (D)");

            // Not four letters from A to D, or not four different ones.
            CheckAnswer(AnswerChoice.B, "B", "Type A", "Type B", "Type AB", "Type O");
            CheckAnswer(AnswerChoice.B, "B", "Type B", "Type A", "Type AB", "Type O");
            CheckAnswer(AnswerChoice.B, "B", "B Naruto", "A Bleach", "Akira", "Monster");
            CheckAnswer(AnswerChoice.B, "B", "B Naruto", "A Bleach", "E Akira", "D Monster");
            CheckAnswer(AnswerChoice.B, "B", "B Naruto", "A Bleach", "B Akira", "D Monster");

            // Not alike: other signs behind the letter, other words before it, not all at one end.
            CheckAnswer(AnswerChoice.B, "B", "B/ Naruto", "A Bleach", "C/ Akira", "D/ Monster");
            CheckAnswer(AnswerChoice.B, "B", "Class B Naruto", "Team A Bleach", "Class C Akira", "Class D Monster");
            CheckAnswer(AnswerChoice.B, "B", "B Naruto", "Bleach A", "C Akira", "D Monster");

            // Not alone: the letter is part of a word or a number.
            CheckAnswer(AnswerChoice.B, "B", "Beck", "Akira", "Clannad", "Durarara");
            CheckAnswer(AnswerChoice.B, "B", "1B", "1A", "1D", "1C");
            CheckAnswer(AnswerChoice.B, "B", "B1", "A1", "D1", "C1");
        }

        [Test]
        public static void AChoiceThatIsALetterInQuotesOrJapaneseSignsCountsLikeTheLetter()
        {
            foreach (string form in new[]
            {
                "\"{0}\"", "'{0}'", "\u201C{0}\u201D", "\u2018{0}\u2019", "\u00AB{0}\u00BB", "\uFF02{0}\uFF02", "\uFF07{0}\uFF07",
                "\u300C{0}\u300D", "\u300E{0}\u300F", "\u3010{0}\u3011", "\u3008{0}\u3009", "\u300A{0}\u300B", "\u3014{0}\u3015", "\uFF62{0}\uFF63",
                "\u300C {0} \u300D", "\" {0} \"", "{0}\u3002", "{0}\uFF61", "{0} \u3002"
            })
            {
                foreach (string[] letters in new[] { new[] { "B", "A" }, new[] { "b", "a" }, new[] { "\uFF22", "\uFF21" } })
                {
                    var choices = new[] { string.Format(form, letters[0]), string.Format(form, letters[1]), string.Format(form, "AB"), string.Format(form, "O") };
                    CheckRefused(QuestionFileProblem.AnswerUnclear, LetterOrTheText, "B", choices);
                    CheckRefused(QuestionFileProblem.AnswerUnclear, LetterOrTheText, "A", choices);
                    CheckAnswer(AnswerChoice.C, "C", choices);
                }
            }

            // In the order of their letters such choices are clear.
            CheckAnswer(AnswerChoice.B, "B", "\u300CA\u300D", "\u300CB\u300D", "\u300CC\u300D", "\u300CD\u300D");

            // One quotation mark is none.
            CheckAnswer(AnswerChoice.B, "B", "\"B", "Bleach", "Akira", "Monster");

            // Only the choice as it is written counts, not what stands behind its own letter.
            CheckAnswer(AnswerChoice.B, "B", "A: \"B\"", "B: \"A\"", "C: \"AB\"", "D: \"O\"");
        }

        [Test]
        public static void ALeadingKoreanConsonantIsNotCutFromTheNextOneOrFromAWholeSyllable()
        {
            foreach (string syllable in new[]
            {
                "\u1100\u1100\u1161", "\u1100\u115F\u1161", "\u115F\u1100\u1161", "\uA960\u1100\u1161", "\uA97C\uA97C\u1161", "\u1100\uA960\u1161",
                "\u1100\uAC00", "\u1100\uD7A3", "\uA97C\uAC00"
            })
            {
                string what = "the syllable " + string.Join(" ", syllable.Select(c => ((int)c).ToString("X4")));
                for (int place = 1; place < syllable.Length; place++)
                {
                    Check.Equal(1, TextCut.Before("x" + syllable + "y", 1 + place), what + ": not cut at " + place);
                    Check.Equal(1 + syllable.Length, TextCut.After("x" + syllable + "y", 1 + place), what + ": the next place after " + place);
                }
            }

            // Two whole syllables, a finished syllable and the next consonant, a consonant and a letter
            // of another script: a place.
            foreach (string two in new[] { "\uAC00\uAC01", "\uAC00\u1100", "\u1161\u1100", "\u11A8\uAC00", "\u1100a", "a\u1100", "\u1100\u3042" })
            {
                Check.Equal(1, TextCut.Before(two, 1), "a place between " + string.Join(" and ", two.Select(c => ((int)c).ToString("X4"))));
            }
        }

        [Test]
        public static void AShortenedTextKeepsNothingOfOneVeryLongCharacterAndStaysWholeBelowFive()
        {
            // As the comments of TextCut say.
            string accents = "Q" + new string('\u0301', 200) + " 05.txt";
            Check.Equal("... 05.txt", TextCut.Middle(accents, 40), "nothing is left of a beginning that is one very long character");
            Check.Equal(string.Empty, TextCut.Beginning(accents, 40), "the beginning itself");
            foreach (int most in new[] { 4, 3, 0, -1 })
            {
                Check.Equal("abcdefgh", TextCut.Middle("abcdefgh", most), "a length of " + most + " leaves the text whole");
            }

            Check.Equal("a...h", TextCut.Middle("abcdefgh", 5), "a length of 5 is the first that cuts");
        }

        [Test]
        public static void FullWidthBracketsAndColonsAroundALetterAreReadToo()
        {
            const string plain = "T\nQ\n\n\nNaruto\nBleach\nAkira\nMonster\n";
            foreach (string answer in new[] { "\uFF22\uFF1A", "B\uFF1A", "\uFF3B\uFF22\uFF3D", "\uFF3BB\uFF3D", "[\uFF22]", "\uFF08B\uFF09" })
            {
                QuestionFileResult result = QuestionFile.Parse(plain + answer, "x.txt");
                Check.True(result.IsValid, "a letter B with full-width signs on line 9 (" + string.Join(" ", answer.Select(c => ((int)c).ToString("X4"))) + "): " + string.Join(" | ", result.Errors));
                Check.Equal(AnswerChoice.B, result.Question.Correct, "choice B");
            }

            // Choices written with a full-width letter in brackets.
            foreach (string lettered in new[]
            {
                "T\nQ\n\n\n\uFF08\uFF21\uFF09Naruto\n\uFF08\uFF22\uFF09Bleach\n\uFF08\uFF23\uFF09Akira\n\uFF08\uFF24\uFF09Monster\n",
                "T\nQ\n\n\n\uFF3B\uFF21\uFF3DNaruto\n\uFF3B\uFF22\uFF3DBleach\n\uFF3B\uFF23\uFF3DAkira\n\uFF3B\uFF24\uFF3DMonster\n",
                "T\nQ\n\n\n(\uFF21) Naruto\n(\uFF22) Bleach\n(\uFF23) Akira\n(\uFF24) Monster\n"
            })
            {
                foreach (string answer in new[] { "Bleach", "B: Bleach", "B", "\uFF22" })
                {
                    QuestionFileResult result = QuestionFile.Parse(lettered + answer, "x.txt");
                    Check.True(result.IsValid, "'" + answer.Length + " characters' with a full-width letter in brackets before the choices: " + string.Join(" | ", result.Errors));
                    Check.Equal(AnswerChoice.B, result.Question.Correct, "choice B");
                }

                Check.False(QuestionFile.Parse(lettered + "A: Bleach", "x.txt").IsValid, "the letter A with the text of choice B is refused");
            }
        }

        // Round 9 (AN-3): no longer "The same holds for line 9", which has a higher limit of its own.
        private const string AlsoLineNine = " If line 9 repeats a choice, shorten it there as well.";

        [Test]
        public static void ALongLineNineIsNotNamedBesideALongChoice()
        {
            // Longer than the limit of line 9, which is the higher one since round 9 (AN-3).
            string longText = new string('k', QuestionFile.MaximumAnswerLength + 5);
            Func<string[], string> errorOf = lines => QuestionFile.Parse(string.Join("\n", lines), "x.txt").Errors[0];

            // Choice A is too long; line 9 repeats it, names it by its letter, or names another choice.
            string repeated = errorOf(new[] { "T", "Q", "", "", longText, "Bravo", "Charlie", "Delta", longText });
            string byLetter = errorOf(new[] { "T", "Q", "", "", longText, "Bravo", "Charlie", "Delta", "A" });
            string another = errorOf(new[] { "T", "Q", "", "", longText, "Bravo", "Charlie", "Delta", "Bravo" });
            Check.Equal("Line 5 (choice A) is too long: a line can have 1,000 characters at most." + AlsoLineNine, repeated, "choice A and line 9 too long");
            Check.Equal(repeated, byLetter, "the sentence is the same when line 9 is a letter");
            Check.Equal(repeated, another, "... and when it names another choice");

            // Two long choices and a long line 9: the two other choices are not ruled out either.
            string two = errorOf(new[] { "T", "Q", "", "", "Alpha", longText, longText + "x", "Delta", longText });
            Check.Equal("Lines 6 and 7 are too long: a line can have 1,000 characters at most." + AlsoLineNine, two, "choices B and C and line 9 too long");
            Check.Equal(two, errorOf(new[] { "T", "Q", "", "", "Alpha", longText, longText + "x", "Delta", "D" }), "the same sentence with a short line 9");

            // A long topic beside a long choice and a long line 9.
            Check.Equal(
                "Lines 1 and 8 are too long: a line can have 1,000 characters at most." + AlsoLineNine,
                errorOf(new[] { longText, "Q", "", "", "Alpha", "Bravo", "Charlie", longText, longText }),
                "the topic, choice D and line 9");

            // Where no choice is too long, a long line 9 is named: it cannot be the text of a choice.
            Check.Equal(
                "Line 9 (the correct answer) is too long: it can have 1,040 characters at most.",
                errorOf(new[] { "T", "Q", "", "", "Alpha", "Bravo", "Charlie", "Delta", longText }),
                "line 9 alone");
            Check.Equal(
                "Lines 1 and 9 are too long: a line can have 1,000 characters at most, and line 9 can have 1,040.",
                errorOf(new[] { longText, "Q", "", "", "Alpha", "Bravo", "Charlie", "Delta", longText }),
                "the topic and line 9");
        }

        [Test]
        public static void ALetterIsUnclearAlsoWhenItIsTheTextOfTheChoiceInItsPlace()
        {
            // Two lines were swapped after they were lettered. "B" is the second choice by its place
            // and by its text - and the first choice by the letter it is written with.
            const string moved = "T\nQ\n\n\nB: A\nA: B\nC: AB\nD: O\n";
            foreach (string answer in new[] { "B", "b", "(B)", "Answer: B", "\uFF22", "A", "(A)" })
            {
                QuestionFileResult result = QuestionFile.Parse(moved + answer, "x.txt");
                Check.False(result.IsValid, "'" + answer + "' with two lettered lines swapped is refused");
                Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, "'" + answer + "': the kind of the problem");
                Check.Contains("letters of their own in another order", result.Errors[0], "'" + answer + "': the reason");
            }

            // The whole line of a choice says which one is meant.
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(moved + "A: B", "x.txt").Question.Correct, "the whole second line");
            Check.Equal(AnswerChoice.A, QuestionFile.Parse(moved + "B: A", "x.txt").Question.Correct, "the whole first line");

            // A letter whose choice stands in its place is clear, and so is a text that is no letter.
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(moved + "C", "x.txt").Question.Correct, "the letter C");
            Check.Equal(AnswerChoice.D, QuestionFile.Parse(moved + "D", "x.txt").Question.Correct, "the letter D");
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(moved + "AB", "x.txt").Question.Correct, "the text AB");
            Check.Equal(AnswerChoice.D, QuestionFile.Parse(moved + "O", "x.txt").Question.Correct, "the text O");

            // The same choices in the order of their letters: letter, place and text agree.
            const string inOrder = "T\nQ\n\n\nA: A\nB: B\nC: AB\nD: O\n";
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(inOrder + "B", "x.txt").Question.Correct, "in order: B");
            Check.Equal(AnswerChoice.A, QuestionFile.Parse(inOrder + "A", "x.txt").Question.Correct, "in order: A");
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(inOrder + "AB", "x.txt").Question.Correct, "in order: AB");
        }

        [Test]
        public static void AChoiceThatIsADressedUpLetterCountsLikeTheLetter()
        {
            // Blood types written with a full stop or in brackets, not in the order of the letters:
            // "B" is the second choice by its place and the first by its text.
            foreach (string choices in new[] { "B.\nA.\nAB.\nO.\n", "(B)\n(A)\n(AB)\n(O)\n", "[B]\n[A]\nAB\nO\n", "b)\na)\nab)\no)\n" })
            {
                foreach (string answer in new[] { "B", "A" })
                {
                    QuestionFileResult result = QuestionFile.Parse("T\nQ\n\n\n" + choices + answer, "x.txt");
                    string what = "'" + answer + "' with the choices " + choices.Replace("\n", " ");
                    Check.False(result.IsValid, what + "is refused");
                    Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, what + ": the kind of the problem");
                    Check.Contains("names one answer choice by its letter and another by its text", result.Errors[0], what + ": the reason");
                }
            }

            // In the order of their letters such choices are clear.
            Check.Equal(AnswerChoice.B, QuestionFile.Parse("T\nQ\n\n\nA.\nB.\nC.\nD.\nB", "x.txt").Question.Correct, "A. B. C. D. with B");
            Check.Equal(AnswerChoice.B, QuestionFile.Parse("T\nQ\n\n\nA.\nB.\nC.\nD.\nB.", "x.txt").Question.Correct, "A. B. C. D. with B.");
            Check.Equal(AnswerChoice.C, QuestionFile.Parse("T\nQ\n\n\n(A)\n(B)\n(C)\n(D)\nC", "x.txt").Question.Correct, "(A) (B) (C) (D) with C");

            // "(A): B" is the letter A in front of the text B, like "(A) B" and "A: B".
            QuestionFileResult colon = QuestionFile.Parse("T\nQ\n\n\n(A): B\n(B): A\n(C): AB\n(D): O\nB", "x.txt");
            Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, colon.Problems, "B when choice A is written (A): B");
            Check.Contains("names one answer choice by its letter and another by its text", colon.Errors[0], "... and why");
            const string plain = "T\nQ\n\n\nNaruto\nBleach\nAkira\nMonster\n";
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(plain + "(B): Bleach", "x.txt").Question.Correct, "(B): Bleach on line 9");
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(plain + "\uFF08B\uFF09\uFF1ABleach", "x.txt").Question.Correct, "the same with full-width brackets and colon");
            Check.False(QuestionFile.Parse(plain + "(A): Bleach", "x.txt").IsValid, "(A): with the text of choice B is refused");

            // A dash or a full stop behind a bracketed letter belongs to the text.
            const string numbers = "T\nQ\n\n\n(A) -3\n(B) -5\n(C) .5\n(D) 5\n";
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(numbers + "-5", "x.txt").Question.Correct, "-5 is the text of choice B");
            Check.Equal(AnswerChoice.C, QuestionFile.Parse(numbers + ".5", "x.txt").Question.Correct, ".5 is the text of choice C");
            Check.Equal(AnswerChoice.D, QuestionFile.Parse(numbers + "5", "x.txt").Question.Correct, "5 is the text of choice D");
        }

        [Test]
        public static void TheLabelBeforeTheAnswerIsReadInFullWidthToo()
        {
            const string plain = "T\nQ\n\n\nNaruto\nBleach\nAkira\nMonster\n";
            const string wideAnswer = "\uFF21\uFF4E\uFF53\uFF57\uFF45\uFF52";   // "Answer" in full-width letters
            const string wideChoice = "\uFF23\uFF48\uFF4F\uFF49\uFF43\uFF45";   // "Choice" in full-width letters
            foreach (string answer in new[]
            {
                "Answer\uFF1AB", "Answer\uFF1A\uFF22", "Answer\uFF1A B", "Answer\uFF1ABleach", "Answer \uFF1A Bleach",
                wideAnswer + "\uFF1A\uFF22", wideAnswer + "\uFF1ABleach", wideAnswer + ": B", wideChoice + " \uFF22", wideChoice + " B",
                wideAnswer + "\uFF1A" + wideChoice + "\u3000\uFF22"
            })
            {
                QuestionFileResult result = QuestionFile.Parse(plain + answer, "x.txt");
                string what = "line 9 (" + string.Join(" ", answer.Select(c => ((int)c).ToString("X4"))) + ")";
                Check.True(result.IsValid, what + " is read: " + string.Join(" | ", result.Errors));
                Check.Equal(AnswerChoice.B, result.Question.Correct, what + ": choice B");
            }

            // A label does not make another text a choice.
            Check.False(QuestionFile.Parse(plain + "Answer\uFF1ATotoro", "x.txt").IsValid, "a text that is no choice stays one behind the label");
        }

        [Test]
        public static void ATextIsCutWhereACharacterEnds()
        {
            const string grin = "\uD83D\uDE00";                                              // one emoji: two chars
            const string family = "\uD83D\uDC68\u200D\uD83D\uDC69\u200D\uD83D\uDC67";          // man, woman and girl joined: eight chars
            const string wave = "\uD83D\uDC4B\uD83C\uDFFD";                                    // a waving hand with a skin tone
            const string flags = "\uD83C\uDDEF\uD83C\uDDF5\uD83C\uDDFA\uD83C\uDDF8";            // two flags: eight chars
            const string ga = "\u304B\u3099";                                                  // the kana ka and its voicing mark
            const string han = "\u1112\u1161\u11AB";                                           // a Korean syllable in three letters

            Check.Equal(1, TextCut.Before("a" + grin + "b", 2), "not between the halves of an emoji");
            Check.Equal(3, TextCut.After("a" + grin + "b", 2), "... the next place is behind it");
            Check.Equal(3, TextCut.Before("a" + grin + "b", 3), "behind the emoji is a place");
            Check.Equal(1, TextCut.Before("x" + ga + "y", 2), "not in front of the voicing mark of a kana");
            Check.Equal(1, TextCut.Before("xe\u0301y", 2), "not in front of an accent");
            Check.Equal(1, TextCut.Before("x\uFF76\uFF9Ey", 2), "not in front of a half-width voicing mark");
            Check.Equal(1, TextCut.Before("x\u2764\uFE0Fy", 2), "not in front of a variation selector");
            for (int place = 1; place < family.Length; place++)
            {
                Check.Equal(1, TextCut.Before("x" + family + "y", 1 + place), "not inside a joined emoji (place " + place + ")");
                Check.Equal(1 + family.Length, TextCut.After("x" + family + "y", 1 + place), "... the next place is behind it (place " + place + ")");
            }

            Check.Equal(0, TextCut.Before(wave, 2), "not in front of a skin tone");
            Check.Equal(4, TextCut.After(wave, 2), "... the next place is behind it");
            Check.Equal(0, TextCut.Before(flags, 2), "not inside the first flag");
            Check.Equal(4, TextCut.Before(flags, 4), "between two flags is a place");
            Check.Equal(4, TextCut.Before(flags, 6), "not inside the second flag");
            Check.Equal(4, TextCut.Before(flags, 5), "nor between the halves of one of its signs");
            Check.Equal(0, TextCut.Before(han, 1), "not behind the first letter of a Korean syllable");
            Check.Equal(0, TextCut.Before(han, 2), "not behind its second letter");
            Check.Equal(3, TextCut.Before(han + han, 3), "between two syllables is a place");
            Check.Equal(2, TextCut.Before("abc", 2), "plain letters can be cut anywhere");
            Check.Equal(3, TextCut.Before("abc", 7), "the end is a place");
            Check.Equal(0, TextCut.Before("abc", 0), "the start is a place");
            Check.Equal(0, TextCut.Before(null, 3), "no text");
            Check.Equal(0, TextCut.After(string.Empty, 3), "an empty text");

            Check.Equal("abc", TextCut.Beginning("abc", 5), "a short text is its own beginning");
            Check.Equal("ab", TextCut.Beginning("abcdef", 2), "the beginning of a plain text");
            Check.Equal("a", TextCut.Beginning("a" + grin + "b", 2), "the beginning stops in front of an emoji that has no room");
            Check.Equal("x", TextCut.Beginning("x" + ga + "y", 2), "... and in front of a kana whose mark has no room");
            Check.Equal(string.Empty, TextCut.Beginning(family + "y", 3), "a character that is longer than the room: nothing");
            Check.Equal("ef", TextCut.End("abcdef", 2), "the end of a plain text");
            Check.Equal("b", TextCut.End("a" + grin + "b", 2), "the end begins behind an emoji that has no room");
            Check.Equal(string.Empty, TextCut.Beginning(null, 3), "the beginning of no text");
        }

        [Test]
        public static void ALongFileNameIsGivenByItsBeginningAndItsEndInARemark()
        {
            Check.Equal(40, QuestionImport.ShownNameLength, "the longest name a remark spells out");
            string exact = new string('n', 36) + ".txt";
            Check.Equal(exact, QuestionImport.ShownName("C:\\q\\" + exact), "a name of 40 characters is given whole");
            string longer = "Question 05 " + new string('m', 60) + " the end.txt";
            string shown = QuestionImport.ShownName("C:\\q\\" + longer);
            Check.Equal("Question 05 mmmmmmmmmmm...mm the end.txt", shown, "a longer name: its beginning, three dots and its end");
            Check.Equal(40, shown.Length, "... which makes 40 characters");
            Check.Equal("abc", TextCut.Middle("abc", 2), "no room for a beginning, dots and an end: the text stays");
            Check.Equal("a...f", TextCut.Middle("abcdef", 5), "the shortest text with dots in it");

            // A Japanese name as a Mac stores it, every kana with its voicing mark apart: the cuts
            // fall between whole characters.
            string pair = "\u304B\u3099";
            string mac = QuestionImport.ShownName(string.Concat(Enumerable.Repeat(pair, 40)) + ".txt");
            Check.Equal(
                string.Concat(Enumerable.Repeat(pair, 11)) + "..." + string.Concat(Enumerable.Repeat(pair, 5)) + ".txt",
                mac,
                "eleven whole kana, three dots, five whole kana and the ending");

            // In a remark: two long names for one question.
            string first = "Question 05 " + new string('x', 60) + " first.txt";
            string second = "Question 05 " + new string('y', 70) + " second.txt";
            ImportPlan plan = QuestionImport.Plan(new[] { "C:\\q\\" + first, "C:\\q\\" + second }, 15, AnyQuestion);
            Check.Equal(first, NameIn(plan, 5), "the file with the shorter name is used, under its whole name");
            Check.Equal(
                "2 of the chosen files are named for Question 5: Question 05 xxxxxxxxxxx...xxxx first.txt was used and"
                + " Question 05 yyyyyyyyyyy...yyy second.txt was left out.",
                plan.EarlierNote(),
                "the remark gives both names by their beginning and end");
            Check.Sequence(new[] { "C:\\q\\" + second }, plan.Skipped, "the file that was left out, under its whole name");
        }

        [Test]
        public static void NamesWithFullWidthDigitsHaveOneOrder()
        {
            NaturalStringComparer order = NaturalStringComparer.Instance;
            Check.True(order.Compare("\uFF19", "10") < 0, "a full-width 9 comes before 10");
            Check.True(order.Compare("10", "A") < 0, "10 comes before A");
            Check.True(order.Compare("\uFF19", "A") < 0, "... and so the full-width 9 comes before A");
            Check.True(order.Compare("Q\uFF12", "Q10") < 0, "Q2 with a full-width digit comes before Q10");
            Check.True(order.Compare("Q\uFF11\uFF10", "Q9") > 0, "Q10 in full-width digits comes behind Q9");
            Check.True(order.Compare("Q\uFF10\uFF10\uFF12", "Q10") < 0, "full-width zeros in front are not counted");
            Check.True(order.Compare("Q\uFF12", "Q2") != 0, "two different names are never the same");

            string[] names =
            {
                "\uFF19", "9", "10", "\uFF11\uFF10", "A", "a", "Q2", "Q\uFF12", "Q10", "Q\uFF11\uFF10", "Q9 x", "Q\uFF19 x", "-", ":", "",
                "7 Seeds", "\uFF17 Seeds", "07", "\uFF10\uFF17", "Question 1", "Question \uFF11", "Question 01", "\u0663", "3"
            };
            foreach (string a in names)
            {
                foreach (string b in names)
                {
                    Check.Equal(Math.Sign(order.Compare(a, b)), -Math.Sign(order.Compare(b, a)), "two names compare the same both ways");
                    foreach (string c in names)
                    {
                        if (order.Compare(a, b) <= 0 && order.Compare(b, c) <= 0)
                        {
                            Check.True(
                                order.Compare(a, c) <= 0,
                                "the order has no circle (" + string.Join(" / ", new[] { a, b, c }.Select(n => string.Join(" ", n.Select(ch => ((int)ch).ToString("X4"))))) + ")");
                        }
                    }
                }
            }

            // So the places of files do not depend on the order in which they are handed over.
            string[] files = new[] { "\uFF19 kyu", "10 ju", "A ei", "B bi" }.Select(n => "C:\\q\\" + n + ".txt").ToArray();
            IList<string> once = QuestionImport.OrderForImport(files);
            Check.Sequence(new[] { "\uFF19 kyu", "10 ju", "A ei", "B bi" }.Select(n => "C:\\q\\" + n + ".txt").ToArray(), once, "9, 10, A, B");
            for (int turn = 1; turn < files.Length; turn++)
            {
                Check.Sequence(once, QuestionImport.OrderForImport(files.Skip(turn).Concat(files.Take(turn))), "the same from another start (" + turn + ")");
            }

            Check.Sequence(once, QuestionImport.OrderForImport(files.Reverse()), "the same from the other end");
        }

        /// <summary>The same onto a full list whose files were taken one higher than the numbers in their names.</summary>
        private static ImportPlan PlanOntoAListFromZero(params string[] names)
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(0, 15).Select(i => "C:\\old\\" + i.ToString("00") + " - x.txt").ToArray();
            return QuestionImport.Plan(names.Select(n => "C:\\q\\" + n + ".txt").ToArray(), 15, AnyQuestion, full, listed, true);
        }

        /// <summary>
        /// Checks that every file of a set stands at its question and that the title beside them, chosen
        /// onto a full list, gives way: it is not imported and has no question number "of its own".
        /// </summary>
        private static void CheckGivesWay(string title, string[] set, int[] questions, string what)
        {
            ImportPlan plan = PlanOntoAFullList(With(set, title));
            for (int i = 0; i < set.Length; i++)
            {
                Check.Equal(set[i] + ".txt", NameIn(plan, questions[i]), what + ": question " + questions[i]);
            }

            Check.Equal(set.Length, plan.Slots.Count(s => s != null), what + ": the title is not imported");
            Check.Equal(title + ".txt" + NotImportedOwn, plan.EarlierNote(), what + ": the remark");
        }

        [Test]
        public static void ALetterIsADressedUpLetterInEveryFormPeopleWrite()
        {
            // A blank between the bracket and the colon.
            const string plain = "T\nQ\n\n\nNaruto\nBleach\nAkira\nMonster\n";
            Check.Equal(AnswerChoice.B, QuestionFile.Parse(plain + "(B) : Bleach", "x.txt").Question.Correct, "(B) : Bleach on line 9");

            // Choices that are nothing but a letter with a colon, or with full-width signs, not in the order of the letters.
            foreach (string choices in new[]
            {
                "B:\nA:\nAB\nO\n", "\uFF08B\uFF09\n\uFF08A\uFF09\nAB\nO\n", "\uFF3BB\uFF3D\n\uFF3BA\uFF3D\nAB\nO\n", "B\uFF0E\nA\uFF0E\nAB\nO\n", "B\uFF1A\nA\uFF1A\nAB\nO\n"
            })
            {
                QuestionFileResult result = QuestionFile.Parse("T\nQ\n\n\n" + choices + "B", "x.txt");
                string what = "'B' with choice A written " + string.Join(" ", choices.Split('\n')[0].Select(c => ((int)c).ToString("X4")));
                Check.False(result.IsValid, what + " is refused");
                Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, what + ": the kind of the problem");
            }
        }

        [Test]
        public static void ATextIsCutBetweenWholeCharactersOfEveryKind()
        {
            // Each of these is one character: it is cut neither inside nor away from its mark.
            var whole = new[]
            {
                new { What = "a half-width kana with its half-voicing mark", Text = "\uFF8A\uFF9F" },
                new { What = "a Devanagari letter with a vowel sign that takes room", Text = "\u0915\u093F" },
                new { What = "a digit in a key cap", Text = "1\u20E3" },
                new { What = "a hand with the lightest skin tone", Text = "\uD83D\uDC4B\uD83C\uDFFB" },
                new { What = "a hand with the darkest skin tone", Text = "\uD83D\uDC4B\uD83C\uDFFF" },
                new { What = "the flag of England, spelled out in tags", Text = "\uD83C\uDFF4\uDB40\uDC67\uDB40\uDC62\uDB40\uDC65\uDB40\uDC6E\uDB40\uDC67\uDB40\uDC7F" },
                new { What = "a flag of the first and the last sign, A and Z", Text = "\uD83C\uDDE6\uD83C\uDDFF" },
                new { What = "a Korean syllable with a further vowel", Text = "\u1112\uD7B0" },
                new { What = "a Korean syllable with a further first consonant", Text = "\uA960\u1161" },
                new { What = "a whole Korean syllable with a final consonant behind it", Text = "\uAC00\u11AB" },
            };
            foreach (var item in whole)
            {
                for (int place = 1; place < item.Text.Length; place++)
                {
                    Check.Equal(1, TextCut.Before("x" + item.Text + "y", 1 + place), item.What + ": not cut at " + place);
                    Check.Equal(1 + item.Text.Length, TextCut.After("x" + item.Text + "y", 1 + place), item.What + ": the next place after " + place);
                }

                Check.Equal(1 + item.Text.Length, TextCut.Before("x" + item.Text + "y", 1 + item.Text.Length), item.What + ": behind it is a place");
            }

            Check.Equal(1, TextCut.Before("x\u1161y", 1), "a Korean vowel that stands behind no Korean letter is a character of its own");
            Check.Equal(2, TextCut.Before("ab\uD83D", 2), "half a pair at the end of a text does no harm");

            // The ends of a text, and places outside it.
            Check.Equal(3, TextCut.Before("abc", 3), "the end itself is a place");
            Check.Equal(3, TextCut.After("abc", 7), "a place behind the end is the end");
            Check.Equal(0, TextCut.After("abc", -1), "a place in front of the start is the start");
            foreach (int none in new[] { 0, -1, int.MinValue })
            {
                Check.Equal(string.Empty, TextCut.End("abc", none), "the end of a text without room for it (" + none + ")");
            }

            Check.Equal(string.Empty, TextCut.End(null, 3), "the end of no text");
            Check.Equal(string.Empty, TextCut.Middle(null, 40), "no text");
            Check.Equal("abcdef", TextCut.Middle("abcdef", 4), "room for the dots and one end only: the text stays");
        }

        [Test]
        public static void ANumberInFrontIsToldByTheSignsAroundItOnly()
        {
            // The files of a set are written alike although one of them has two blanks, a topic that
            // begins with a digit, or topics that begin with a rare kanji (a surrogate pair).
            CheckGivesWay("7 Seeds", new[] { "06 Naruto", "07  Bleach", "08 Akira" }, new[] { 6, 7, 8 }, "a run of blanks is one");
            CheckGivesWay("7 Seeds", new[] { "06 - Naruto", "07 - 86", "08 - Akira" }, new[] { 6, 7, 8 }, "a topic that begins with a digit");
            CheckGivesWay(
                "7 Seeds", new[] { "06\uD842\uDFB7 Naruto", "07\uD840\uDC0B Bleach", "08\uD840\uDC89 Akira" }, new[] { 6, 7, 8 }, "topics that begin with a rare kanji");

            // What is written otherwise gives way: a word behind numbers that stand alone, the sign on
            // the other side of the number, a blank that is missing behind the number or behind the dash.
            CheckGivesWay("11eyes", new[] { "10", "11", "12" }, new[] { 10, 11, 12 }, "numbers that stand alone");
            CheckGivesWay("11# Lupin", new[] { "#10 Naruto", "#11 Bleach", "#12 Akira" }, new[] { 10, 11, 12 }, "the sign behind the number");
            CheckGivesWay("# 11th Hour", new[] { "# 10 Naruto", "# 11 Bleach", "# 12 Akira" }, new[] { 10, 11, 12 }, "no blank behind the number");
            CheckGivesWay("11 -Lupin", new[] { "10 - Naruto", "11 - Bleach", "12 - Akira" }, new[] { 10, 11, 12 }, "no blank behind the dash");
        }

        [Test]
        public static void ANumberInFrontIsToldByItsLeadingZeroOnlyWhereTheOthersShowIt()
        {
            // One other single digit with a zero is enough - also when it is the 9.
            CheckGivesWay("7 Seeds", new[] { "07 Naruto", "09 Bleach" }, new[] { 7, 9 }, "a 9 is a single digit");

            // Without another single digit the zero shows nothing: the signs alone decide.
            CheckGivesWay("7 Seeds", new[] { "#07 Naruto", "#11 Bleach", "#12 Akira" }, new[] { 7, 11, 12 }, "no other single digit");

            // A set in which some single digits have the zero and some have not is no set of titles.
            ImportPlan mixed = PlanOntoAFullList("1 Naruto", "2 Bleach", "02 Haikyu", "03 Akira", "04 Monster");
            Check.Equal(
                "2 of the chosen files are named for Question 2: 2 Bleach.txt was used and 02 Haikyu.txt was left out.",
                mixed.EarlierNote(), "zeros at some of the single digits only: both files stay named for the question");

            // Fewer than a quarter of the others must have the same signs. Here it is one of four.
            ImportPlan quarter = PlanOntoAFullList("1 - Naruto", "2 - Bleach", "3 - Akira", "7 - Monster", "5 Centimeters per Second", "7 Seeds");
            Check.Equal(
                "2 of the chosen files are named for Question 7: 7 Seeds.txt was used and 7 - Monster.txt was left out.",
                quarter.EarlierNote(), "a quarter of the others have the signs of the title");
        }

        [Test]
        public static void FilesAreOneSetByTheWordsBeforeOrBehindTheirNumbers()
        {
            // The same words behind the numbers; capitals set aside; rare kanji are words.
            CheckGivesWay("Persona 05 special", new[] { "Naruto 05 final", "Bleach 06 final" }, new[] { 5, 6 }, "the same word behind the numbers");
            CheckGivesWay("Persona 05", new[] { "quiz 05", "QUIZ 06" }, new[] { 5, 6 }, "the same word in other capitals");
            CheckGivesWay("\uD842\uDFB7\u91CE 05", new[] { "\uD840\uDC0B\u91CE 05", "\uD840\uDC0B\u91CE 06" }, new[] { 5, 6 }, "another rare kanji is another word");

            // A word before one number and behind another is not the same place.
            CheckGivesWay("Persona 5", new[] { "Quiz 5 - Persona", "Quiz 6 - Pokemon" }, new[] { 5, 6 }, "'Persona' behind and before");

            // What is alike with the same file is one set.
            CheckGivesWay("Persona 05", new[] { "Naruto 05", "Bleach 06 final", "Naruto 07 final" }, new[] { 5, 6, 7 }, "joined by the third file");
            CheckGivesWay(
                "Persona 05", new[] { "Akira 01 final", "Bleach 05", "Bleach 06 new", "Monster 02 final", "Monster 07 new" },
                new[] { 1, 5, 6, 2, 7 }, "two sets joined by the fifth file");

            // A file with a number that no question has is like a file without one: it joins nothing.
            foreach (string other in new[] { "Quiz final", "Quiz 88 final" })
            {
                ImportPlan plan = PlanOntoAFullList("Quiz 05", "Quiz 06", "Jujutsu Kaisen 0 final", other);
                Check.Equal("Quiz 05.txt", NameIn(plan, 5), "beside '" + other + "': question 5");
                Check.Equal("Quiz 06.txt", NameIn(plan, 6), "beside '" + other + "': question 6");
                Check.False(plan.CountedFromZero, "beside '" + other + "': the 0 of the title does not count");
            }
        }

        [Test]
        public static void ASetSpeaksFromAQuarterAndSetsDecideFromAHalf()
        {
            // Three sets that hold a quarter of the bare numbers each: they decide.
            CheckGivesWay(
                "Persona 05", new[] { "Naruto 01", "Naruto 02", "Bleach 03", "Bleach 04", "Akira 05", "Akira 06", "Monster 07" },
                new[] { 1, 2, 3, 4, 5, 6, 7 }, "two of eight files");

            // ... and of less than a quarter: they do not, and the way of writing says that the names count from 0.
            string[] nine = { "Naruto 00", "Bleach 01", "Bleach 02", "Akira 03", "Akira 04", "Monster 05", "Monster 06", "Gundam 07", "Lupin 08" };
            ImportPlan plan = PlanOf(nine);
            CheckSet(plan, nine, 1, "two of nine files");
            Check.Equal(StartAtZero, plan.EarlierNote(), "two of nine files: the remark");

            // A set of half of the bare numbers decides, one of less than half does not.
            CheckGivesWay("Persona 02", new[] { "Quiz 01", "Quiz 02", "Akira 03" }, new[] { 1, 2, 3 }, "two of four files");
            string[] five = { "Naruto 00", "Bleach 01", "Bleach 02", "Akira 03", "Monster 04" };
            plan = PlanOf(five);
            CheckSet(plan, five, 1, "two of five files");
            Check.Equal(StartAtZero, plan.EarlierNote(), "two of five files: the remark");

            // A set of a quarter keeps its say where the way of writing decides for the others.
            plan = PlanOntoAFullList("Quiz_05", "Quiz_08", "Top 15 anime", "11eyes", "Persona 5");
            Check.Equal("Quiz_05.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Persona 5.txt" + NotImportedOwn, plan.EarlierNote(), "the title gives way to the file of the set");
        }

        [Test]
        public static void NumbersInFrontWeighFromAQuarter()
        {
            // One of four bare numbers in front: the 0 and the 5 of two titles do not move the file (105).
            ImportPlan plan = PlanOf("03 - Bleach", "Jujutsu Kaisen 0", "Persona 5", "Akira 7");
            Check.Equal("03 - Bleach.txt", NameIn(plan, 3), "a quarter in front: question 3");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "a quarter in front: question 5");
            Check.False(plan.CountedFromZero, "a quarter in front: not counted from 0");

            // One of five: the way of writing says that the names count from 0.
            string[] topics = { "Naruto 00", "Bleach 01", "Akira 02", "Monster 03" };
            plan = PlanOf(With(topics, "7 Seeds"));
            CheckSet(plan, topics, 1, "less than a quarter in front");
            Check.True(plan.CountedFromZero, "less than a quarter in front: counted from 0");

            // A third in front, and two files numbered alike by their words: these have a say.
            string[] nine = { "Quiz 00", "Quiz 01", "Monster 02", "Gundam 03", "04 - Naruto", "05 - Bleach", "06 - Akira", "Lupin 07", "Trigun 08" };
            plan = PlanOf(nine);
            CheckSet(plan, nine, 1, "a third in front beside a pair");
            Check.Equal(StartAtZero, plan.EarlierNote(), "a third in front beside a pair: the remark");

            // A 0 without a leading zero beside numbers with one is a 0 all the same.
            string[] mixed = { "0 - Naruto", "01 - Bleach", "02 - Akira" };
            plan = PlanOf(mixed);
            CheckSet(plan, mixed, 1, "'0', '01' and '02'");
            Check.Equal(StartAtZero, plan.EarlierNote(), "'0', '01' and '02': the remark");

            // A number in front that is kept holds its question also against the file of a set.
            CheckGivesWay("Quiz 07", new[] { "05 - Naruto", "Quiz 06", "07 - Bleach" }, new[] { 5, 6, 7 }, "a number in front that is kept");

            // Where the names count from 0, nothing is said of a 0 that gave way.
            plan = PlanOntoAFullList("Quiz 00", "Quiz 01", "0 kara");
            Check.Equal("Quiz 00.txt", NameIn(plan, 1), "question 1");
            Check.Equal(StartAtZero + " 0 kara.txt" + NotImportedOwn, plan.EarlierNote(), "a title with a 0 beside a set that counts from 0");
        }

        [Test]
        public static void ANumberIsWrittenLikeMostByItsPlaceAndItsZero()
        {
            // Numbers in between are not written like one in front.
            CheckGivesWay(
                "7 Seeds", new[] { "Naruto 5 Uzumaki", "Bleach 6 Ichigo", "Akira 7 Kaneda", "Monster 8 Tenma" }, new[] { 5, 6, 7, 8 }, "in between and in front");

            // Two digits go with single digits of either kind, and those with them: 10 has two.
            CheckGivesWay("10 Dance", new[] { "Naruto 7", "Bleach 8", "Akira 9", "Monster 10" }, new[] { 7, 8, 9, 10 }, "10 beside 7, 8 and 9");
            CheckGivesWay("9 Songs", new[] { "Naruto 09", "Bleach 10", "Akira 11", "Monster 12" }, new[] { 9, 10, 11, 12 }, "09 beside 10, 11 and 12");

            // Half of the others are enough; the number itself is none of them.
            string[] three = { "Naruto 0", "Bleach 1", "Akira 2 final" };
            ImportPlan plan = PlanOf(three);
            CheckSet(plan, three, 1, "one of two others");
            Check.Equal(StartAtZero, plan.EarlierNote(), "one of two others: the remark");
        }

        [Test]
        public static void AReadingStandsOnATieAndCountsFromHalfOfTheQuestions()
        {
            // Two files begin with 02. The other readings number no more files than the numbers in
            // front, so the numbers in front stand and the two others have no number of their own.
            ImportPlan plan = PlanOntoAFullList("01 - Naruto", "02 - Bleach", "02 - Akira", "03 - Monster", "Quiz 03 - Lupin", "Quiz 03 - Trigun");
            Check.Equal("03 - Monster.txt", NameIn(plan, 3), "question 3");
            Check.Contains("Quiz 03 - Lupin.txt, Quiz 03 - Trigun.txt were not imported: their names have no question number of their own", plan.EarlierNote(), "the two others");

            // Of more files than questions, half of the questions are enough.
            string[] eight = SetOf(1, 8, (i, topic) => topic + " " + i.ToString("00"));
            plan = PlanOf(With(eight, "Zeta a", "Zeta b", "Zeta c", "Zeta d", "Zeta e", "Zeta f", "Zeta g", "Zeta h", "Zeta i"));
            CheckSet(plan, eight, 1, "eight of seventeen files");
        }

        [Test]
        public static void ANumberThatWasPassedOverIsNamedWhateverTheOthersAreCalled()
        {
            // The number in front is this file's alone: it is named although its other number is
            // written like another file's ...
            ImportPlan plan = PlanOf("7 Seeds 05 final", "Naruto 06 final", "Bleach 08 final");
            Check.Equal("7 Seeds 05 final.txt", NameIn(plan, 5), "question 5");
            Check.Equal("7 Seeds 05 final.txt" + string.Format(PassedOverOne, 5), plan.EarlierNote(), "the remark beside files with the same word behind");

            // ... and a file with the word "Question" does not share it.
            plan = PlanOf("5 - Question 3", "5 - Naruto 9 final", "Akira 2 final", "Bleach 4 final");
            Check.Equal("5 - Naruto 9 final.txt", NameIn(plan, 9), "question 9");
            Check.Equal("5 - Naruto 9 final.txt" + string.Format(PassedOverOne, 9), plan.EarlierNote(), "the remark beside a file with the word");

            // The number of the last question is a number a question could have.
            plan = PlanOntoAFullList("Akira 15", "Bleach", "Naruto");
            Check.Contains(" have no question number that counts and no question was free.", plan.EarlierNote(), "a 15 that was not taken");
            Check.Contains(" Akira 15.txt" + NotTakenOne, plan.EarlierNote(), "the remark about the 15");

            // Beside a list that counts from 0 both questions are one higher than the numbers.
            plan = PlanOntoAListFromZero("S01E03");
            Check.Equal("S01E03.txt", NameIn(plan, 4), "question 4");
            Check.Contains("S01E03.txt" + string.Format(ByLastOne, 4, 2), plan.EarlierNote(), "the remark onto a list that counts from 0");

            // A file that is read again where the list has it is not named for its other number.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[2] = "C:\\q\\Final Fantasy 7 05.txt";
            plan = QuestionImport.Plan(new[] { "C:\\q\\Final Fantasy 7 05.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Final Fantasy 7 05.txt", NameIn(plan, 3), "read again in its row");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing is said of a file that stays where it is");
        }

        [Test]
        public static void ABatchShowsWhichNumberIsMeantOnlyWhenAllNumbersStandAtOnePlace()
        {
            // Both names begin with a number, but one was taken by its last: they are not numbered at one place.
            ImportPlan plan = PlanOf("16 - Naruto 1", "10 - Bleach 2");
            Check.Equal("16 - Naruto 1.txt", NameIn(plan, 1), "question 1");
            Check.Equal("10 - Bleach 2.txt" + string.Format(ByItsStartOne, 10, 2), plan.EarlierNote(), "a file taken by its start beside one taken by its end");

            // One file that begins with its only number is enough, also where the names count from 0.
            Check.Equal(StartAtZero, PlanOf("00 - Naruto 4", "01 - Bleach").EarlierNote(), "one file with one number in front, from 0");

            // At the end and in between are two places.
            plan = PlanOf("S01E03", "Naruto 02", "Bleach 03");
            Check.Equal("S01E03.txt", NameIn(plan, 1), "question 1");
            Check.Equal(
                "S01E03.txt was taken for Question 1 by the first number in its name, and not for Question 3 by the last.",
                plan.EarlierNote(), "a number in between beside two at the end");

            // A file that begins with another number is none of those with one number only.
            plan = PlanOf("7 Seeds 12", "Naruto 08", "Final Fantasy 7 05");
            Check.Equal(
                "7 Seeds 12.txt" + string.Format(PassedOverOne, 12) + " Final Fantasy 7 05.txt" + string.Format(ByLastOne, 5, 7),
                plan.EarlierNote(), "one file with one number beside two with two");
        }

        [Test]
        public static void ALetterAndALabelAreReadInTheFormsPeopleType()
        {
            // A choice that is nothing but a letter, with a blank in front of its sign or with two signs.
            foreach (string choices in new[] { "B :\nA :\nAB\nO\n", "(B).\n(A).\nAB\nO\n", "B):\nA):\nAB\nO\n" })
            {
                QuestionFileResult result = QuestionFile.Parse("T\nQ\n\n\n" + choices + "B", "x.txt");
                string what = "'B' with the choices " + choices.Replace("\n", " ");
                Check.False(result.IsValid, what + "is refused");
                Check.Sequence(new[] { QuestionFileProblem.AnswerUnclear }, result.Problems, what + ": the kind of the problem");
            }

            // Only the label is read in its plain form: the text behind it stays as it is written.
            const string wideBleach = "\uFF22\uFF4C\uFF45\uFF41\uFF43\uFF48";   // "Bleach" in full-width letters
            QuestionFileResult wide = QuestionFile.Parse("T\nQ\n\n\nNaruto\n" + wideBleach + "\nAkira\nMonster\nAnswer\uFF1A" + wideBleach, "x.txt");
            Check.True(wide.IsValid, "a choice in full-width letters behind the label");
            Check.Equal(AnswerChoice.B, wide.Question.Correct, "... is choice B");
        }

        [Test]
        public static void AnOldKoreanSyllableIsNotCutAndHalfAPairIsACharacterOfItsOwn()
        {
            // A filler for a missing vowel, the last of the old final consonants, a further final behind a further vowel.
            foreach (string syllable in new[] { "\u1100\u1160", "\u1100\u1161\u11FF", "\u1100\uD7B0\uD7CB" })
            {
                string what = "the syllable " + string.Join(" ", syllable.Select(c => ((int)c).ToString("X4")));
                for (int place = 1; place < syllable.Length; place++)
                {
                    Check.Equal(1, TextCut.Before("x" + syllable + "y", 1 + place), what + ": not cut at " + place);
                }
            }

            Check.Equal(1, TextCut.Before("a\uDC00b", 1), "a second half without a first one does not belong to the letter before it");
        }

        [Test]
        public static void AWideBlankIsABlankAndAPictureBeforeTheNumberIsASign()
        {
            // The blank of a Japanese keyboard (U+3000) is a blank like any other.
            CheckGivesWay("11eyes", new[] { "10\u3000Naruto", "11 Bleach", "12\u3000Akira" }, new[] { 10, 11, 12 }, "wide blanks");

            // A picture in front of the number is one of the signs before it; what follows the number counts as well.
            const string film = "\uD83C\uDFAC";
            CheckGivesWay(
                film + " 11eyes", new[] { film + " 10 - Naruto", film + " 11 - Bleach", film + " 12 - Akira" }, new[] { 10, 11, 12 }, "a picture before the number");
        }

        [Test]
        public static void ANumberNoQuestionHasIsNoneOfTheBareNumbersAndTheFifteenIsOne()
        {
            // Two of four files are a set and decide; "Area 88" is like a file without a number.
            ImportPlan plan = PlanOntoAFullList("Quiz 01", "Quiz 02", "Akira 03", "Persona 02", "Area 88");
            Check.Equal("Quiz 02.txt", NameIn(plan, 2), "question 2");
            Check.Contains("Area 88.txt, Persona 02.txt were not imported: ", plan.EarlierNote(), "the two titles");
            Check.False(plan.EarlierNote().Contains("are named for Question 2"), "'Persona 02' gives way to the file of the set");

            // The 15 is a bare number like the others: two of five are less than half, and the
            // way of writing tells "Akira 03" from "Persona 3".
            CheckGivesWay("Persona 3", new[] { "Bleach 01", "Bleach 02", "Akira 03", "Gundam 15" }, new[] { 1, 2, 3, 15 }, "a 15 among five numbers");
        }

        [Test]
        public static void NamesCountFromZeroOnlyWithTwoDifferentNumbers()
        {
            foreach (string[] names in new[] { new[] { "Question 00" }, new[] { "Quiz 00" }, new[] { "Question 0", "Question 00" }, new[] { "Quiz 0", "Quiz 00" } })
            {
                Check.False(PlanOf(names).CountedFromZero, "'" + string.Join("', '", names) + "': not counted from 0");
            }

            // Names that say themselves that they count from 0 do not go by the list.
            Check.Equal(StartAtZero, PlanOntoAListFromZero("Quiz 00", "Quiz 01").EarlierNote(), "names from 0 onto a list that counts from 0");

            // A complete set replaces the list and is read by its own numbers, whatever the list counts from.
            string[] set = SetOf(1, 14, (i, topic) => "Quiz " + i.ToString("00") + " - " + topic);
            ImportPlan plan = PlanOntoAListFromZero(With(set, "Totoro"));
            CheckSet(plan, set, 1, "a complete set onto a list that counts from 0");
            Check.False(plan.CountedFromZero, "a complete set onto a list that counts from 0: not counted from 0");
        }

        [Test]
        public static void AReadingIsChosenByItsNumbersWhateverStandsBesideIt()
        {
            // Of nine files two are numbered alike by their first numbers and none by its last:
            // that is more, although two of nine do not speak for the batch. (Round 9: the other
            // seven no longer end in their numbers. Files with one number that end in it now show
            // that the batch is numbered at the end, see FilesWithOneNumberAtTheEndShowThatABatchIsNumberedThere.)
            string[] topics = { "Naruto 01 a", "Bleach 02 b", "Akira 05 c", "Monster 06 d", "Gundam 07 e", "Lupin 08 f", "Trigun 09 g" };
            ImportPlan plan = PlanOntoAFullList(With(topics, "Quiz 03 - Apollo 13", "Quiz 04 - Oceans 11"));
            Check.Equal("Quiz 03 - Apollo 13.txt", NameIn(plan, 3), "question 3, not 13");
            Check.Equal("Quiz 04 - Oceans 11.txt", NameIn(plan, 4), "question 4, not 11");

            // The last numbers would make the batch count from 0, which the numbers in front do
            // not say: they are passed over, and the first numbers are looked at.
            plan = PlanOf("01 - Naruto", "02 - Bleach", "Quiz 5 - Ranma 0 end", "Quiz 6 - Lupin 1 end");
            Check.False(plan.CountedFromZero, "the numbers in front count from 1");
            Check.Equal("01 - Naruto.txt", NameIn(plan, 1), "question 1");
            Check.Equal("Quiz 5 - Ranma 0 end.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Quiz 6 - Lupin 1 end.txt", NameIn(plan, 6), "question 6");

            // A file with the word does not take the force from a number in front.
            plan = PlanOf("4 - Final Fantasy 7", "Persona 5", "Question 3");
            Check.Equal("4 - Final Fantasy 7.txt", NameIn(plan, 4), "question 4, not 7");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
        }

        [Test]
        public static void ANumberInFrontIsKeptAsItIsWrittenInALargeBatch()
        {
            // Eight files are numbered in front, two digits each; with the 15 among them they do not
            // count from 0. Beside them stand a title that begins with a 0, many that end in 0, and
            // one file that is numbered at the end: the 0 of "0 kara" is not written like the
            // numbers in front and does not move the reading by the last number.
            string[] front = SetOf(1, 7, (i, topic) => i.ToString("00") + " " + topic);
            string[] zeros = Enumerable.Range(0, 30).Select(i => "Title" + (char)('a' + i % 26) + (char)('a' + i / 26) + " 0").ToArray();
            ImportPlan plan = PlanOf(With(With(front, "15 Clannad", "0 kara", "Zeta 10"), zeros));
            CheckSet(plan, front, 1, "forty files");
            Check.Equal("15 Clannad.txt", NameIn(plan, 15), "question 15");
            Check.Equal("Zeta 10.txt", NameIn(plan, 10), "question 10 by its last number");
            Check.False(plan.CountedFromZero, "not counted from 0");
        }

        [Test]
        public static void TheReasonThatANumberIsSharedIsGivenOnlyWhereItIs()
        {
            // "Question 3" has the question, but only one of the files begins with a 3.
            ImportPlan plan = PlanOf("01 - Naruto", "02 - Bleach", "04 - Monster", "Question 3", "3-gatsu no Lion 7");
            Check.Equal("Question 3.txt", NameIn(plan, 3), "question 3");
            Check.Contains("3-gatsu no Lion 7.txt begins with a number that was not taken for its question number", plan.EarlierNote(), "the file is named");
            Check.False(plan.EarlierNote().Contains("begins with the same number"), "no two files begin with the same number");
        }

        [Test]
        public static void ANumberInBracketsAtTheEndStandsAtTheEnd()
        {
            // All three numbers stand at the end, with or without brackets, and two files have one
            // number only: the batch shows what is meant.
            ImportPlan plan = PlanOf("Naruto (07)", "Bleach 08", "Final Fantasy 7 05");
            Check.Equal("Final Fantasy 7 05.txt", NameIn(plan, 5), "question 5");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");
        }

        /// <summary>A question file, or for a name that ends in "!" a file that is none.</summary>
        private static QuestionFileResult UsableOrNot(string path)
        {
            return Path.GetFileNameWithoutExtension(path).EndsWith("!") ? QuestionFile.Parse("no question", path) : AnyQuestion(path);
        }

        /// <summary>
        /// The plan for files of these names, chosen onto a list that holds the files given with their
        /// questions; the other questions hold other usable files, or none. Names that end in "!" are not usable.
        /// </summary>
        private static ImportPlan PlanOntoAListWith(IDictionary<int, string> held, bool othersHeld, params string[] names)
        {
            string[] listed = Enumerable.Range(1, 15)
                .Select(q => held.ContainsKey(q) ? "C:\\q\\" + held[q] + ".txt" : othersHeld ? "C:\\old\\File " + (char)('a' + q) + ".txt" : null)
                .ToArray();
            bool[] taken = listed.Select(l => l != null && !l.EndsWith("!.txt")).ToArray();
            string[] paths = names.Select(n => "C:\\q\\" + n + ".txt").ToArray();
            ImportPlan plan = QuestionImport.Plan(paths, 15, UsableOrNot, taken, listed);
            ImportPlan turned = QuestionImport.Plan(paths.Reverse(), 15, UsableOrNot, taken, listed);
            Check.Equal(plan.EarlierNote(), turned.EarlierNote(), "the same remark from the other end");
            return plan;
        }

        private static readonly IDictionary<int, string> NothingHeld = new Dictionary<int, string>();

        /// <summary>Checks, for files chosen onto a full list, the question of each ("5=Naruto 05"), and that no other question gets one.</summary>
        private static ImportPlan CheckPlaces(IDictionary<int, string> held, bool othersHeld, string[] names, params string[] places)
        {
            ImportPlan plan = PlanOntoAListWith(held, othersHeld, names);
            string got = string.Join(" | ", Enumerable.Range(1, 15).Where(q => plan.Slots[q - 1] != null)
                .Select(q => q + "=" + Path.GetFileNameWithoutExtension(plan.Slots[q - 1].SourcePath)));
            Check.Equal(string.Join(" | ", places), got, string.Join(" | ", names));
            return plan;
        }

        private static ImportPlan CheckPlaces(string[] names, params string[] places)
        {
            return CheckPlaces(NothingHeld, true, names, places);
        }

        [Test]
        public static void TopicsOfOneSeriesThatAreNumberedAtTheEndGoByTheirLastNumbers()
        {
            // The words before the first numbers are the same because the topics are of one series.
            CheckPlaces(
                new[] { "Final Fantasy 7 03", "Final Fantasy 10 04", "Naruto 05", "Bleach 06" },
                "3=Final Fantasy 7 03", "4=Final Fantasy 10 04", "5=Naruto 05", "6=Bleach 06");
            CheckPlaces(
                new[] { "Attack on Titan Season 2 - 09", "Attack on Titan Season 3 - 10", "Naruto - 11", "Bleach - 12" },
                "9=Attack on Titan Season 2 - 09", "10=Attack on Titan Season 3 - 10", "11=Naruto - 11", "12=Bleach - 12");
            CheckPlaces(new[] { "Evangelion 1.0 11", "Evangelion 2.0 12", "Naruto 13" }, "11=Evangelion 1.0 11", "12=Evangelion 2.0 12", "13=Naruto 13");
            CheckPlaces(new[] { "Persona 5 03", "Persona 04", "Naruto 06", "Bleach 07" }, "3=Persona 5 03", "4=Persona 04", "6=Naruto 06", "7=Bleach 07");

            // Two of them alone, too; both numbers could be meant, and the host is told.
            ImportPlan plan = CheckPlaces(new[] { "Final Fantasy 7 03", "Final Fantasy 10 04" }, "3=Final Fantasy 7 03", "4=Final Fantasy 10 04");
            Check.Equal("Final Fantasy 7 03.txt, Final Fantasy 10 04.txt" + ByLastSeveral, plan.EarlierNote(), "the remark");

            // Files with the word "Question" do not make a set of them.
            CheckPlaces(
                new[] { "Final Fantasy 7 03", "Final Fantasy 10 04", "Question 8 a", "Question 9 b" },
                "3=Final Fantasy 7 03", "4=Final Fantasy 10 04", "8=Question 8 a", "9=Question 9 b");

            // Two titles that begin with a number are no set either, whatever stands beside them.
            CheckPlaces(
                new[] { "7 Seeds 04", "11eyes 05", "Naruto 06 x", "Bleach 08 y", "Akira 09 z" },
                "4=7 Seeds 04", "5=11eyes 05", "6=Naruto 06 x", "8=Bleach 08 y", "9=Akira 09 z");
            CheckPlaces(
                new[] { "7 Seeds 04", "11eyes 05", "Naruto 06", "Bleach 08", "Akira 09" },
                "4=7 Seeds 04", "5=11eyes 05", "6=Naruto 06", "8=Bleach 08", "9=Akira 09");
        }

        [Test]
        public static void ATitleWithAZeroBesideItsOwnSeriesDoesNotMoveABatchThatIsNumberedAtTheEnd()
        {
            ImportPlan plan = CheckPlaces(
                new[] { "Gundam 00 - 14", "Gundam - 10", "Bleach - 13", "Pokemon - 07" },
                "7=Pokemon - 07", "10=Gundam - 10", "13=Bleach - 13", "14=Gundam 00 - 14");
            Check.False(plan.CountedFromZero, "not counted from 0");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");
            CheckPlaces(new[] { "Yakuza 0 05", "Yakuza 06", "Naruto 07", "Bleach 08" }, "5=Yakuza 0 05", "6=Yakuza 06", "7=Naruto 07", "8=Bleach 08");
        }

        [Test]
        public static void FilesWithOneNumberAtTheEndShowThatABatchIsNumberedThere()
        {
            // Words follow the first numbers as in "Quiz 04 - Final Fantasy 7"; "Naruto 07" shows what is meant.
            CheckPlaces(
                new[] { "Digimon 2 Adventure 05", "Digimon 3 Tamers 06", "Naruto 07" },
                "5=Digimon 2 Adventure 05", "6=Digimon 3 Tamers 06", "7=Naruto 07");

            // "Quiz 05" ends in its number as well, but behind the words of the first numbers.
            CheckPlaces(
                new[] { "Quiz 03 - Akira 2", "Quiz 04 - Final Fantasy 7", "Quiz 05" },
                "3=Quiz 03 - Akira 2", "4=Quiz 04 - Final Fantasy 7", "5=Quiz 05");

            // As many one way as the other: the first numbers stand.
            CheckPlaces(
                new[] { "Quiz 03 - Akira 2", "Quiz 04 - Final Fantasy 7", "Quiz 05", "Naruto 06" },
                "3=Quiz 03 - Akira 2", "4=Quiz 04 - Final Fantasy 7", "5=Quiz 05", "6=Naruto 06");

            // A number that no question has shows nothing, nor does a file with the word.
            CheckPlaces(new[] { "Quiz 03 - Akira 2", "Quiz 04 - Final Fantasy 7", "Area 88" }, "3=Quiz 03 - Akira 2", "4=Quiz 04 - Final Fantasy 7");
            CheckPlaces(new[] { "Quiz 03 - Akira 2", "Quiz 04 - Final Fantasy 7", "Question 9" }, "3=Quiz 03 - Akira 2", "4=Quiz 04 - Final Fantasy 7", "9=Question 9");

            // Nor does a 0.
            CheckPlaces(
                new[] { "Quiz 03 - Akira 2", "Quiz 04 - Final Fantasy 7", "Gundam 0", "Steins Gate 0", "Naruto 15 x" },
                "3=Quiz 03 - Akira 2", "4=Quiz 04 - Final Fantasy 7", "15=Naruto 15 x");

            // Seven files of nine are numbered at the end.
            string[] topics = { "Naruto 01", "Bleach 02", "Akira 05", "Monster 06", "Gundam 07", "Lupin 08", "Trigun 09" };
            ImportPlan plan = PlanOntoAFullList(With(topics, "Quiz 03 - Apollo 13", "Quiz 04 - Oceans 11"));
            Check.Equal("Quiz 03 - Apollo 13.txt", NameIn(plan, 13), "question 13");
            Check.Equal("Quiz 04 - Oceans 11.txt", NameIn(plan, 11), "question 11");
        }

        [Test]
        public static void TheFirstNumbersAreThoseOfASetWhenWordsFollowOneOfThemOrTheLastOnesRepeat()
        {
            // "Ep 7 - 12 Kingdoms" alone could be of a series; "Ep 1 - Gundam" shows that it is not.
            CheckPlaces(new[] { "Ep 7 - 12 Kingdoms", "Ep 1 - Gundam", "Ep 11 - Haikyu" }, "1=Ep 1 - Gundam", "7=Ep 7 - 12 Kingdoms", "11=Ep 11 - Haikyu");

            // The (1) of two copies is not the number of a question.
            CheckPlaces(new[] { "7 Seeds", "Anime Quiz 9 (1)", "Anime Quiz 7 (1)" }, "7=Anime Quiz 7 (1)", "9=Anime Quiz 9 (1)");
        }

        [Test]
        public static void AFileGivesWayToAUsableFileOnly()
        {
            string[] set = SetOf(1, 15, (i, topic) => i.ToString("00") + " - " + topic + (i == 7 ? "!" : string.Empty));
            ImportPlan plan = PlanOntoAListWith(NothingHeld, false, With(set, "07_Haikyu fixed"));
            Check.Equal("07_Haikyu fixed.txt", NameIn(plan, 7), "the corrected file");
            Check.Equal("15 - Baccano.txt", NameIn(plan, 15), "question 15");
            Check.Contains(
                "2 of the chosen files are named for Question 7: 07_Haikyu fixed.txt was used and 07 - Haikyu!.txt was left out.", plan.EarlierNote(), "the remark");

            // Also where a question is free: the corrected file is not put there.
            plan = PlanOntoAListWith(NothingHeld, false, With(set.Take(14).ToArray(), "07 Haikyu fixed"));
            Check.Equal("07 Haikyu fixed.txt", NameIn(plan, 7), "fourteen files and the corrected one");
            Check.Equal(null, NameIn(plan, 15), "question 15 stays free");

            CheckPlaces(new[] { "05. Naruto!", "05 Naruto fixed", "06. Bleach" }, "5=05 Naruto fixed", "6=06. Bleach");
            CheckPlaces(new[] { "Quiz 04 - Monster", "Quiz 05 - Gundam!", "Quiz 06 - Lupin", "Gundam 5 fixed" }, "4=Quiz 04 - Monster", "5=Gundam 5 fixed", "6=Quiz 06 - Lupin");
            CheckPlaces(new[] { "Question 05!", "Gundam 05" }, "5=Gundam 05");

            // The number that is given up can stand elsewhere than the numbers of the batch.
            CheckPlaces(new[] { "Quiz 04", "Quiz 05!", "Quiz 06", "05_Naruto (2009)" }, "4=Quiz 04", "5=05_Naruto (2009)", "6=Quiz 06");

            // An unusable file takes nothing from an unusable one, and a usable one of the set is enough.
            plan = CheckPlaces(new[] { "05. Naruto!", "05 Akira!", "06. Bleach" }, "5=05. Naruto!", "6=06. Bleach");
            Check.Equal("05 Akira!.txt" + NotImportedOwn, plan.EarlierNote(), "the unusable file gives way");
            CheckPlaces(new[] { "05. Naruto!", "05. Akira", "05 Monster", "06. Bleach", "07. Lupin" }, "5=05. Akira", "6=06. Bleach", "7=07. Lupin");
        }

        [Test]
        public static void AFileOfTheListThatIsNotUsableGivesItsPlaceToTheUsableOne()
        {
            var held = new Dictionary<int, string> { { 5, "05 - Akira!" } };
            CheckPlaces(held, true, new[] { "05 - Akira!", "5. Akira", "06 - Lupin" }, "5=5. Akira", "6=06 - Lupin");

            // The unusable file stands in a second row: it is read again there.
            held = new Dictionary<int, string> { { 5, "05 - Akira!" }, { 9, "05 - Akira!" } };
            CheckPlaces(held, true, new[] { "05 - Akira!", "5. Akira", "06 - Lupin" }, "5=5. Akira", "6=06 - Lupin", "9=05 - Akira!");
        }

        [Test]
        public static void TheUsableOfTwoFilesForOneQuestionIsUsed()
        {
            CheckPlaces(new[] { "Question 5!", "Question 5 corrected" }, "5=Question 5 corrected");
            CheckPlaces(new[] { "Naruto 07!", "Naruto 7 again", "Bleach 08" }, "7=Naruto 7 again", "8=Bleach 08");
        }

        [Test]
        public static void ASecondVersionOfAFileIsASecondFileForItsQuestion()
        {
            const string gap = " No chosen file is for Question 15, which has no file now.";
            string[] set = SetOf(1, 14, (i, topic) => topic + " (" + i + ")");
            ImportPlan plan = PlanOf(With(set, "Haikyu (7) - Copy"));
            CheckSet(plan, set, 1, "a copy");
            Check.Equal(null, NameIn(plan, 15), "question 15 stays free");
            Check.Equal("2 of the chosen files are named for Question 7: Haikyu (7).txt was used and Haikyu (7) - Copy.txt was left out." + gap, plan.EarlierNote(), "the remark for a copy");

            // Written with other signs, or with a zero: the same words and the same numbers.
            set = SetOf(1, 14, (i, topic) => i + ". " + topic);
            foreach (string second in new[] { "01. Naruto v2", "1 naruto again", "01_Naruto (the better one)" })
            {
                plan = PlanOf(With(set, second));
                CheckSet(plan, set, 1, second);
                Check.Equal(null, NameIn(plan, 15), second + ": question 15 stays free");
                Check.Equal("2 of the chosen files are named for Question 1: 1. Naruto.txt was used and " + second + ".txt was left out." + gap, plan.EarlierNote(), second);
            }

            // Other words, another order or a number only: no second version.
            foreach (string other in new[] { "01_Bleach", "Naruto_01", "01_Na" })
            {
                plan = PlanOf(With(set, other));
                Check.Equal(other + ".txt", NameIn(plan, 15), other + " takes the question that is left");
            }

            set = SetOf(1, 14, (i, topic) => i.ToString("00"));
            plan = PlanOf(With(set, "Persona 5"));
            Check.Equal("Persona 5.txt", NameIn(plan, 15), "'Persona 5' is no version of '05'");
        }

        [Test]
        public static void AnEndingThatNamesAVersionIsNotTheQuestionNumber()
        {
            string[] endings =
            {
                " v2", "_v2", " V3", " ver 2", " ver. 2", " version 2", " Rev 2", " (v2)", " [v2]", " - Copy (2)", " copy (3)", "v2",
                " v2 - Copy", " v2 copy", " v2 new", " v2 (old)", " v2 final", "_v2_fixed", " v2.backup", " - Copy (2) - Copy"
            };
            foreach (string ending in endings)
            {
                ImportPlan plan = CheckPlaces(new[] { "Quiz 05" + ending }, "5=Quiz 05" + ending);
                Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark for" + ending);
            }

            // No ending of that kind: the last number counts, and the host is told.
            foreach (string other in new[] { " Tv 2", " R2", " v2 b", " Photocopy (2)", " v2 renew" })
            {
                ImportPlan plan = PlanOntoAFullList("Quiz 05" + other);
                Check.Equal("Quiz 05" + other + ".txt", NameIn(plan, 2), other);
            }

            // It is the only number a question could have.
            CheckPlaces(new[] { "Naruto v2", "Area 88 v3" }, "2=Naruto v2", "3=Area 88 v3");
            CheckPlaces(new[] { "Quiz 15 v2" }, "15=Quiz 15 v2");

            // Two versions are two files for one question.
            CheckPlaces(new[] { "Quiz 05", "Quiz 05 v2", "Quiz 06" }, "5=Quiz 05", "6=Quiz 06");
            CheckPlaces(new[] { "05 - Naruto v2", "05 - Naruto v3" }, "5=05 - Naruto v2");
            CheckPlaces(new[] { "Naruto 06 v2", "Bleach 07", "Akira 08" }, "6=Naruto 06 v2", "7=Bleach 07", "8=Akira 08");
        }

        [Test]
        public static void ManyFilesWithOneNameAreNumberedByTheirVersions()
        {
            // Three can be versions of one file; they are not three files without a number of their own.
            ImportPlan plan = CheckPlaces(new[] { "Quiz 05", "quiz 05 v2", "QUIZ 05 v3" }, "5=Quiz 05");
            Check.Equal("3 of the chosen files are named for Question 5: Quiz 05.txt was used and quiz 05 v2.txt, QUIZ 05 v3.txt were left out.", plan.EarlierNote(), "the remark");

            // Files of one name in two folders are no versions: one number in three files says little.
            plan = QuestionImport.Plan(
                new[] { "C:\\a\\Naruto.txt", "C:\\b\\Naruto.txt", "C:\\b\\Persona 5.txt" }, 15, AnyQuestion);
            Check.Equal("Persona 5.txt", NameIn(plan, 3), "the title takes the question that is left");

            // ... and more are not.
            CheckPlaces(new[] { "Naruto 2 v04", "Naruto 2 v05", "Naruto 2 v06", "Naruto 2 v07" }, "4=Naruto 2 v04", "5=Naruto 2 v05", "6=Naruto 2 v06", "7=Naruto 2 v07");
            string[] volumes = Enumerable.Range(1, 15).Select(i => "Naruto 2 v" + i.ToString("00")).ToArray();
            plan = PlanOf(volumes);
            CheckSet(plan, volumes, 1, "fifteen volumes");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");
        }

        [Test]
        public static void ANumberInBracketsAtTheEndIsThatOfACopyWhereTheOthersHaveNone()
        {
            ImportPlan plan = CheckPlaces(new[] { "Naruto 04", "Bleach 05", "Quiz 03 (1)" }, "3=Quiz 03 (1)", "4=Naruto 04", "5=Bleach 05");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");
            CheckPlaces(new[] { "Quiz 05", "Quiz 05 (1)", "Quiz 06", "Quiz 07" }, "5=Quiz 05", "6=Quiz 06", "7=Quiz 07");

            // Half of the files end in one, or one file is chosen alone: it can be the question's.
            plan = CheckPlaces(new[] { "Naruto 04", "Quiz 03 (1)" }, "1=Quiz 03 (1)", "4=Naruto 04");
            Check.Equal("Quiz 03 (1).txt" + string.Format(ByLastOne, 1, 3), plan.EarlierNote(), "the remark");
            CheckPlaces(new[] { "Naruto 2 (1)", "Bleach 5 (2)", "Akira 7 (3)", "Monster (4)" }, "1=Naruto 2 (1)", "2=Bleach 5 (2)", "3=Akira 7 (3)", "4=Monster (4)");

            // The bracket behind "Copy" is that of a copy and does not count among them.
            CheckPlaces(new[] { "Naruto 04", "Quiz 03 (1)", "Bleach 05 - Copy (2)" }, "3=Quiz 03 (1)", "4=Naruto 04", "5=Bleach 05 - Copy (2)");
        }

        [Test]
        public static void ASetThatFileExplorerNumberedKeepsItsNumbers()
        {
            string[] set = Enumerable.Range(1, 15).Select(i => i == 1 ? "Quiz 1" : "Quiz 1 (" + i + ")").ToArray();
            ImportPlan plan = PlanOf(set);
            CheckSet(plan, set, 1, "'Quiz 1' to 'Quiz 1 (15)'");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");

            plan = CheckPlaces(new[] { "Quiz 1", "Quiz 1 (2)", "Quiz 1 (3)" }, "1=Quiz 1", "2=Quiz 1 (2)", "3=Quiz 1 (3)");
            Check.Equal(string.Empty, plan.EarlierNote(), "three files: nothing to remark");

            // Capitals make no other name.
            CheckPlaces(
                new[] { "Quiz 1", "quiz 1 (2)", "QUIZ 1 (3)", "Naruto 04", "Bleach 05", "Akira 06" },
                "1=Quiz 1", "2=quiz 1 (2)", "3=QUIZ 1 (3)", "4=Naruto 04", "5=Bleach 05", "6=Akira 06");

            // The same beside so many others that the brackets are the smaller part.
            CheckPlaces(
                new[] { "Quiz 1", "Quiz 1 (2)", "Quiz 1 (3)", "Naruto 04", "Bleach 05", "Akira 06" },
                "1=Quiz 1", "2=Quiz 1 (2)", "3=Quiz 1 (3)", "4=Naruto 04", "5=Bleach 05", "6=Akira 06");
        }

        [Test]
        public static void AFileTakenByItsBracketsIsNamedUnlessEveryQuestionHasItsFile()
        {
            ImportPlan plan = CheckPlaces(
                new[] { "Anime Quiz (10)", "Anime Quiz (04)", "Anime Quiz (03)", "Anime Quiz (14) (2)" },
                "2=Anime Quiz (14) (2)", "3=Anime Quiz (03)", "4=Anime Quiz (04)", "10=Anime Quiz (10)");
            Check.Equal("Anime Quiz (14) (2).txt" + string.Format(ByLastOne, 2, 14), plan.EarlierNote(), "the remark");

            // Without brackets the files with one number show what is meant.
            plan = CheckPlaces(new[] { "Naruto 03", "Bleach 04", "Final Fantasy 7 05" }, "3=Naruto 03", "4=Bleach 04", "5=Final Fantasy 7 05");
            Check.Equal(string.Empty, plan.EarlierNote(), "no brackets");

            string[] set = SetOf(1, 15, (i, topic) => (i == 3 ? "Persona 5" : topic) + " (" + i + ")");
            plan = PlanOf(set);
            CheckSet(plan, set, 1, "a whole set");
            Check.Equal(string.Empty, plan.EarlierNote(), "a whole set gets no remark");
        }

        [Test]
        public static void TheDayAndTheMonthOfADateAreNoQuestionNumbers()
        {
            CheckPlaces(new[] { "2026-05-01 03 Persona 5" }, "3=2026-05-01 03 Persona 5");
            CheckPlaces(new[] { "2026-05-01 03 Persona 5", "2026-05-01 04 Naruto" }, "3=2026-05-01 03 Persona 5", "4=2026-05-01 04 Naruto");
            CheckPlaces(new[] { "Naruto 07 2026.05.01" }, "7=Naruto 07 2026.05.01");
            CheckPlaces(new[] { "Naruto 07_2026_05_01" }, "7=Naruto 07_2026_05_01");
            CheckPlaces(new[] { "01-05-2026 Naruto 07" }, "7=01-05-2026 Naruto 07");
            CheckPlaces(new[] { "Naruto 07 01.05.2026" }, "7=Naruto 07 01.05.2026");
            CheckPlaces(new[] { "Question 2026-05-01 03" }, "3=Question 2026-05-01 03");

            Check.Equal(3, QuestionImport.QuestionNumbers(new[] { null, "Naruto 3 2026-05-01" })[1], "beside a name that is null");

            ImportPlan plan = CheckPlaces(new[] { "2026-05-01" });
            // The name shows a 5 and a 1: the remark says what became of them.
            Check.Equal(
                "2026-05-01.txt was not imported: its name has no question number that counts and no question was free."
                + " Use a question's Browse... button to replace its file, or Clear All to start a new list."
                + " 2026-05-01.txt has a date in its name: its day and month are not taken for question numbers.",
                plan.EarlierNote(), "a date alone");

            // No date: the signs differ, or there are more digits.
            Check.Equal("Naruto 2026-05.03.txt", NameIn(PlanOntoAFullList("Naruto 2026-05.03"), 3), "two signs");
            Check.Equal("Naruto 03-05.2026.txt", NameIn(PlanOntoAFullList("Naruto 03-05.2026"), 3), "two signs, the year at the end");
            Check.Equal("Naruto 12026-05-03.txt", NameIn(PlanOntoAFullList("Naruto 12026-05-03"), 3), "five digits");
            Check.Equal("Naruto 05-03-20261.txt", NameIn(PlanOntoAFullList("Naruto 05-03-20261"), 5), "five digits at the end");

            string[] set = SetOf(1, 15, (i, topic) => topic + " " + i.ToString("00") + " 2026-05-" + (i + 3).ToString("00"));
            plan = PlanOf(set);
            CheckSet(plan, set, 1, "a set with dates");
            Check.Equal(string.Empty, plan.EarlierNote(), "a set with dates gets no remark");

            // The date shows which files are of one set: "Code Geass R2" is a title beside them.
            set = SetOf(1, 14, (i, topic) => topic + " " + i + " 2026-05-01");
            plan = PlanOf(With(set, "Code Geass R2"));
            CheckSet(plan, set, 1, "a set with a date and a title");
            Check.Equal("Code Geass R2.txt", NameIn(plan, 15), "the title takes the question that is left");

            // ... but a date and a number are no name that another file could be a version of.
            set = SetOf(1, 14, (i, topic) => i.ToString("00") + " 2026-05-01");
            plan = PlanOf(With(set, "Persona 5 2026-05-01"));
            Check.Equal("Persona 5 2026-05-01.txt", NameIn(plan, 15), "a title with the date");
        }

        [Test]
        public static void ANumberBehindTheWordThatManyFilesShareIsPartOfTheirName()
        {
            string[] set = Enumerable.Range(1, 15).Select(i => "Anime Questions 2 - " + i.ToString("00")).ToArray();
            ImportPlan plan = PlanOf(set);
            CheckSet(plan, set, 1, "'Anime Questions 2 - 01' to '- 15'");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");

            set = SetOf(1, 15, (i, topic) => "Questions 2 - " + i.ToString("00") + " " + (i == 9 ? "Persona 5" : topic));
            CheckSet(PlanOf(set), set, 1, "with topics, one of them with a number");

            // Three files are enough; two are two files for one question. Beside a file with another number
            // behind the same word they are not: that number changes there, so it is the question's
            // ("Question 5 take 1" to "Question 5 take 3" beside "Question 6").
            CheckPlaces(new[] { "Question 2 - 04", "Question 2 - 05", "Question 2 - 06" }, "4=Question 2 - 04", "5=Question 2 - 05", "6=Question 2 - 06");
            CheckPlaces(new[] { "Question 2 - 04", "Question 2 - 05", "Question 2 - 06", "Question 9" }, "2=Question 2 - 04", "9=Question 9");
            CheckPlaces(new[] { "Question 2 - 04", "Question 2 - 05" }, "2=Question 2 - 04");

            // One without another number, two with the same, or one that no question has: Question 2.
            CheckPlaces(new[] { "Question 2", "Question 2 - 05", "Question 2 - 06", "Question 2 - 07" }, "2=Question 2");
            CheckPlaces(new[] { "Question 2 - 04", "Question 2 - 05", "Question 2 - 05 b" }, "2=Question 2 - 04");
            CheckPlaces(new[] { "Question 2 - 04", "Question 2 - 05", "Question 2 - 16" }, "2=Question 2 - 04");

            // The numbers can be the first or the last of the others, and stand behind a Q themselves.
            CheckPlaces(
                new[] { "Question 2 Season 1 - 04", "Question 2 Season 1 - 05", "Question 2 Season 1 - 06" },
                "4=Question 2 Season 1 - 04", "5=Question 2 Season 1 - 05", "6=Question 2 Season 1 - 06");
            CheckPlaces(
                new[] { "Question 2 - 04 2026", "Question 2 - 05 2026", "Question 2 - 06 2026" },
                "4=Question 2 - 04 2026", "5=Question 2 - 05 2026", "6=Question 2 - 06 2026");
            CheckPlaces(new[] { "Question 2 Q4", "Question 2 Q5", "Question 2 Q6" }, "4=Question 2 Q4", "5=Question 2 Q5", "6=Question 2 Q6");

            // Three versions of one question are that.
            CheckPlaces(new[] { "Question 5 v1", "Question 5 v2", "Question 5 v3" }, "5=Question 5 v1");
        }

        [Test]
        public static void AFileThatStandsAtAnotherQuestionTakesNoneFromANewFile()
        {
            var held = new Dictionary<int, string> { { 9, "05 - Akira" }, { 10, "06 - Bleach" } };
            ImportPlan plan = CheckPlaces(held, true, new[] { "05 - Akira", "06 - Bleach", "5. Naruto" }, "5=5. Naruto", "9=05 - Akira", "10=06 - Bleach");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");

            held = new Dictionary<int, string> { { 9, "Quiz 05 - Akira" }, { 10, "Quiz 06 - Bleach" } };
            CheckPlaces(held, true, new[] { "Quiz 05 - Akira", "Quiz 06 - Bleach", "Persona 5" }, "5=Persona 5", "9=Quiz 05 - Akira", "10=Quiz 06 - Bleach");

            held = new Dictionary<int, string> { { 9, "Question 05" } };
            CheckPlaces(held, true, new[] { "Question 05", "Naruto 5", "Bleach 6" }, "5=Naruto 5", "6=Bleach 6", "9=Question 05");

            held = new Dictionary<int, string> { { 7, "Anime Quiz 05" } };
            CheckPlaces(
                held, false, new[] { "Anime Quiz 05", "Anime Quiz 06", "Anime Quiz 08", "Anime Quiz 09", "Persona 5" },
                "5=Persona 5", "6=Anime Quiz 06", "7=Anime Quiz 05", "8=Anime Quiz 08", "9=Anime Quiz 09");

            // At the question its number names it keeps it.
            held = new Dictionary<int, string> { { 5, "Anime Quiz 05" }, { 6, "Anime Quiz 06" } };
            plan = CheckPlaces(held, true, new[] { "Anime Quiz 05", "Anime Quiz 06", "Anime Quiz 07", "Persona 5" }, "5=Anime Quiz 05", "6=Anime Quiz 06", "7=Anime Quiz 07");
            Check.Equal("Persona 5.txt" + NotImportedOwn, plan.EarlierNote(), "the title gives way");

            // A file with the word is not one of the files whose half must carry a number.
            held = new Dictionary<int, string> { { 9, "Question 05" } };
            CheckPlaces(held, true, new[] { "Question 05", "Persona 5", "Naruto", "Bleach" }, "9=Question 05");

            // A complete set goes by its names, whatever the list held.
            string[] set = SetOf(1, 15, (i, topic) => i == 5 ? "Zeta 05" : topic + " " + i.ToString("00"));
            held = new Dictionary<int, string> { { 9, "Zeta 05" }, { 5, Path.GetFileNameWithoutExtension(set[8]) } };
            CheckSet(PlanOntoAListWith(held, true, set), set, 1, "a complete set");
        }

        [Test]
        public static void AFileOfAListFromZeroStandsAtTheQuestionOneHigher()
        {
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(0, 15).Select(i => "C:\\q\\Anime Quiz " + i.ToString("00") + ".txt").ToArray();
            Func<string[], ImportPlan> plan = names => QuestionImport.Plan(names.Select(n => "C:\\q\\" + n + ".txt"), 15, AnyQuestion, full, listed, true);

            ImportPlan again = plan(new[] { "Anime Quiz 05", "Anime Quiz 06", "Persona 5" });
            Check.Equal("Anime Quiz 05.txt", NameIn(again, 6), "question 6");
            Check.Sequence(new[] { "C:\\q\\Persona 5.txt" }, again.Skipped, "the title gives way");

            // The 0 that is read again has its say in a list that counts from 0.
            again = plan(new[] { "Anime Quiz 00", "Anime Quiz 05 new" });
            Check.Equal("Anime Quiz 05 new.txt", NameIn(again, 6), "question 6, corrected");
            // (One of the two is read again where it stands: only the other was taken one higher.)
            Check.Contains(
                "The numbers in the file names start at 0, so the numbered file that is new in the list was taken for the question one higher than the number in the name.",
                again.EarlierNote(), "the remark");
        }

        [Test]
        public static void TheZeroOfATitleThatIsOnlyReadAgainDoesNotMoveTheNewFiles()
        {
            var held = new Dictionary<int, string> { { 15, "Jujutsu Kaisen 0" } };
            ImportPlan plan = CheckPlaces(held, true, new[] { "Jujutsu Kaisen 0", "Anime Quiz 5" }, "5=Anime Quiz 5", "15=Jujutsu Kaisen 0");
            Check.False(plan.CountedFromZero, "not counted from 0");
            Check.Equal(string.Empty, plan.EarlierNote(), "nothing to remark");
            CheckPlaces(held, true, new[] { "Jujutsu Kaisen 0", "Naruto 5", "Bleach 6" }, "5=Naruto 5", "6=Bleach 6", "15=Jujutsu Kaisen 0");

            // Its other numbers have their say: with a 15 the names do not count from 0.
            held = new Dictionary<int, string> { { 15, "Quiz 15" } };
            CheckPlaces(held, true, new[] { "Quiz 15", "Quiz 00", "Quiz 01" }, "1=Quiz 01", "15=Quiz 15");

            // A new file with a 0 moves them as before.
            plan = CheckPlaces(new[] { "Naruto 0", "Bleach 5" }, "1=Naruto 0", "6=Bleach 5");
            Check.True(plan.CountedFromZero, "counted from 0");
        }

        [Test]
        public static void FilesThatAreNotUsableTakeNoPlaceFromAUsableOne()
        {
            Func<int[], IDictionary<int, string>> freeAt = free =>
                Enumerable.Range(1, 15).Where(q => !free.Contains(q)).ToDictionary(q => q, q => "File " + (char)('a' + q));

            // Two places, one usable file: it has one of them, the first of the others the other.
            CheckPlaces(freeAt(new[] { 5, 6 }), false, new[] { "bad a!", "bad b!", "Naruto" }, "5=bad a!", "6=Naruto");

            // One place, one usable file.
            CheckPlaces(freeAt(new[] { 5 }), false, new[] { "bad a!", "Naruto" }, "5=Naruto");

            // More usable files than places: the first by name, whatever they are.
            CheckPlaces(freeAt(new[] { 5 }), false, new[] { "Akira", "Naruto", "Zeta!" }, "5=Akira");

            string[] twelve = Enumerable.Range(1, 12).Select(i => "Question " + i).ToArray();
            ImportPlan plan = PlanOntoAListWith(NothingHeld, false, With(twelve, "Trigun", "Zeta", "bad a!", "bad b!"));
            Check.Equal("bad a!.txt", NameIn(plan, 13), "question 13");
            Check.Equal("Trigun.txt", NameIn(plan, 14), "question 14");
            Check.Equal("Zeta.txt", NameIn(plan, 15), "question 15");
            Check.Sequence(new[] { "C:\\q\\bad b!.txt" }, plan.Skipped, "left out");
        }

        [Test]
        public static void TheWordForANumberCanStandBetweenTheWordQuestionAndItsNumber()
        {
            CheckPlaces(
                new[] { "Question no. 3 v 9 x", "Q nr 4 - 12 Kingdoms", "Question  number   5 - 11eyes", "Question # 6 - 7 Seeds" },
                "3=Question no. 3 v 9 x", "4=Q nr 4 - 12 Kingdoms", "5=Question  number   5 - 11eyes", "6=Question # 6 - 7 Seeds");
        }

        [Test]
        public static void WordsThatAreNoEndingsAreStillReadAsBefore()
        {
            // Earlier tests write these names with "final" and "v2", which are taken off now.
            ImportPlan plan = PlanOf("7 Seeds 05 special", "Naruto 06 special", "Bleach 08 special");
            Check.Equal("7 Seeds 05 special.txt" + string.Format(PassedOverOne, 5), plan.EarlierNote(), "the number in front of one file");
            plan = PlanOf("5 - Question 3", "5 - Naruto 9 special", "Akira 2 special", "Bleach 4 special");
            Check.Equal("5 - Naruto 9 special.txt" + string.Format(PassedOverOne, 9), plan.EarlierNote(), "beside a file with the word");
            plan = CheckPlaces(new[] { "Quiz 04 R2", "Quiz 05 R2", "Quiz 06 R2" }, "4=Quiz 04 R2", "5=Quiz 05 R2", "6=Quiz 06 R2");
            Check.Equal(string.Empty, plan.EarlierNote(), "the same last number in every name");

            // As many are numbered alike by the last numbers as by the first: the last stand.
            CheckPlaces(
                new[] { "Quiz 03 - Akira 2", "Quiz 04 - Bleach 5", "Zeta 8 - Naruto 6 end", "Beta 9 - Lupin 7 end" },
                "2=Quiz 03 - Akira 2", "5=Quiz 04 - Bleach 5", "6=Zeta 8 - Naruto 6 end", "7=Beta 9 - Lupin 7 end");
        }

        [Test]
        public static void AFileThatStaysWhereItIsIsNotNamedForItsOtherNumbers()
        {
            // By the later number, by the number in front, and by the first of two.
            foreach (var one in new[]
            {
                new { Question = 4, Name = "04 - Final Fantasy 7", With = "03 - Persona 2" },
                new { Question = 15, Name = "4-15 Baccano", With = "Naruto 03" },
                new { Question = 5, Name = "Naruto 2 - 05", With = "Bleach 3 - 06" }
            })
            {
                ImportPlan plan = PlanOntoAFullList(one.Name, one.With);
                Check.Contains(one.Name + ".txt", plan.EarlierNote(), one.Name + ": named as a new file");
                var held = new Dictionary<int, string> { { one.Question, one.Name } };
                plan = PlanOntoAListWith(held, true, one.Name, one.With);
                Check.Equal(one.Name + ".txt", NameIn(plan, one.Question), one.Name);
                Check.False(plan.EarlierNote().Contains(one.Name), one.Name + ": not named: " + plan.EarlierNote());
            }
        }

        [Test]
        public static void PathsThatDifferInCapitalsGiveOneResultInEveryOrder()
        {
            string[] paths = { "C:\\q\\question 1.txt", "C:\\q\\QUESTION 1.txt", "C:\\q\\Question \uFF11.txt" };
            string first = null;
            foreach (int[] order in new[] { new[] { 0, 1, 2 }, new[] { 1, 0, 2 }, new[] { 2, 1, 0 }, new[] { 2, 0, 1 } })
            {
                ImportPlan plan = QuestionImport.Plan(order.Select(i => paths[i]), 15, AnyQuestion);
                string got = plan.Slots[0].SourcePath + " / " + string.Join(", ", plan.Skipped) + " / " + plan.EarlierNote();
                first = first ?? got;
                Check.Equal(first, got, "the same result");
                Check.Equal(1, plan.Skipped.Count, "the two spellings are one file");
            }
        }

        /// <summary>What is said of files that are not imported onto a full list, behind their names.</summary>
        private const string NoQuestionFree =
            " and no question was free. Use a question's Browse... button to replace its file, or Clear All to start a new list.";

        /// <summary>
        /// The remark of a plan without its last sentence, the one on files that were taken by a bare
        /// number in their names (<see cref="ImportPlan.TakenByNumberNote"/>). That sentence was added
        /// later and is said of every such file; the tests of the other sentences look at the remark
        /// without it, and it has tests of its own
        /// (<see cref="AFileTakenByABareNumberThatIsNotInFrontIsAlwaysNamed"/>).
        /// </summary>
        private static string EarlierNote(this ImportPlan plan)
        {
            string last = plan.TakenByNumberNote;
            if (last.Length == 0)
            {
                return plan.Note;
            }

            Check.True(plan.Note.EndsWith(last, StringComparison.Ordinal), "the sentence on bare numbers stands last in the remark: " + plan.Note);
            return plan.Note.Substring(0, plan.Note.Length - last.Length).TrimEnd();
        }

        /// <summary>Checks the whole remark on files chosen for an empty list.</summary>
        private static void CheckNote(string note, params string[] names)
        {
            Check.Equal(note, PlanOf(names).EarlierNote(), string.Join(" | ", names));
        }

        /// <summary>Checks the whole remark on files chosen onto a full list.</summary>
        private static void CheckNoteOntoAFullList(string note, params string[] names)
        {
            Check.Equal(note, PlanOntoAFullList(names).EarlierNote(), string.Join(" | ", names) + " onto a full list");
        }

        [Test]
        public static void TheWordForAQuestionIsPartOfTheNameOnlyWhereItsNumberNeverChanges()
        {
            // "Question 6" shows that the number behind the word is the question's.
            CheckPlaces(
                new[] { "Question 5 take 1", "Question 5 take 2", "Question 5 take 3", "Question 6" }, "5=Question 5 take 1", "6=Question 6");
            CheckPlaces(new[] { "Question 5 (1)", "Question 5 (2)", "Question 5 (3)", "Question 6" }, "5=Question 5 (1)", "6=Question 6");

            // The words before "Question" and its plural tell the names of two series apart.
            CheckPlaces(
                new[] { "Anime Questions 2 - 04", "Anime Questions 2 - 05", "Anime Questions 2 - 06", "Question 9" },
                "4=Anime Questions 2 - 04", "5=Anime Questions 2 - 05", "6=Anime Questions 2 - 06", "9=Question 9");
            CheckPlaces(
                new[] { "Questions 2 - 04", "Questions 2 - 05", "Questions 2 - 06", "Question 9" },
                "4=Questions 2 - 04", "5=Questions 2 - 05", "6=Questions 2 - 06", "9=Question 9");
            CheckPlaces(
                new[] { "Anime Question 2 - 04", "Anime Question 2 - 05", "Anime Question 2 - 06", "Anime Question 9" },
                "2=Anime Question 2 - 04", "9=Anime Question 9");

            // The other numbers stand behind the same words, or they are those of titles.
            CheckPlaces(
                new[] { "Question 3 - Final Fantasy 7", "Question 3 - Persona 5", "Question 3 - Lupin 2" }, "3=Question 3 - Lupin 2");

            // A set of fifteen that counts from 0.
            string[] set = Enumerable.Range(0, 15).Select(i => "Questions 2 - " + i.ToString("00")).ToArray();
            CheckSet(PlanOf(set), set, 1, "'Questions 2 - 00' to '- 14'");
        }

        [Test]
        public static void FilesThatShareTheNumberBehindTheWordAreSpokenOf()
        {
            const string shared = ": 3 of the chosen files have the same number behind \"Question\" or \"Q\".";
            CheckNote(
                "Question 5 take 1.txt, Question 5 take 2.txt, Question 5 take 3.txt were read by other numbers in their names, and not as Question 5" + shared,
                "Question 5 take 1", "Question 5 take 2", "Question 5 take 3");

            // The one whose other number is the same is where both say.
            CheckNote(
                "Question 5 take 6.txt, Question 5 take 7.txt were read by other numbers in their names, and not as Question 5" + shared,
                "Question 5 take 5", "Question 5 take 6", "Question 5 take 7");

            // So are four and more.
            CheckNote(
                "Question 5 take 1.txt, Question 5 take 2.txt, Question 5 take 3.txt, Question 5 take 4.txt were read by other numbers in their "
                + "names, and not as Question 5: 4 of the chosen files have the same number behind \"Question\" or \"Q\".",
                "Question 5 take 1", "Question 5 take 2", "Question 5 take 3", "Question 5 take 4");

            // Two series: each has its own number of files.
            CheckNote(
                "Anime Question 2 - 04.txt, Anime Question 2 - 05.txt, Anime Question 2 - 06.txt were read by other numbers in their names, "
                + "and not as Question 2" + shared
                + " Manga Question 3 - 07.txt, Manga Question 3 - 08.txt, Manga Question 3 - 09.txt, Manga Question 3 - 10.txt were read by other "
                + "numbers in their names, and not as Question 3: 4 of the chosen files have the same number behind \"Question\" or \"Q\".",
                "Anime Question 2 - 04", "Anime Question 2 - 05", "Anime Question 2 - 06",
                "Manga Question 3 - 07", "Manga Question 3 - 08", "Manga Question 3 - 09", "Manga Question 3 - 10");
        }

        [Test]
        public static void ANumberOfAVersionIsTheQuestionsWhereTheFilesHaveNoOther()
        {
            CheckPlaces(new[] { "Naruto v03", "Persona 5 v04", "Bleach v06" }, "3=Naruto v03", "4=Persona 5 v04", "6=Bleach v06");
            CheckPlaces(new[] { "Yakuza 0 v10", "Berserk v2" }, "2=Berserk v2", "10=Yakuza 0 v10");
            CheckPlaces(new[] { "Gundam 00 v3", "Naruto 04", "Bleach 05" }, "3=Gundam 00 v3", "4=Naruto 04", "5=Bleach 05");

            // Half of the files are enough, fewer are not.
            CheckPlaces(new[] { "Naruto v03", "Persona 5 v04" }, "3=Naruto v03", "4=Persona 5 v04");
            CheckPlaces(new[] { "Naruto v03", "Quiz 05 v4", "Quiz 06 v4" }, "3=Naruto v03", "5=Quiz 05 v4", "6=Quiz 06 v4");

            // A 0 behind the words of another number, or in front, is a number.
            CheckPlaces(new[] { "Quiz 00 v2", "Quiz 01", "Quiz 02" }, "1=Quiz 00 v2", "2=Quiz 01", "3=Quiz 02");
            CheckPlaces(new[] { "00 Naruto v2", "01 Bleach", "02 Akira" }, "1=00 Naruto v2", "2=01 Bleach", "3=02 Akira");
            Check.Equal("Trigun - 00 v2.txt", NameIn(PlanOntoAListFromZero("Trigun - 00 v2"), 1), "a list that counts from 0 has a place for a 0");
            string[] set = SetOf(0, 14, (i, topic) => topic + " " + i.ToString("00") + (i == 0 ? " v2" : string.Empty));
            CheckSet(PlanOf(set), set, 1, "a whole set from 0");

            // The first number of the name, when the version is taken off, is not the question's.
            CheckPlaces(new[] { "Area 88 05 v2", "Naruto 06" }, "5=Area 88 05 v2", "6=Naruto 06");
            CheckPlaces(new[] { "Quiz 05(1)", "Quiz 06", "Quiz 07" }, "5=Quiz 05(1)", "6=Quiz 06", "7=Quiz 07");
        }

        [Test]
        public static void ANumberWithAZeroInFrontIsTheNameOfASecondVersion()
        {
            ImportPlan plan = CheckPlaces(new[] { "05", "07 (corrected)", "07 old", "08" }, "5=05", "7=07 old", "8=08");
            Check.Equal("2 of the chosen files are named for Question 7: 07 old.txt was used and 07 (corrected).txt was left out.", plan.EarlierNote(), "both are for question 7");
            string[] set = Enumerable.Range(1, 14).Select(i => i.ToString("00")).ToArray();
            plan = PlanOf(With(set, "07 old"));
            Check.True(NameIn(plan, 15) == null, "the old version is not put with question 15");
            Check.Equal("07.txt", NameIn(plan, 7), "the plainer name");

            // Without the zero it can be a title.
            plan = PlanOf(With(Enumerable.Range(1, 14).Select(i => i.ToString()).ToArray(), "7 Seeds"));
            Check.Equal("7 Seeds.txt", NameIn(plan, 15), "a title");
        }

        [Test]
        public static void SeasonAndEpisodeAreReadByTheEpisode()
        {
            CheckPlaces(new[] { "S01E05", "S02E06" }, "5=S01E05", "6=S02E06");
            CheckPlaces(new[] { "Season 1 Episode 01", "Season 4 Episode 03" }, "1=Season 1 Episode 01", "3=Season 4 Episode 03");

            // A sign between the two, words behind the last, or two last numbers that are the same: as before.
            CheckPlaces(new[] { "Quiz 04 - Final Fantasy 7", "Quiz 05 - Final Fantasy 13" }, "4=Quiz 04 - Final Fantasy 7", "5=Quiz 05 - Final Fantasy 13");
            CheckPlaces(new[] { "Quiz 04 of 15", "Quiz 12 of 15" }, "4=Quiz 04 of 15", "12=Quiz 12 of 15");
            CheckPlaces(new[] { "Ep 1 Area 5 Naruto", "Ep 2 Area 6 Bleach" }, "1=Ep 1 Area 5 Naruto", "2=Ep 2 Area 6 Bleach");

            // A word that begins with a number is a title behind the number of the question.
            CheckPlaces(new[] { "Quiz 13 - 11eyes", "Quiz 02 - 7 Seeds" }, "2=Quiz 02 - 7 Seeds", "13=Quiz 13 - 11eyes");

            // Volumes and questions: the words behind the last numbers do not make the first the question's.
            CheckPlaces(
                new[] { "Vol 1 - 03 Naruto", "Vol 2 - 04 Bleach", "Vol 3 - 05 Akira" }, "3=Vol 1 - 03 Naruto", "4=Vol 2 - 04 Bleach", "5=Vol 3 - 05 Akira");
        }

        [Test]
        public static void FilesThatAreNumberedByTheirDatesOnlyGoByThem()
        {
            CheckPlaces(new[] { "Naruto 2026-05-03", "Bleach 2026-05-04" }, "3=Naruto 2026-05-03", "4=Bleach 2026-05-04");

            // One date alone, two the same, a file without one, or numbers beside the dates: a date is a date.
            Check.True(PlanOntoAFullList("Naruto 2026-05-03").Slots.All(s => s == null), "one file");
            Check.True(PlanOntoAFullList("Naruto 2026-05-03", "Bleach 2026-05-03").Slots.All(s => s == null), "the same date");
            Check.True(PlanOntoAFullList("Naruto 2026-05-03", "Bleach 2026-05-04", "Akira").Slots.All(s => s == null), "a file without a date");
            CheckPlaces(new[] { "Naruto 7 2026-05-03", "Bleach 2026-05-04" }, "7=Naruto 7 2026-05-03");

            // Days and months of one digit, in both orders; and two dates in a name.
            CheckPlaces(new[] { "Quiz 05 2026-5-1", "Quiz 06 2026-5-2" }, "5=Quiz 05 2026-5-1", "6=Quiz 06 2026-5-2");
            CheckPlaces(new[] { "Quiz 05 1.4.2026", "Quiz 06 2.4.2026" }, "5=Quiz 05 1.4.2026", "6=Quiz 06 2.4.2026");
            CheckPlaces(new[] { "2026-05-01 2026-05-02 Naruto 07", "Bleach 08" }, "7=2026-05-01 2026-05-02 Naruto 07", "8=Bleach 08");

            // Behind a date a title can begin with a number.
            CheckPlaces(new[] { "2024.05.01_11eyes_7" }, "7=2024.05.01_11eyes_7");
            CheckPlaces(new[] { "2026-05-01 03 Persona 5" }, "3=2026-05-01 03 Persona 5");
        }

        [Test]
        public static void ATitleGivesWayOnlyToAFileThatIsThere()
        {
            // The usable file that is read again at question 9 leaves question 5 to the title when the other is broken.
            var held = new Dictionary<int, string> { { 9, "Quiz 05" } };
            string[] names = { "C:\\q\\Quiz 05.txt", "C:\\n\\Quiz 05!.txt", "C:\\n\\Persona 5.txt", "C:\\n\\Quiz 06.txt", "C:\\n\\Quiz 08.txt" };
            string[] listed = Enumerable.Range(1, 15).Select(q => q == 9 ? names[0] : "C:\\old\\File " + (char)('a' + q) + ".txt").ToArray();
            ImportPlan plan = QuestionImport.Plan(names, 15, UsableOrNot, Enumerable.Repeat(true, 15).ToArray(), listed);
            Check.Equal(names[0], plan.Slots[8].SourcePath, "read again at question " + held.Keys.Single());
            Check.Equal(names[2], plan.Slots[4].SourcePath, "the usable title");

            // Read again at two questions, one of them its own: it is the file for question 5.
            listed = Enumerable.Range(1, 15).Select(q => q == 3 || q == 5 ? names[0] : "C:\\old\\File " + (char)('a' + q) + ".txt").ToArray();
            plan = QuestionImport.Plan(new[] { names[0], names[2], names[3] }, 15, UsableOrNot, Enumerable.Repeat(true, 15).ToArray(), listed);
            Check.Sequence(new[] { names[2] }, plan.Skipped, "the title gives way");

            // Two titles for one broken file: one of them is used.
            string[] set = Enumerable.Range(1, 14).Select(i => "Quiz " + i.ToString("00") + (i == 7 ? "!" : string.Empty)).ToArray();
            plan = PlanOntoAListWith(NothingHeld, false, With(set, "Persona 7", "Final Fantasy 7"));
            Check.Equal("Persona 7.txt", NameIn(plan, 7), "question 7");
            Check.True(NameIn(plan, 15) == null, "the other title is a second file for question 7");

            // A third number that is that of another file.
            CheckNoteOntoAFullList(
                "2 of the chosen files are named for Question 3: Naruto 3.txt was used and Naruto 88 3 2026.txt was left out.",
                "Naruto 3", "Bleach 4", "Naruto 88 3 2026");
        }

        [Test]
        public static void TheRemarkSaysWhyANumberInFrontWasNotTaken()
        {
            CheckNoteOntoAFullList(
                "7 Seeds 03.txt begins with a number that was not taken for its question number: it was taken for Question 3 by another number in its name,"
                + " because another of the chosen files is named for Question 7."
                + " Persona 5 04.txt" + string.Format(ByLastOne, 4, 5),
                "7 Seeds 03", "Persona 5 04", "Naruto 05", "Question 7");
            CheckNoteOntoAFullList(
                "7 Seeds 03.txt, 8 Man 04.txt begin with numbers that were not taken for their question numbers: they were taken by other numbers in their names,"
                + " because other chosen files are named for those questions.",
                "7 Seeds 03", "8 Man 04", "Naruto 05", "Question 7", "Question 8");

            // The number that is shared may be another file's: the remark names it.
            CheckNote(
                "05 - Akira 06.txt, 12 - Bleach 04.txt, 12 - Naruto 03.txt" + string.Format(PassedOverSharedSeveral, 12),
                "12 - Naruto 03", "12 - Bleach 04", "05 - Akira 06");
            CheckNote(
                "3 Akira 06.txt, 3 Lupin 07.txt, 12 - Bleach 04.txt, 12 - Naruto 05.txt" + string.Format(PassedOverSharedSeveral, "the same number"),
                "12 - Naruto 05", "12 - Bleach 04", "3 Akira 06", "3 Lupin 07");

            // Where four others or more are numbered and half of them like this file, it is not spoken of.
            CheckNote(
                string.Empty, "1-01 Naruto", "1-02 Bleach", "2-03 Akira", "2-04 Monster", "3-05 Lupin", "3-06 Trigun", "4-07 Baccano");
            CheckNote("2-03 Akira.txt, 4-07 Baccano.txt" + string.Format(PassedOverSharedSeveral, 1), "1-01 Naruto", "1-02 Bleach", "2-03 Akira", "4-07 Baccano");
        }

        [Test]
        public static void AFileThatWasLeftOutIsNotSaidToBeTaken()
        {
            CheckNoteOntoAFullList(
                "2 of the chosen files are named for Question 3: Naruto 2 03.txt was used and Bleach 2 new 03.txt was left out."
                + " Naruto 2 03.txt" + string.Format(ByLastOne, 3, 2)
                + " Bleach 2 new 03.txt was read as Question 3 by the last number in its name, and not as Question 2 by the first.",
                "Naruto 2 03", "Bleach 2 new 03", "Akira 04");
        }

        [Test]
        public static void TheRemarkSaysWhyAnotherNumberWasNotTaken()
        {
            const string places = " have no question number that counts in their names and were put at the first free places: ";
            CheckNote(
                "Akira v2.txt, Bleach 2.txt, Naruto.txt" + places + "Questions 2, 3 and 4."
                + " Akira v2.txt, Bleach 2.txt have the same number in their names, 2, so it was not taken for a question number.",
                "Akira v2", "Bleach 2", "Naruto", "Question 1");
            CheckNote(
                "Akira 2 b.txt, Akira 2 c.txt, Monster x.txt, Naruto 3.txt, Zeta.txt" + places + "Questions 2, 3, 4, 5 and 6."
                + " Akira 2 b.txt, Akira 2 c.txt have the same number in their names, 2, so it was not taken for a question number."
                + " Naruto 3.txt has a number in its name that was not taken for a question number: too few of the files chosen with it carry a number of their own.",
                "Akira 2 b", "Akira 2 c", "Naruto 3", "Monster x", "Zeta", "Question 1");

            // A number in the middle, that of a version, and a date.
            CheckNote(
                "Bleach.txt, Naruto 99 5 88.txt" + places + "Questions 2 and 3."
                + " Naruto 99 5 88.txt has a number in its name that was not taken for a question number: it is neither the first nor the last number in the name.",
                "Naruto 99 5 88", "Bleach", "Question 1");
            CheckNoteOntoAFullList(
                "Lupin 77 6 66.txt, Naruto 99 5 88.txt were not imported: their names have no question number that counts" + NoQuestionFree
                + " Lupin 77 6 66.txt, Naruto 99 5 88.txt have numbers in their names that were not taken for question numbers:"
                + " they are neither the first nor the last numbers in the names.",
                "Naruto 99 5 88", "Lupin 77 6 66");
            CheckNote(
                "0 Zero v5.txt, Bleach.txt" + places + "Questions 2 and 3."
                + " 0 Zero v5.txt has a number in its name that was not taken for a question number: it says which version or copy of a file this is.",
                "Question 1", "0 Zero v5", "Bleach");
            CheckNoteOntoAFullList(
                "2026-05-01 Naruto.txt, 2026-05-02 Bleach.txt, Akira.txt were not imported: their names have no question number that counts" + NoQuestionFree
                + " 2026-05-01 Naruto.txt, 2026-05-02 Bleach.txt have dates in their names: their days and months are not taken for question numbers.",
                "2026-05-01 Naruto", "2026-05-02 Bleach", "Akira");
        }

        [Test]
        public static void FirstAndLastAreSaidOnlyWhereTheHostSeesThem()
        {
            CheckNote("Final Fantasy 7 05 v2.txt was taken for Question 5 by one number in its name, and not for Question 7 by another.", "Final Fantasy 7 05 v2");
            CheckNote("7 Seeds 01 v2.txt was taken for Question 7 by one number in its name, and not for Question 1 by another.", "7 Seeds 01 v2");
            CheckNote(
                "Final Fantasy 7 05 2026-06-01.txt, Persona 5 06 2026-06-01.txt were taken by one of the numbers in their names each,"
                + " and not by another that a question could have.",
                "Final Fantasy 7 05 2026-06-01", "Persona 5 06 2026-06-01");

            // "2026-05-01 05 Naruto 3" does not begin with a 5.
            CheckNote(
                "2026-05-01 05 Naruto 3.txt was taken for Question 3 by one number in its name, and not for Question 5 by another.",
                "2026-05-01 05 Naruto 3", "Akira 4", "Bleach 6");
            CheckNoteOntoAFullList(
                "2026-05-01 05 Naruto.txt, Akira.txt, Bleach.txt, Monster.txt were not imported: their names have no question number that counts" + NoQuestionFree
                + " 2026-05-01 05 Naruto.txt has a number in its name that was not taken for a question number: too few of the files chosen with it carry a number of their own.",
                "2026-05-01 05 Naruto", "Akira", "Bleach", "Monster");
        }

        [Test]
        public static void ABatchWithoutNumbersIsTakenInTheOrderOfItsNamesAndThatIsSaid()
        {
            CheckNote(InNameOrder, "Akira", "Bleach");
            CheckNote(InNameOrderRange, "Akira 2019", "Bleach");
            CheckNote(InNameOrderRange, "Question 16", "Question 17");
            CheckNote(InNameOrderCounts, "Akira 7", "Bleach", "Naruto", "Monster");
            CheckNote(string.Empty, "Akira");
            CheckNote(
                "16 files were chosen but a game has 15 questions. " + InNameOrder + " 1 was left out: Zeta.txt.", With(Topics, "Zeta").Take(16).ToArray());
        }

        [Test]
        public static void TheRemarkOnNamesThatCountFromZeroIsTrueOfEveryFile()
        {
            const string list = "The files in the list are numbered from 0, so ";
            const string higher = " the question one higher than the number in the name.";
            const string notNumbered = " was not imported: its name has no question number from 0 to 14" + NoQuestionFree;
            Check.Equal(list + "this file was again taken for" + higher, PlanOntoAListFromZero("Quiz 03").EarlierNote(), "one file");
            Check.Equal(list + "the numbered file was again taken for" + higher + " Akira.txt" + notNumbered, PlanOntoAListFromZero("Quiz 03", "Akira").EarlierNote(), "one of two");
            Check.Equal(
                list + "the numbered files were again taken for" + higher + " Akira.txt" + notNumbered,
                PlanOntoAListFromZero("Quiz 03", "Quiz 04", "Akira").EarlierNote(), "two of three");

            // No number was read: the numbers of a question are 0 to 14 there all the same.
            Check.Equal(
                "Akira.txt, Bleach.txt were not imported: their names have no question number from 0 to 14" + NoQuestionFree,
                PlanOntoAListFromZero("Akira", "Bleach").EarlierNote(), "no number");
            Check.Equal(
                "Akira.txt, Bleach.txt, Monster.txt, Naruto 0.txt were not imported: their names have no question number that counts" + NoQuestionFree
                + " Naruto 0.txt" + NotTakenOne,
                PlanOntoAListFromZero("Naruto 0", "Akira", "Bleach", "Monster").EarlierNote(), "a 0 that was not taken");

            // Files that are read again in their places were not taken one higher.
            var held = new Dictionary<int, string> { { 1, "Quiz 00" }, { 2, "Quiz 01" } };
            Func<string[], string> noteOf = names =>
            {
                string[] listed = Enumerable.Range(1, 15).Select(q => held.ContainsKey(q) ? "C:\\q\\" + held[q] + ".txt" : null).ToArray();
                return QuestionImport.Plan(names.Select(n => "C:\\q\\" + n + ".txt"), 15, AnyQuestion, listed.Select(l => l != null).ToArray(), listed, true).EarlierNote();
            };
            Check.Equal(string.Empty, noteOf(new[] { "Quiz 00", "Quiz 01" }), "both are read again");
            Check.Equal(
                "The numbers in the file names start at 0, so the numbered files that are new in the list were taken for" + higher,
                noteOf(new[] { "Quiz 00", "Quiz 01", "Quiz 02", "Quiz 03" }), "two new files");

            // A file that was left out for one that is read again was not taken at all.
            held = new Dictionary<int, string> { { 6, "0 Zero" } };
            Check.Equal(
                list + "the numbered file that is new in the list was again read as" + higher
                + " 2 of the chosen files are for Question 6: 0 Zero.txt was used and Monster 05.txt was left out.",
                noteOf(new[] { "Monster 05", "0 Zero" }), "a file that was left out");
        }

        [Test]
        public static void TheRemarkOnACompleteSetSaysWhyAFileWasLeftOut()
        {
            const string sixteen = "16 files were chosen but a game has 15 questions. ";
            const string eighteen = "18 files were chosen but a game has 15 questions. ";
            string[] quiz = SetOf(1, 15, (i, topic) => "Anime Quiz " + i.ToString("00"));
            CheckNote(sixteen + "Notes.txt was left out: its name has no question number from 1 to 15.", With(quiz, "Notes"));
            CheckNote(
                eighteen + "Persona 5.txt was left out: another of the chosen files is named for Question 5."
                + " 7 Seeds.txt, Final Fantasy 7.txt were left out: another of the chosen files is named for Question 7.",
                With(quiz, "Persona 5", "7 Seeds", "Final Fantasy 7"));
            CheckNote(
                "19 files were chosen but a game has 15 questions."
                + " 3-gatsu no Lion.txt, 7 Seeds.txt, 11eyes.txt, Persona 5.txt were left out: other chosen files are named for the questions whose numbers they carry.",
                With(quiz, "Persona 5", "7 Seeds", "11eyes", "3-gatsu no Lion"));
            CheckNote(
                sixteen + "Kaisen 0.txt was left out: its name has no question number from 1 to 15. Kaisen 0.txt" + ZeroOne, With(quiz, "Kaisen 0"));
            CheckNote(
                "17 files were chosen but a game has 15 questions. Kaisen 99 5 88.txt, Notes.txt were left out: their names have no question number that counts."
                + " Kaisen 99 5 88.txt has a number in its name that was not taken for a question number: it is neither the first nor the last number in the name.",
                With(quiz, "Notes", "Kaisen 99 5 88"));

            // "Not a question file" is the reason only where no other such file has a place.
            Func<string[], string> note = names => PlanOntoAListWith(NothingHeld, false, names).EarlierNote();
            Check.Equal(
                sixteen + "1 file was left out because it is not a question file: Topics!.txt."
                + " (A separate topic file is no longer needed: the topic is line 1 of each question file.)",
                note(With(quiz, "Topics!")), "the topic file");
            Check.Equal(
                sixteen + "Notes!.txt has no question number from 1 to 15 in its name and was put at the first free place: Question 15."
                + " Topics!.txt was left out: its name has no question number from 1 to 15.",
                note(With(quiz.Take(14).ToArray(), "Notes!", "Topics!")), "one of two such files has a place");
        }

        [Test]
        public static void ManyQuestionsWithSeveralFilesAreSummedUp()
        {
            string[] twice = Enumerable.Range(1, 5).SelectMany(i => new[] { "Question " + i, "Question " + i + " b" }).ToArray();
            string three = string.Join(" ", Enumerable.Range(1, 3).Select(i =>
                "2 of the chosen files are named for Question " + i + ": Question " + i + ".txt was used and Question " + i + " b.txt was left out."));
            CheckNote(three + " Several of the chosen files are also named for Questions 4 and 5: one was used for each, and 2 files were left out.", twice);
            CheckNote(
                three + " 2 of the chosen files are named for Question 4: Question 4.txt was used and Question 4 b.txt was left out.", twice.Take(8).ToArray());

            // Every one of them is among the files that were left out.
            Check.Equal(5, PlanOf(twice).Skipped.Count, "left out");

            // A file that is read again is not "named" for its question.
            ImportPlan plan = PlanOntoAListWith(new Dictionary<int, string> { { 5, "Naruto" } }, true, With(twice, "Naruto"));
            Check.Contains(" Several of the chosen files are also for Questions 4 and 5: one was used for each, and 3 files were left out.", plan.EarlierNote(), "with a file of the list");
        }

        [Test]
        public static void TwoFilesOfOneShownNameAreToldApart()
        {
            // In two folders: as many folders as it takes, one of them mostly.
            Func<string[], string> note = paths => QuestionImport.Plan(paths, 15, AnyQuestion).EarlierNote();
            Check.Equal(
                "2 of the chosen files are named for Question 1: Monday\\01.txt was used and Tuesday\\01.txt was left out.",
                note(new[] { "C:\\q\\Monday\\01.txt", "C:\\q\\Tuesday\\01.txt" }), "two folders");
            Check.Equal(
                "2 of the chosen files are named for Question 1: a\\q\\01.txt was used and b\\q\\01.txt was left out.",
                note(new[] { "C:\\a\\q\\01.txt", "C:\\b\\q\\01.txt" }), "two folders of one name");
            Check.Equal(
                "2 of the chosen files are named for Question 1: C:\\q\\01.txt was used and D:\\q\\01.txt was left out.",
                note(new[] { "C:\\q\\01.txt", "D:\\q\\01.txt" }), "two drives");

            // Long names that differ in the middle only: whole up to 80 characters, else with the place where they differ.
            const string end = " - reviewed by the whole team (final)";
            string one = "Anime Convention Winter 2026 Question 05 Naruto";
            string two = "Anime Convention Winter 2026 Question 05 Bleach";
            Check.Equal(QuestionImport.ShownName(one + end + ".txt"), QuestionImport.ShownName(two + end + ".txt"), "the names look the same");
            Check.Equal(
                "2 of the chosen files are named for Question 5: " + two.Replace("Anime Convention ", string.Empty) + " (final and checked).txt was used and "
                + one.Replace("Anime Convention ", string.Empty) + " (final and checked).txt was left out.",
                note(new[] { one, two }.Select(n => "C:\\q\\" + n.Replace("Anime Convention ", string.Empty) + " (final and checked).txt").ToArray()), "whole names");
            string longer = note(new[] { one, two }.Select(n => "C:\\q\\" + n + end + ".txt").ToArray());
            Check.Contains("Bleach", longer, "the place where they differ");
            Check.Contains("Naruto", longer, "the place where they differ");
            Check.True(longer.Length < 220, "but not the whole names: " + longer);

            // Other files keep the name that every page shows.
            Check.Contains("Question 7.txt was used and Question 7 b.txt", note(new[] { "C:\\q\\Question 7.txt", "D:\\q\\Question 7 b.txt" }), "names that differ");
        }

        /// <summary>Checks, for files chosen onto an empty list, the whole remark and the question of each.</summary>
        private static void CheckImport(string note, string[] names, params string[] places)
        {
            Check.Equal(note, CheckPlaces(NothingHeld, false, names, places).EarlierNote(), string.Join(" | ", names));
        }

        /// <summary>The same onto a full list.</summary>
        private static void CheckImportOntoAFullList(string note, string[] names, params string[] places)
        {
            Check.Equal(note, CheckPlaces(NothingHeld, true, names, places).EarlierNote(), string.Join(" | ", names) + " onto a full list");
        }

        [Test]
        public static void EndingsAndDatesAreNotTheNumbersOfQuestions()
        {
            CheckImportOntoAFullList(
                string.Empty,
                new[] { "7 - Copy(3)" },
                "7=7 - Copy(3)");

            // No question has the number 16.
            CheckImportOntoAFullList(
                string.Empty,
                new[] { "16 v2" },
                "2=16 v2");

            // One file whose only number is that of a version is not enough.
            CheckImport(
                string.Empty,
                new[] { "Quiz v2", "Naruto 05 v2", "Bleach 06 v3", "Akira 07" },
                "2=Quiz v2", "5=Naruto 05 v2", "6=Bleach 06 v3", "7=Akira 07");

            CheckImportOntoAFullList(
                string.Empty,
                new[] { "Naruto - Copy (2)", "Bleach 05 - Copy (3)" },
                "2=Naruto - Copy (2)", "5=Bleach 05 - Copy (3)");

            // The number in brackets can still be that of the question here.
            CheckImportOntoAFullList(
                "Quiz 07 06 (2).txt was taken for Question 7 by the first number in its name, and not for Question 2 by the last.",
                new[] { "Bleach (2) (2)", "Naruto 14 14", "Quiz 07 06 (2)" },
                "2=Bleach (2) (2)", "7=Quiz 07 06 (2)", "14=Naruto 14 14");

            CheckImportOntoAFullList(
                "1.4.2026.txt was not imported: its name has no question number that counts"
                + NoQuestionFree
                + " 1.4.2026.txt has a date in its name: its day and month are not taken for question numbers.",
                new[] { "1.4.2026" });

            CheckImportOntoAFullList(
                "Naruto 2.5.2026 - 03.05.2026.txt was not imported: its name has no question number that counts"
                + NoQuestionFree
                + " Naruto 2.5.2026 - 03.05.2026.txt has a date in its name: its day and month are not taken for question numbers.",
                new[] { "Naruto 2.5.2026 - 03.05.2026" });
        }

        [Test]
        public static void NamesWithMoreThanASeasonAndANumberAreReadLikeASet()
        {
            // Three numbers.
            CheckImportOntoAFullList(
                "Quiz 03 Season 1 Part 2.txt, Quiz 04 Season 2 Part 5.txt were taken by the first numbers in their names, and not by the last.",
                new[] { "Quiz 03 Season 1 Part 2", "Quiz 04 Season 2 Part 5" },
                "3=Quiz 03 Season 1 Part 2", "4=Quiz 04 Season 2 Part 5");

            // Other words between them.
            CheckImport(
                "Quiz 3 Naruto 5.txt, Quiz 4 Bleach 7.txt were taken by the first numbers in their names, and not by the last.",
                new[] { "Quiz 3 Naruto 5", "Quiz 4 Bleach 7" },
                "3=Quiz 3 Naruto 5", "4=Quiz 4 Bleach 7");

            // One last number twice.
            CheckImport(
                "2 of the chosen files are named for Question 2: Season 2 Quiz 5.txt was used and Season 2 Quiz 6.txt was left out. Season 1 "
                + "Quiz 5.txt, Season 2 Quiz 5.txt were taken by the first numbers in their names, and not by the last. Season 2 Quiz 6.txt was "
                + "read as Question 2 by the first number in its name, and not as Question 6 by the last.",
                new[] { "Season 1 Quiz 5", "Season 2 Quiz 5", "Season 2 Quiz 6" },
                "1=Season 1 Quiz 5", "2=Season 2 Quiz 5");
        }

        [Test]
        public static void AVersionOfTwoFilesGoesToTheFirstOfThem()
        {
            CheckImport(
                "2 of the chosen files are named for Question 2: Naruto 2.txt was used and Naruto 2 3 99.txt was left out.",
                new[] { "Naruto 2", "Naruto 3", "Naruto 2 3 99" },
                "2=Naruto 2", "3=Naruto 3");

            // The file with the word cannot be used.
            CheckImportOntoAFullList(
                "2 of the chosen files are named for Question 5: Gundam 05.txt was used and Question 05!.txt was left out.",
                new[] { "Question 05!", "Gundam 05" },
                "5=Gundam 05");

            // Without its shared number "Question5a" is the words "Question" and "a".
            CheckImportOntoAFullList(
                "2 of the chosen files are named for Question 3: A 3.txt was used and Question5a 3 99.txt was left out. Question5a 4 99.txt, "
                + "Question5a 6 99.txt were not imported: their names have no question number that counts"
                + NoQuestionFree
                + " Question5a 4 99.txt, Question5a 6 99.txt have numbers in their names that were not taken for question numbers: the files "
                + "chosen with them are not numbered in the same way. Akira 1 9.txt, Bleach 1 8.txt, Monster 1 10.txt, Naruto 1 7.txt were "
                + "taken by the last numbers in their names, and not by the first. Question5a 3 99.txt was read by another number in its name, "
                + "and not as Question 5: 3 of the chosen files have the same number behind \"Question\" or \"Q\".",
                new[] { "Question5a 3 99", "Question5a 4 99", "Question5a 6 99", "A 3", "Naruto 1 7", "Bleach 1 8", "Akira 1 9",
                    "Monster 1 10" },
                "3=A 3", "7=Naruto 1 7", "8=Bleach 1 8", "9=Akira 1 9", "10=Monster 1 10");

            // A file that is read again at Question 2 leaves Question 3 to the title.
            CheckPlaces(
                new Dictionary<int, string> { { 2, "03 - Top 10 anime" } }, true,
                new[] { "03 - Top 10 anime", "3-gatsu no Lion 11", "04 - Final Fantasy 7", "Naruto 08" },
                "2=03 - Top 10 anime", "3=3-gatsu no Lion 11", "4=04 - Final Fantasy 7", "8=Naruto 08");
        }

        [Test]
        public static void TheReasonForANumberInFrontIsTrueOfTheBatch()
        {
            // No file got Question 7: it is not said that another one did.
            CheckImportOntoAFullList(
                "5 - Bleach.txt, 7 - Naruto.txt, 7 Seeds.txt, Akira.txt, Lupin.txt and 2 more were not imported: their names have no question "
                + "number that counts"
                + NoQuestionFree
                + " 5 - Bleach.txt, 7 - Naruto.txt, 7 Seeds.txt begin with numbers that were not taken for question numbers: too few of the "
                + "files chosen with them begin with a number of their own.",
                new[] { "7 Seeds", "7 - Naruto", "5 - Bleach", "Akira", "Monster", "Lupin", "Trigun" });

            // Two numbers are shared: the lower one is named.
            CheckImport(
                "5 Naruto 2 12.txt begins with a number that was not taken for its question number: it was taken for Question 12 by another "
                + "number in its name, because more than one of the chosen files begins with 3.",
                new[] { "3 Quiz 08", "3 Quiz 09", "6 Quiz 10", "6 Quiz 11", "5 Naruto 2 12" },
                "8=3 Quiz 08", "9=3 Quiz 09", "10=6 Quiz 10", "11=6 Quiz 11", "12=5 Naruto 2 12");

            // Two reasons, two sentences.
            CheckImport(
                "12 - Bleach 04.txt, 12 - Naruto 03.txt begin with numbers that were not taken for their question numbers: they were taken by "
                + "other numbers in their names, because too few of the files chosen with them begin with a number of their own. 7 Seeds 05.txt "
                + "begins with a number that was not taken for its question number: it was taken for Question 5 by another number in its name, "
                + "because another of the chosen files is named for Question 7.",
                new[] { "12 - Naruto 03", "12 - Bleach 04", "7 Seeds 05", "Question 07" },
                "3=12 - Naruto 03", "4=12 - Bleach 04", "5=7 Seeds 05", "7=Question 07");

            // Half of the four others are numbered like the last file.
            CheckImportOntoAFullList(
                string.Empty,
                new[] { "4-01 Naruto", "4-02 Bleach", "Akira 03", "Monster 04", "3-05 Gundam" },
                "1=4-01 Naruto", "2=4-02 Bleach", "3=Akira 03", "4=Monster 04", "5=3-05 Gundam");

            // Only one of the four others is.
            CheckImportOntoAFullList(
                "2-01 Naruto.txt, 3-05 Gundam.txt begin with numbers that were not taken for their question numbers: they were taken by other "
                + "numbers in their names, because too few of the files chosen with them begin with a number of their own.",
                new[] { "2-01 Naruto", "Bleach 02", "Akira 03", "Monster 04", "3-05 Gundam" },
                "1=2-01 Naruto", "2=Bleach 02", "3=Akira 03", "4=Monster 04", "5=3-05 Gundam");

            // Those that are have three numbers.
            CheckImportOntoAFullList(
                "3-05 Gundam.txt begins with a number that was not taken for its question number: it was taken for Question 5 by another "
                + "number in its name, because too few of the files chosen with it begin with a number of their own.",
                new[] { "4-5-01 Naruto", "4-5-02 Bleach", "Akira 03", "Monster 04", "3-05 Gundam" },
                "1=4-5-01 Naruto", "2=4-5-02 Bleach", "3=Akira 03", "4=Monster 04", "5=3-05 Gundam");

            // Its number is that of another file as well.
            CheckImportOntoAFullList(
                "3 Gundam 05.txt begins with a number that was not taken for its question number: it was taken for Question 5 by another "
                + "number in its name, because another of the chosen files is named for Question 3.",
                new[] { "4-01 Naruto", "4-02 Bleach", "3-03 Akira", "Monster 04", "3 Gundam 05" },
                "1=4-01 Naruto", "2=4-02 Bleach", "3=3-03 Akira", "4=Monster 04", "5=3 Gundam 05");
        }

        [Test]
        public static void TheReasonForAnotherNumberIsTrueOfTheBatch()
        {
            CheckImportOntoAFullList(
                "Vol 3 Naruto 99.txt was not imported: its name has no question number that counts"
                + NoQuestionFree
                + " Vol 3 Naruto 99.txt has a number in its name that was not taken for a question number: the files chosen with it are not "
                + "numbered in the same way. Vol 3 Akira 06.txt, Vol 3 Bleach 05.txt were taken by the last numbers in their names, and not by "
                + "the first.",
                new[] { "Vol 3 Naruto 99", "Vol 3 Bleach 05", "Vol 3 Akira 06" },
                "5=Vol 3 Bleach 05", "6=Vol 3 Akira 06");

            CheckImportOntoAFullList(
                "Akira.txt, Bleach 5.txt, Gundam.txt, Lupin.txt, Monster.txt and 2 more were not imported: their names have no question "
                + "number that counts"
                + NoQuestionFree
                + " Bleach 5.txt, Naruto 5.txt have numbers in their names that were not taken for question numbers: the files chosen with them "
                + "are not numbered in the same way.",
                new[] { "Naruto 5", "Bleach 5", "Akira", "Monster", "Trigun", "Lupin", "Gundam" });

            CheckImportOntoAFullList(
                "15 Akira.txt, Bleach.txt, Naruto 15.txt were not imported: their names have no question number that counts"
                + NoQuestionFree
                + " 15 Akira.txt begins with a number that was not taken for a question number: too few of the files chosen with it begin with "
                + "a number of their own. Naruto 15.txt has the same number in its name as another chosen file, 15, so it was not taken for a "
                + "question number.",
                new[] { "Naruto 15", "Bleach", "15 Akira" });

            // Four shared numbers are not spelled out.
            CheckImportOntoAFullList(
                "Akira 3.txt, Berserk.txt, Bleach 2.txt, Gundam 4.txt, Haikyu 5.txt and 5 more were not imported: their names have no "
                + "question number that counts"
                + NoQuestionFree
                + " Akira 3.txt, Bleach 2.txt, Gundam 4.txt, Haikyu 5.txt, Lupin 4.txt and 3 more have numbers in their names that were not "
                + "taken for question numbers: other chosen files have the same numbers.",
                new[] { "Naruto 2", "Bleach 2", "Akira 3", "Monster 3", "Gundam 4", "Lupin 4", "Haikyu 5", "Trigun 5", "Berserk", "Slayers" });

            // The name does not begin with the 5.
            CheckImportOntoAFullList(
                "2026-05-01 05 Naruto.txt, Akira.txt, Bleach.txt, Monster.txt were not imported: their names have no question number that "
                + "counts"
                + NoQuestionFree
                + " 2026-05-01 05 Naruto.txt has a number in its name that was not taken for a question number: too few of the files chosen "
                + "with it carry a number of their own.",
                new[] { "2026-05-01 05 Naruto", "Bleach", "Akira", "Monster" });

            CheckImportOntoAFullList(
                "05 Bleach.txt, 2026-05-01 05 Naruto.txt, Akira.txt, Lupin.txt, Monster.txt and 1 more were not imported: their names have no "
                + "question number that counts"
                + NoQuestionFree
                + " 05 Bleach.txt begins with a number that was not taken for a question number: too few of the files chosen with it begin with "
                + "a number of their own. 2026-05-01 05 Naruto.txt has the same number in its name as another chosen file, 5, so it was not "
                + "taken for a question number.",
                new[] { "2026-05-01 05 Naruto", "05 Bleach", "Akira", "Monster", "Trigun", "Lupin" });

            CheckImport(
                "2026-05-01 3 Naruto 07.txt was taken for Question 7 by one number in its name, and not for Question 3 by another.",
                new[] { "2026-05-01 3 Naruto 07", "Bleach 08", "Akira 09" },
                "7=2026-05-01 3 Naruto 07", "8=Bleach 08", "9=Akira 09");

            // The first number the host sees is the year.
            CheckImportOntoAFullList(
                "Naruto 2026-05-01 Vol 7 - 04.txt was taken for Question 4 by one number in its name, and not for Question 7 by another.",
                new[] { "Naruto 2026-05-01 Vol 7 - 04" },
                "4=Naruto 2026-05-01 Vol 7 - 04");

            CheckImportOntoAFullList(
                "7.5.2026 Vol 7 - 04.txt was taken for Question 4 by one number in its name, and not for Question 7 by another.",
                new[] { "7.5.2026 Vol 7 - 04" },
                "4=7.5.2026 Vol 7 - 04");

            // Two files that were left out were only read.
            CheckImport(
                "3 of the chosen files are named for Question 3: Quiz 3 Naruto 5.txt was used and Quiz 3 Naruto 5 b.txt, Quiz 3 Naruto 5 "
                + "c.txt were left out. Quiz 3 Naruto 5.txt, Quiz 4 Bleach 7.txt were taken by the first numbers in their names, and not by the "
                + "last. Quiz 3 Naruto 5 b.txt, Quiz 3 Naruto 5 c.txt were read by the first numbers in their names, and not by the last.",
                new[] { "Quiz 3 Naruto 5", "Quiz 3 Naruto 5 b", "Quiz 3 Naruto 5 c", "Quiz 4 Bleach 7" },
                "3=Quiz 3 Naruto 5", "4=Quiz 4 Bleach 7");
        }

        [Test]
        public static void AFileWithoutItsNumberBehindTheWordIsSpokenOf()
        {
            CheckImport(
                "Question 5 - 00.txt has no question number that counts in its name and was put at the first free place: Question 1. Question "
                + "5 - 00.txt has a number in its name that was not taken for a question number: several of the chosen files have the same "
                + "number behind \"Question\" or \"Q\". Question 5 - 00.txt carries the number 0, which no question has: the names were not read as "
                + "counting from 0. Question 5 - 14.txt, Question 5 - 15.txt were read by other numbers in their names, and not as Question 5: "
                + "3 of the chosen files have the same number behind \"Question\" or \"Q\".",
                new[] { "Question 5 - 00", "Question 5 - 14", "Question 5 - 15" },
                "1=Question 5 - 00", "14=Question 5 - 14", "15=Question 5 - 15");

            // The shared number is one higher as well.
            CheckImport(
                "The numbers in the file names start at 0, so the numbered files were taken for the question one higher than the number in "
                + "the name. Question 2 - 00.txt, Question 2 - 01.txt, Question 2 - 03.txt were read by other numbers in their names, and not "
                + "as Question 3: 3 of the chosen files have the same number behind \"Question\" or \"Q\".",
                new[] { "Question 2 - 00", "Question 2 - 01", "Question 2 - 03", "Quiz 04" },
                "1=Question 2 - 00", "2=Question 2 - 01", "4=Question 2 - 03", "5=Quiz 04");

            // Every question has its file: there is nothing to ask.
            CheckImport(
                string.Empty,
                new[] { "Question 2 - 01", "Question 2 - 02", "Question 2 - 03", "Quiz 04", "Quiz 05", "Quiz 06", "Quiz 07", "Quiz 08",
                    "Quiz 09", "Quiz 10", "Quiz 11", "Quiz 12", "Quiz 13", "Quiz 14", "Quiz 15" },
                "1=Question 2 - 01", "2=Question 2 - 02", "3=Question 2 - 03", "4=Quiz 04", "5=Quiz 05", "6=Quiz 06", "7=Quiz 07",
                "8=Quiz 08", "9=Quiz 09", "10=Quiz 10", "11=Quiz 11", "12=Quiz 12", "13=Quiz 13", "14=Quiz 14", "15=Quiz 15");

            // Also where one of the questions has its file by the word.
            string[] set = Enumerable.Range(1, 14).Select(i => "Questions 2 - " + i.ToString("00")).Concat(new[] { "Question 15" }).ToArray();
            ImportPlan whole = PlanOf(set);
            CheckSet(whole, set, 1, "'Questions 2 - 01' to '- 14' and 'Question 15'");
            Check.Equal(string.Empty, whole.EarlierNote(), "a set with one file by the word");

            // Of a file that is read again where the list has it nothing is said.
            ImportPlan plan = CheckPlaces(
                new Dictionary<int, string> { { 5, "Question 2 - 01" } }, true,
                new[] { "Question 2 - 01", "Question 2 - 03", "Question 2 - 04" },
                "3=Question 2 - 03", "4=Question 2 - 04", "5=Question 2 - 01");
            Check.Equal(
                "Question 2 - 03.txt, Question 2 - 04.txt were read by other numbers in their names, and not as Question 2: "
                + "3 of the chosen files have the same number behind \"Question\" or \"Q\".",
                plan.EarlierNote(), "one of them read again");
        }

        [Test]
        public static void TheFilesLeftOutOfACompleteSetAreListedInTheOrderTheRemarkSpeaksOfThem()
        {
            // The import page tells from the order of ImportPlan.Skipped which sentence of the remark speaks
            // of a file. The remark gives first the files that gave way, question by question, and then
            // those without a number - not all of them in the order of their names.
            string[] set = SetOf(1, 15, (q, topic) => "Quiz " + q.ToString("00"));
            ImportPlan plan = PlanOf(With(set, "Persona 5", "7 Seeds", "Lupin 3"));
            Check.Equal(
                "Lupin 3.txt, Persona 5.txt, 7 Seeds.txt", string.Join(", ", plan.Skipped.Select(Path.GetFileName)),
                "three titles: by their questions, as the remark names them");

            plan = PlanOf(With(set, "Persona 5", "7 Seeds", "Lupin 3", "Gundam 9"));
            Check.Equal(
                "7 Seeds.txt, Gundam 9.txt, Lupin 3.txt, Persona 5.txt", string.Join(", ", plan.Skipped.Select(Path.GetFileName)),
                "four titles: one sentence, in the order of their names");

            plan = PlanOf(With(set, "Persona 5", "Akira", "7 Seeds", "Bleach"));
            int persona = plan.EarlierNote().IndexOf("Persona 5.txt was left out", StringComparison.Ordinal);
            int seeds = plan.EarlierNote().IndexOf("7 Seeds.txt was left out", StringComparison.Ordinal);
            int plain = plan.EarlierNote().IndexOf("Akira.txt, Bleach.txt were left out", StringComparison.Ordinal);
            Check.True(persona >= 0 && seeds > persona && plain > seeds, "two titles and two files without a number: the remark speaks of the titles first (" + plan.EarlierNote() + ")");
            Check.Equal(
                "Persona 5.txt, 7 Seeds.txt, Akira.txt, Bleach.txt", string.Join(", ", plan.Skipped.Select(Path.GetFileName)),
                "two titles and two files without a number: left out in the order of the remark");
        }

        [Test]
        public static void ACompleteSetNamesTheQuestionsOfUpToThreeTitles()
        {
            string[] set = SetOf(1, 15, (q, topic) => "Quiz " + q.ToString("00"));
            Check.Equal(
                "18 files were chosen but a game has 15 questions. Lupin 3.txt was left out: another of the chosen files is named for Question 3. "
                + "Persona 5.txt was left out: another of the chosen files is named for Question 5. "
                + "7 Seeds.txt was left out: another of the chosen files is named for Question 7.",
                PlanOf(With(set, "Persona 5", "7 Seeds", "Lupin 3")).EarlierNote(), "three titles");
            Check.Equal(
                "19 files were chosen but a game has 15 questions. 7 Seeds.txt, Gundam 9.txt, Lupin 3.txt, Persona 5.txt were left out: "
                + "other chosen files are named for the questions whose numbers they carry.",
                PlanOf(With(set, "Persona 5", "7 Seeds", "Lupin 3", "Gundam 9")).EarlierNote(), "four titles");

            // The only number of the batch is that of the file that was left out.
            string[] titles =
            {
                "Akira", "Baccano", "Berserk", "Bleach", "Clannad", "Digimon", "Gundam", "Haikyu", "Lupin", "Monster", "Naruto", "Noragami", "Pokemon",
                "Slayers", "Trigun", "Zeta 5",
            };
            Check.Equal(
                "16 files were chosen but a game has 15 questions. None of the chosen files has a question number that counts in its name, "
                + "so they were taken in the order of their names. 1 was left out: Zeta 5.txt.",
                PlanOf(titles).EarlierNote(), "a number that was left out");

            // A list that counts from 0, and files that count from 1: the range is that of the files.
            Check.Contains(
                "Question 00.txt was not imported: its name has no question number from 1 to 15" + NoQuestionFree,
                PlanOntoAListFromZero("Question 00", "Question 15").EarlierNote(), "read from 1");
        }

        [Test]
        public static void LongFoldersAndNamesAreShownWholeWhereNothingElseTellsThemApart()
        {
            Func<string[], string> note = paths => QuestionImport.Plan(paths, 15, AnyQuestion).EarlierNote();
            Func<string, string> used = shown => "2 of the chosen files are named for Question 1: " + shown;
            string folder = "Anime Convention 2026 - {0} evening - questions for the main stage";
            string a = string.Format(folder, "Friday"), b = string.Format(folder, "Sunday");
            string first = TextCut.Middle(a + "\\", QuestionImport.ShownNameLength);
            Check.Equal(first, TextCut.Middle(b + "\\", QuestionImport.ShownNameLength), "the short folders look the same");
            Check.Equal(
                used(a + "\\01.txt was used and " + b + "\\01.txt was left out."),
                note(new[] { "C:\\" + a + "\\01.txt", "C:\\" + b + "\\01.txt" }), "the same beginning and end");

            // Folders that differ at the beginning are shortened.
            string c = "Friday evening - questions for the main stage of the convention", d = "Sunday" + c.Substring(6);
            Check.Equal(
                used(TextCut.Middle(c + "\\", QuestionImport.ShownNameLength) + "01.txt was used and "
                    + TextCut.Middle(d + "\\", QuestionImport.ShownNameLength) + "01.txt was left out."),
                note(new[] { "C:\\" + c + "\\01.txt", "C:\\" + d + "\\01.txt" }), "another beginning");

            // The places where these names differ look the same.
            string[] names = new[] { 60, 61, 62 }.Select(k => "01 " + new string('a', k) + "b" + new string('a', 99 - k) + ".txt").ToArray();
            string remark = note(names.Select(n => "C:\\q\\" + n).ToArray());
            foreach (string name in names)
            {
                Check.Contains(name, remark, "the whole name");
            }
        }

        private const string ByNumberOne = " was taken for Question {0} because of the number in its name.";

        private const string ByNumberSeveral = " were each taken for the question whose number is in its name.";

        [Test]
        public static void AFileTakenByABareNumberThatIsNotInFrontIsAlwaysNamed()
        {
            // A title chosen alone: its number is as likely part of the title.
            ImportPlan plan = PlanOntoAFullList("Persona 5");
            Check.Equal("Persona 5.txt", NameIn(plan, 5), "question 5");
            Check.Equal("Persona 5.txt" + string.Format(ByNumberOne, 5), plan.Note, "one title alone: the remark");
            Check.Equal(plan.Note, plan.TakenByNumberNote, "one title alone: the sentence");
            Check.Sequence(new[] { "C:\\q\\Persona 5.txt" }, plan.TakenByNumber, "one title alone: the file");

            // Several files, in the order of their names; beyond five they are counted.
            plan = PlanOntoAFullList("Naruto 07", "Bleach 08", "Final Fantasy 7 05");
            Check.Equal("Bleach 08.txt, Final Fantasy 7 05.txt, Naruto 07.txt" + ByNumberSeveral, plan.Note, "three files: the remark");
            Check.Sequence(
                new[] { "C:\\q\\Bleach 08.txt", "C:\\q\\Final Fantasy 7 05.txt", "C:\\q\\Naruto 07.txt" }, plan.TakenByNumber, "three files");
            plan = PlanOf(Enumerable.Range(1, 15).Select(i => "Anime Quiz " + i.ToString("00")).ToArray());
            Check.Equal(
                "Anime Quiz 01.txt, Anime Quiz 02.txt, Anime Quiz 03.txt, Anime Quiz 04.txt, Anime Quiz 05.txt and 10 more" + ByNumberSeveral,
                plan.TakenByNumberNote, "a whole set: the sentence");
            Check.True(plan.Note.EndsWith(plan.TakenByNumberNote, StringComparison.Ordinal), "a whole set: it stands last in the remark");
            Check.Equal(15, plan.TakenByNumber.Count, "a whole set: every file");

            // It follows what else is said, and names only the file that was used.
            plan = PlanOntoAFullList("Anime Quiz 05", "Persona 5");
            Check.Equal(
                "2 of the chosen files are named for Question 5: Persona 5.txt was used and Anime Quiz 05.txt was left out."
                + " Persona 5.txt" + string.Format(ByNumberOne, 5),
                plan.Note, "a file that was left out is not named");
            Check.Sequence(new[] { "C:\\q\\Persona 5.txt" }, plan.TakenByNumber, "the file that was used");
        }

        [Test]
        public static void AFileIsNotNamedOnceMoreWhereItsNumberIsInFrontOrBehindTheWordOrSpokenOf()
        {
            // A number the name begins with, and one behind the word "Question" or "Q".
            Check.Equal(string.Empty, PlanOf("4 - Final Fantasy 7", "05 - Bleach", "06 - Akira").Note, "numbers in front");
            Check.Equal(string.Empty, PlanOf("Question 3 v2", "4 - Final Fantasy 7", "05 - Bleach").Note, "the word and numbers in front");
            ImportPlan plan = PlanOf("Question 05", "Persona 5", "Q6 - Area 88");
            Check.Equal(0, plan.TakenByNumber.Count, "a title that gave way to a file with the word");
            Check.Equal(string.Empty, plan.TakenByNumberNote, "... and no sentence");

            // Beside a file numbered in front, the title is named and the other file is not.
            plan = PlanOf("4 - Final Fantasy 7", "Persona 5");
            Check.Equal(
                "4 - Final Fantasy 7.txt" + string.Format(ByItsStartOne, 4, 7) + " Persona 5.txt" + string.Format(ByNumberOne, 5),
                plan.Note, "a title beside a file numbered in front");

            // A sentence that says by which number a file went is enough for that file.
            plan = PlanOntoAFullList("Final Fantasy 7 05");
            Check.Equal("Final Fantasy 7 05.txt" + string.Format(ByLastOne, 5, 7), plan.Note, "one file with two numbers");
            Check.Equal(0, plan.TakenByNumber.Count, "one file with two numbers: not named once more");
            plan = PlanOntoAFullList("Naruto 07", "Final Fantasy 7 05");
            Check.Equal(
                "Final Fantasy 7 05.txt" + string.Format(ByLastOne, 5, 7) + " Naruto 07.txt" + string.Format(ByNumberOne, 7),
                plan.Note, "the file beside it is named");

            // Names that count from 0 have their own sentence.
            plan = PlanOf("Naruto 00", "Bleach 01", "15 - Akira 02");
            Check.Equal(StartAtZero, plan.Note, "names that count from 0");
            Check.Equal(0, plan.TakenByNumber.Count, "names that count from 0: no file");

            // A file that is read again where the list has it did not go by its name.
            bool[] full = Enumerable.Repeat(true, 15).ToArray();
            string[] listed = Enumerable.Range(1, 15).Select(i => "C:\\old\\File " + (char)('a' + i) + ".txt").ToArray();
            listed[2] = "C:\\q\\Persona 5.txt";
            plan = QuestionImport.Plan(new[] { "C:\\q\\Persona 5.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Persona 5.txt", NameIn(plan, 3), "read again in its row");
            Check.Equal(string.Empty, plan.TakenByNumberNote, "read again in its row: no sentence");
            listed[2] = "C:\\q\\4 - Final Fantasy 7.txt";
            plan = QuestionImport.Plan(
                new[] { "C:\\q\\4 - Final Fantasy 7.txt", "C:\\q\\Persona 5.txt", "C:\\q\\Akira 9.txt" }, 15, AnyQuestion, full, listed);
            Check.Equal("Akira 9.txt, Persona 5.txt" + ByNumberSeveral, plan.Note, "the new files beside a file that stays where it is");
        }

        [Test]
        public static void TheSameQuestionInTwoFilesIsTheSameForTheAudience()
        {
            Func<string, Question> read = text => QuestionFile.Parse(text, "x.txt").Question;
            const string choices = "Studio Ghibli\nToei Animation\nMadhouse\nKyoto Animation\n";
            Question first = read("Studios\nWhich studio made\n\"Spirited Away\"?\n\n" + choices + "A");
            Check.True(QuestionFile.SameForTheAudience(first, first), "a question and itself");

            // The topic, the correct answer and the file do not matter; nor do capitals and blanks,
            // nor where the lines of the question are broken.
            Check.True(
                QuestionFile.SameForTheAudience(first, QuestionFile.Parse("Films\nWhich studio made\n\"Spirited Away\"?\n\n" + choices + "B", "y.txt").Question),
                "another topic, answer and file");
            Check.True(
                QuestionFile.SameForTheAudience(
                    first, read("Studios\n  WHICH  studio   made\n\"spirited away\"?\n\nstudio  ghibli\nTOEI Animation\n Madhouse \nKyoto Animation\nA")),
                "other capitals and blanks");
            Check.True(
                QuestionFile.SameForTheAudience(first, read("Studios\nWhich studio\nmade\n\"Spirited Away\"?\n" + choices + "A")),
                "the question broken into other lines");

            // The same four choices in another order are still the same question.
            Check.True(
                QuestionFile.SameForTheAudience(
                    first, read("Studios\nWhich studio made\n\"Spirited Away\"?\n\nMadhouse\nStudio Ghibli\nKyoto Animation\nToei Animation\nStudio Ghibli")),
                "the choices in another order");

            // Another question, or another choice, is another question.
            Check.False(
                QuestionFile.SameForTheAudience(first, read("Studios\nWhich studio made\n\"Akira\"?\n\n" + choices + "A")), "another question text");
            Check.False(
                QuestionFile.SameForTheAudience(
                    first, read("Studios\nWhich studio made\n\"Spirited Away\"?\n\nStudio Ghibli\nToei Animation\nMadhouse\nGainax\nA")),
                "another choice");
            Check.False(
                QuestionFile.SameForTheAudience(
                    first, read("Studios\nWhich studio made\n\"Spirited Away\"?\n\nStudio Ghibli\nStudio Ghibli\nMadhouse\nKyoto Animation\nA")),
                "one choice twice is not the same four");
            Check.False(QuestionFile.SameForTheAudience(first, null), "no second question");
            Check.False(QuestionFile.SameForTheAudience(null, first), "no first question");
            Check.False(QuestionFile.SameForTheAudience(null, null), "no question at all");
        }
    }
}
