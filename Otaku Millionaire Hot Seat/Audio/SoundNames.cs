using System.Collections.Generic;

namespace Otaku_Millionaire_Hot_Seat.Audio
{
    /// <summary>
    /// The names of the show's sounds. Each name is the file name (without ".wav") of a file in the
    /// project's Resources folder, spelled exactly as the file is.
    /// </summary>
    public static class SoundNames
    {
        // Opening and introductions
        public const string OpeningTheme = "OpeningTheme";
        public const string ContestantIntro = "contestentIntro";
        public const string NextPlayerIn = "Next Player In";
        public const string StartGame = "StartGame";

        // Level 1 (Questions 1 to 5)
        public const string Level1QuestionMusic = "Level1QuestionMusic";
        public const string Level1Correct = "Level1Correct";
        public const string Level1Wrong = "Level1Wrong";
        public const string OneThousandYenWon = "OneThousandYenWon";

        // Between questions and levels
        public const string QuestionTransitionMusic = "QuestionTransitionMusic";
        public const string LevelTransitionMusic = "LevelTransitionMusic";
        public const string FirstAndThirdAdBreaksStart = "FirstandThirdAdBreaksStart";
        public const string FirstAdBreakEnd = "FirstAdBreakEnd";
        public const string SecondAdBreaksStart = "SecondAdBreaksStart";
        public const string SecondAdBreakEnd = "SecondAdBreakEnd";
        public const string ThreeBeeps = "Three Beeps";
        public const string BattleRoyaleIntro = "Battle Royle Intro";
        public const string FinalAndSecondChanceIntro = "FinalAndSecondChanceIntro";
        public const string SecondChanceRules = "SecondChanceRules";

        // Lifelines
        public const string AskAFriend = "AskAFriend";
        public const string AskLifelineSurvey = "AskLifelineSurvay";
        public const string AskLifelineResults = "AskLifelineResults";
        public const string DoubleDipFirstGuess = "DoubleDipLifelineFirstGuess";
        public const string DoubleDipFinalAnswer = "DoubleDipFinalAnswer";
        public const string DoubleDipSecondChance = "DoubleDipSecondChance";

        // Questions 14 and 15
        public const string Questions14And15 = "Questions14and15";
        public const string Questions14And15FinalAnswer = "Questions14and15FinalAnswer";
        public const string Questions14And15Wrong = "Questions14and15Wrong";
        public const string Question14Correct = "Question14Correct";

        // Question 15 when it is played for ¥1,000,000 or more
        public const string MillionYenQuestion = "Question15MillionYenQuestion";
        public const string MillionYenFinalAnswer = "Question15MillionYenFinalAnswer";
        public const string MillionYenWin = "MilllionYenWin";
        public const string MillionYenWrong = "MillionYenWrong";

        // Endings
        public const string RegularWin = "RegularWin";
        public const string EndOfGame = "End of Game";
        public const string RegularEndingTheme = "Regular Ending Theme";

        /// <summary>Suffix of the version of a clock bed that lasts 30 seconds.</summary>
        public const string ThirtySecondSuffix = ".30";

        /// <summary>Suffix of the version of a clock bed that lasts 15 seconds.</summary>
        public const string FifteenSecondSuffix = ".15";

        /// <summary>First and last question that has its own set of sounds ("Question6" to "Question13").</summary>
        public const int FirstNumberedQuestion = 6;
        public const int LastNumberedQuestion = 13;

        /// <summary>Clock bed of Questions 6 to 13, for example "Question6".</summary>
        public static string QuestionBed(int questionNumber)
        {
            return "Question" + questionNumber;
        }

        /// <summary>Final answer bed of Questions 6 to 13, for example "Question6Final".</summary>
        public static string QuestionFinal(int questionNumber)
        {
            return "Question" + questionNumber + "Final";
        }

        /// <summary>Correct answer sting of Questions 6 to 13, for example "Question6Correct".</summary>
        public static string QuestionCorrect(int questionNumber)
        {
            return "Question" + questionNumber + "Correct";
        }

        /// <summary>Wrong answer sting of Questions 6 to 13, for example "Question6Wrong".</summary>
        public static string QuestionWrong(int questionNumber)
        {
            return "Question" + questionNumber + "Wrong";
        }

        /// <summary>Every sound the show can call for.</summary>
        public static IEnumerable<string> All
        {
            get
            {
                yield return OpeningTheme;
                yield return ContestantIntro;
                yield return NextPlayerIn;
                yield return StartGame;
                yield return Level1QuestionMusic;
                yield return Level1Correct;
                yield return Level1Wrong;
                yield return OneThousandYenWon;
                yield return QuestionTransitionMusic;
                yield return LevelTransitionMusic;
                yield return FirstAndThirdAdBreaksStart;
                yield return FirstAdBreakEnd;
                yield return SecondAdBreaksStart;
                yield return SecondAdBreakEnd;
                yield return ThreeBeeps;
                yield return BattleRoyaleIntro;
                yield return FinalAndSecondChanceIntro;
                yield return SecondChanceRules;
                yield return AskAFriend;
                yield return AskLifelineSurvey;
                yield return AskLifelineResults;
                yield return DoubleDipFirstGuess;
                yield return DoubleDipFinalAnswer;
                yield return DoubleDipSecondChance;

                for (int q = FirstNumberedQuestion; q <= LastNumberedQuestion; q++)
                {
                    yield return QuestionBed(q);
                    if (q >= 11)
                    {
                        yield return QuestionBed(q) + ThirtySecondSuffix;
                    }

                    yield return QuestionBed(q) + FifteenSecondSuffix;
                    yield return QuestionFinal(q);
                    yield return QuestionCorrect(q);
                    yield return QuestionWrong(q);
                }

                yield return Questions14And15;
                yield return Questions14And15 + ThirtySecondSuffix;
                yield return Questions14And15 + FifteenSecondSuffix;
                yield return Questions14And15FinalAnswer;
                yield return Questions14And15Wrong;
                yield return Question14Correct;
                yield return MillionYenQuestion;
                yield return MillionYenQuestion + ThirtySecondSuffix;
                yield return MillionYenQuestion + FifteenSecondSuffix;
                yield return MillionYenFinalAnswer;
                yield return MillionYenWin;
                yield return MillionYenWrong;
                yield return RegularWin;
                yield return EndOfGame;
                yield return RegularEndingTheme;
            }
        }
    }
}
