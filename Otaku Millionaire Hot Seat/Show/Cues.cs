using Otaku_Millionaire_Hot_Seat.Audio;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Show
{
    /// <summary>
    /// Chooses the sound for each moment of a question. Questions 1 to 5 share one looping piece of music;
    /// from Question 6 on every question has its own clock music, final answer music and result stings.
    /// </summary>
    public static class Cues
    {
        /// <summary>The value whose win has its own sting in place of the question's usual one.</summary>
        public const int TenThousandYen = 10000;

        /// <summary>From this value on Question 15 uses the million yen music.</summary>
        public const int OneMillionYen = 1000000;

        /// <summary>True when the final question is played for ¥1,000,000 or more.</summary>
        public static bool IsMillionYenQuestion(int questionNumber, int questionValue)
        {
            return questionNumber == GameEngine.QuestionCount && questionValue >= OneMillionYen;
        }

        /// <summary>
        /// The music under the running clock of Questions 6 to 15. The full-length piece is used when the
        /// clock starts at the question's full time; after a lifeline the clock restarts at 30 or 15 seconds
        /// and the shorter version of the same piece is used.
        /// </summary>
        public static string ClockMusic(int questionNumber, bool millionYen, int clockSeconds)
        {
            string name;
            if (questionNumber <= SoundNames.LastNumberedQuestion)
            {
                name = SoundNames.QuestionBed(questionNumber);
            }
            else
            {
                name = millionYen ? SoundNames.MillionYenQuestion : SoundNames.Questions14And15;
            }

            if (clockSeconds >= GameEngine.TimeLimitForQuestion(questionNumber))
            {
                return name;
            }

            return name + (clockSeconds > GameEngine.ClockMarkSeconds
                ? SoundNames.ThirtySecondSuffix
                : SoundNames.FifteenSecondSuffix);
        }

        /// <summary>The music that plays once a final answer is locked in on Questions 6 to 15.</summary>
        public static string FinalAnswer(int questionNumber, bool millionYen)
        {
            if (questionNumber <= SoundNames.LastNumberedQuestion)
            {
                return SoundNames.QuestionFinal(questionNumber);
            }

            return millionYen ? SoundNames.MillionYenFinalAnswer : SoundNames.Questions14And15FinalAnswer;
        }

        /// <summary>
        /// The sting for a correct answer. Winning ¥1,000 (the safe haven) and winning ¥10,000 have stings of
        /// their own whichever question they fall on; Question 10's own sting is that ¥10,000 sting, so a
        /// Question 10 worth less uses Question 9's.
        /// </summary>
        public static string Correct(int questionNumber, int valueWon, bool millionYen)
        {
            if (questionNumber == GameEngine.QuestionCount)
            {
                return millionYen ? SoundNames.MillionYenWin : SoundNames.RegularWin;
            }

            if (valueWon == MoneyTree.SafeHavenPrize)
            {
                return SoundNames.OneThousandYenWon;
            }

            if (questionNumber < SoundNames.FirstNumberedQuestion)
            {
                return SoundNames.Level1Correct;
            }

            if (valueWon == TenThousandYen)
            {
                return SoundNames.QuestionCorrect(10);
            }

            if (questionNumber == 10)
            {
                return SoundNames.QuestionCorrect(9);
            }

            return questionNumber <= SoundNames.LastNumberedQuestion
                ? SoundNames.QuestionCorrect(questionNumber)
                : SoundNames.Question14Correct;
        }

        /// <summary>The sting for a wrong answer or a time-out.</summary>
        public static string Wrong(int questionNumber, bool millionYen)
        {
            if (questionNumber < SoundNames.FirstNumberedQuestion)
            {
                return SoundNames.Level1Wrong;
            }

            if (questionNumber <= SoundNames.LastNumberedQuestion)
            {
                return SoundNames.QuestionWrong(questionNumber);
            }

            return millionYen ? SoundNames.MillionYenWrong : SoundNames.Questions14And15Wrong;
        }
    }
}
