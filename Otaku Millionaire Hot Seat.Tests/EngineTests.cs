using System;
using System.Collections.Generic;
using System.Linq;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Tests
{
    /// <summary>Drives a <see cref="GameEngine"/> with a hand-cranked clock.</summary>
    internal sealed class Harness
    {
        public TimeSpan Now = TimeSpan.Zero;
        public int NextRandom;
        public readonly GameEngine Engine;

        public Harness()
        {
            Engine = new GameEngine(MakeQuestions(), null, () => Now, count => NextRandom % count);
        }

        public static List<Question> MakeQuestions()
        {
            var list = new List<Question>();
            for (int i = 1; i <= GameEngine.QuestionCount; i++)
            {
                list.Add(new Question(
                    "Topic " + i,
                    new[] { "Question " + i + " line 1", "line 2", string.Empty },
                    new[] { "A" + i, "B" + i, "C" + i, "D" + i },
                    (AnswerChoice)(i % 4),
                    "Q" + i + ".txt"));
            }

            return list;
        }

        public AnswerChoice Right
        {
            get { return Engine.CurrentQuestion.Correct; }
        }

        public AnswerChoice Wrong
        {
            get { return (AnswerChoice)(((int)Right + 1) % 4); }
        }

        public AnswerChoice OtherWrong
        {
            get { return (AnswerChoice)(((int)Right + 2) % 4); }
        }

        public void Advance(double seconds)
        {
            Now += TimeSpan.FromSeconds(seconds);
        }

        /// <summary>Shows the question and the choices, which starts the clock.</summary>
        public void Open()
        {
            Check.True(Engine.ShowQuestion(), "ShowQuestion on question " + Engine.QuestionNumber);
            Check.True(Engine.ShowChoices(), "ShowChoices on question " + Engine.QuestionNumber);
        }

        public void LockRevealContinue(AnswerChoice choice)
        {
            Check.True(Engine.LockAnswer(choice), "LockAnswer on question " + Engine.QuestionNumber);
            Check.True(Engine.Reveal(), "Reveal on question " + Engine.QuestionNumber);
            Check.True(Engine.Continue(), "Continue on question " + Engine.QuestionNumber);
        }

        public void AnswerCorrectly()
        {
            Open();
            LockRevealContinue(Right);
        }

        public void AnswerWrongly()
        {
            Open();
            LockRevealContinue(Wrong);
        }

        public void AnswerCorrectly(int times)
        {
            for (int i = 0; i < times; i++)
            {
                AnswerCorrectly();
            }
        }

        public void AnswerWrongly(int times)
        {
            for (int i = 0; i < times; i++)
            {
                AnswerWrongly();
            }
        }
    }

    public static class EngineTests
    {
        private static readonly Lifeline[] AllLifelines =
        {
            Lifeline.Pass, Lifeline.AskAFriend, Lifeline.TrustTheComputer, Lifeline.DoubleDip, Lifeline.AskTheAudience
        };

        // ------------------------------------------------------------ fixed facts

        [Test]
        public static void MoneyTreeValuesAndFormat()
        {
            int[] expected = { 100, 200, 300, 500, 1000, 1500, 2500, 4000, 6000, 10000, 20000, 50000, 100000, 250000, 1000000 };
            for (int level = 1; level <= 15; level++)
            {
                Check.Equal(expected[level - 1], MoneyTree.ValueOf(level), "value of level " + level);
            }

            Check.Equal("¥100", MoneyTree.Format(100), "format 100");
            Check.Equal("¥1,000", MoneyTree.Format(1000), "format 1000");
            Check.Equal("¥1,000,000", MoneyTree.FormatLevel(15), "format level 15");
            Check.Equal("¥2,000,000", MoneyTree.Format(2000000), "format 2000000");
            Check.Equal("¥0", MoneyTree.Format(0), "format 0");
            Check.Throws<ArgumentOutOfRangeException>(() => MoneyTree.ValueOf(0), "level 0");
            Check.Throws<ArgumentOutOfRangeException>(() => MoneyTree.ValueOf(16), "level 16");
        }

        [Test]
        public static void TimeLimitsFollowTheQuestionNumber()
        {
            for (int q = 1; q <= 15; q++)
            {
                int expectedLevel = q <= 5 ? 1 : q <= 10 ? 2 : q <= 14 ? 3 : 4;
                int expectedTime = q <= 5 ? 15 : q <= 10 ? 30 : 45;
                Check.Equal(expectedLevel, GameEngine.LevelOfQuestion(q), "level of question " + q);
                Check.Equal(expectedTime, GameEngine.TimeLimitForQuestion(q), "time limit of question " + q);
            }
        }

        [Test]
        public static void TimeLimitDoesNotDependOnTheValue()
        {
            // Five knockouts on Questions 1-5: Question 6 is only worth ¥100 but still gets 30 seconds.
            var h = new Harness();
            h.AnswerWrongly(5);
            Check.Equal(6, h.Engine.QuestionNumber, "question number");
            Check.Equal(100, h.Engine.QuestionValue, "question value");
            Check.Equal(30, h.Engine.TimeLimitSeconds, "time limit");
            h.Open();
            Check.Equal(300, h.Engine.Clock.RemainingTenths, "clock at start");
        }

        [Test]
        public static void ClockRoundsUpToTheNextFifteenSecondMark()
        {
            Check.Equal(45, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(34), 45), "34 of 45");
            Check.Equal(30, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(24), 45), "24 of 45");
            Check.Equal(15, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(14.9), 45), "14.9 of 45");
            Check.Equal(45, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(30), 45), "30 of 45");
            Check.Equal(30, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(29.9), 45), "29.9 of 45");
            Check.Equal(30, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(15), 45), "15 of 45");
            Check.Equal(15, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(0.1), 45), "0.1 of 45");
            Check.Equal(45, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(45), 45), "45 of 45");
            Check.Equal(30, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(24), 30), "24 of 30");
            Check.Equal(30, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(15), 30), "15 of 30");
            Check.Equal(15, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(14.9), 30), "14.9 of 30");
            Check.Equal(30, GameEngine.RoundUpToClockMark(TimeSpan.FromSeconds(30), 30), "30 of 30");
            Check.Equal(15, GameEngine.RoundUpToClockMark(TimeSpan.Zero, 30), "0 of 30");
        }

        [Test]
        public static void AClockThatWaitsRestartsAtTheMarkAtOrAboveItsTime()
        {
            // In tenths of a second, as the screens show the clock.
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(150, 30), "15.0 of 30 stays 15");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(149, 30), "14.9 of 30");
            Check.Equal(30, GameEngine.ClockMarkAtOrAbove(151, 30), "15.1 of 30");
            Check.Equal(30, GameEngine.ClockMarkAtOrAbove(175, 30), "17.5 of 30");
            Check.Equal(30, GameEngine.ClockMarkAtOrAbove(300, 30), "30.0 of 30");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(150, 45), "15.0 of 45 stays 15");
            Check.Equal(30, GameEngine.ClockMarkAtOrAbove(300, 45), "30.0 of 45 stays 30");
            Check.Equal(45, GameEngine.ClockMarkAtOrAbove(301, 45), "30.1 of 45");
            Check.Equal(45, GameEngine.ClockMarkAtOrAbove(450, 45), "45.0 of 45");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(1, 45), "0.1 of 45");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(0, 45), "never less than 15");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(-5, 45), "nor for a time that cannot be");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(150, 15), "15.0 of 15");
            Check.Equal(15, GameEngine.ClockMarkAtOrAbove(900, 15), "never more than the question's time");
        }

        [Test]
        public static void AudiencePercentagesAddUpToOneHundred()
        {
            Check.Sequence(new[] { 10, 20, 30, 40 }, GameEngine.ToPercentages(new[] { 1, 2, 3, 4 }), "1,2,3,4");
            Check.Sequence(new[] { 34, 33, 33, 0 }, GameEngine.ToPercentages(new[] { 1, 1, 1, 0 }), "1,1,1,0");
            Check.Sequence(new[] { 0, 0, 0, 0 }, GameEngine.ToPercentages(new[] { 0, 0, 0, 0 }), "no votes");
            Check.Sequence(new[] { 100, 0, 0, 0 }, GameEngine.ToPercentages(new[] { 3, 0, 0, 0 }), "3,0,0,0");
            Check.Sequence(new[] { 25, 25, 25, 25 }, GameEngine.ToPercentages(new[] { 7, 7, 7, 7 }), "7,7,7,7");
            Check.Sequence(new[] { 67, 33, 0, 0 }, GameEngine.ToPercentages(new[] { 2, 1, 0, 0 }), "2,1,0,0");
            Check.Sequence(new[] { 0, 0, 1, 99 }, GameEngine.ToPercentages(new[] { 0, 0, 1, 199 }), "0,0,1,199");

            var random = new Random(12345);
            for (int i = 0; i < 2000; i++)
            {
                var votes = new[] { random.Next(0, 300), random.Next(0, 300), random.Next(0, 300), random.Next(0, 300) };
                int[] percentages = GameEngine.ToPercentages(votes);
                int total = votes.Sum();
                if (total == 0)
                {
                    continue;
                }

                Check.Equal(100, percentages.Sum(), "sum for " + string.Join(",", votes));
                for (int c = 0; c < 4; c++)
                {
                    double exact = votes[c] * 100.0 / total;
                    Check.True(Math.Abs(percentages[c] - exact) < 1.0, "percentage within one point for " + string.Join(",", votes));
                }
            }
        }

        // ------------------------------------------------------------ the ladder and the prizes

        [Test]
        public static void PerfectGameWinsOneMillion()
        {
            var h = new Harness();
            for (int q = 1; q <= 15; q++)
            {
                Check.Equal(q, h.Engine.QuestionNumber, "question number");
                Check.Equal(q, h.Engine.QuestionLevel, "question level");
                Check.Equal(MoneyTree.ValueOf(q), h.Engine.QuestionValue, "question value");
                Check.Equal(1000000, h.Engine.TopPrize, "top prize");
                Check.Equal(1, h.Engine.HotSeat.Seat, "hot seat");
                h.AnswerCorrectly();
            }

            Check.Equal(QuestionStage.GameOver, h.Engine.Stage, "stage");
            Check.Equal(GameEndReason.FinalQuestionCorrect, h.Engine.Result.Reason, "reason");
            Check.Equal(1000000, h.Engine.Result.Prize, "prize");
            Check.Equal(1, h.Engine.Result.Player.Seat, "winner");
            Check.Equal(0, h.Engine.Eliminations, "eliminations");
            Check.Equal(15, h.Engine.CorrectAnswers, "correct answers");
        }

        [Test]
        public static void EachKnockoutRemovesTheTopValue()
        {
            var h = new Harness();
            int[] tops = { 1000000, 250000, 100000, 50000, 20000, 10000 };
            for (int knockouts = 0; knockouts < 6; knockouts++)
            {
                Check.Equal(tops[knockouts], h.Engine.TopPrize, "top prize after " + knockouts + " knockouts");
                Check.Equal(6 - knockouts, h.Engine.PlayersRemaining, "players remaining");
                Check.Equal(knockouts + 1, h.Engine.HotSeat.Seat, "hot seat");
                if (knockouts < 5)
                {
                    h.AnswerWrongly();
                    Check.True(h.Engine.NewPlayerThisQuestion, "new player flag after a knockout");
                }
            }
        }

        [Test]
        public static void TheLadderOnlyAdvancesOnCorrectAnswers()
        {
            var h = new Harness();
            h.AnswerWrongly();
            Check.Equal(2, h.Engine.QuestionNumber, "question number");
            Check.Equal(1, h.Engine.QuestionLevel, "question 2 is still played for level 1");
            Check.Equal(100, h.Engine.QuestionValue, "question 2 value");
            h.AnswerCorrectly();
            Check.False(h.Engine.NewPlayerThisQuestion, "no new player after a correct answer");
            Check.Equal(2, h.Engine.QuestionLevel, "question 3 level");
            Check.Equal(200, h.Engine.QuestionValue, "question 3 value");
            Check.Equal(2, h.Engine.HotSeat.Seat, "player 2 stays in the hot seat");
        }

        [Test]
        public static void QuestionFifteenIsWorthTheTopOfWhatIsLeft()
        {
            int[] expected = { 1000000, 250000, 100000, 50000, 20000, 10000 };
            for (int knockouts = 0; knockouts <= 5; knockouts++)
            {
                var h = new Harness();
                h.AnswerWrongly(knockouts);
                h.AnswerCorrectly(14 - knockouts);
                Check.Equal(15, h.Engine.QuestionNumber, "question number");
                Check.Equal(15 - knockouts, h.Engine.QuestionLevel, "question level with " + knockouts + " knockouts");
                Check.Equal(expected[knockouts], h.Engine.QuestionValue, "question 15 value with " + knockouts + " knockouts");
                Check.Equal(expected[knockouts], h.Engine.TopPrize, "top prize");
                h.AnswerCorrectly();
                Check.Equal(GameEndReason.FinalQuestionCorrect, h.Engine.Result.Reason, "reason");
                Check.Equal(expected[knockouts], h.Engine.Result.Prize, "prize with " + knockouts + " knockouts");
                Check.Equal(knockouts + 1, h.Engine.Result.Player.Seat, "winner");
            }
        }

        [Test]
        public static void LastPlayerOutBeforeTheSafeHavenWinsNothing()
        {
            var h = new Harness();
            h.AnswerWrongly(6);
            Check.Equal(QuestionStage.GameOver, h.Engine.Stage, "stage");
            Check.Equal(GameEndReason.LastPlayerEliminated, h.Engine.Result.Reason, "reason");
            Check.Equal(0, h.Engine.Result.Prize, "prize");
            Check.Equal(6, h.Engine.Result.Player.Seat, "last player");
            Check.Equal(0, h.Engine.PlayersRemaining, "players remaining");
            Check.True(h.Engine.HotSeat == null, "nobody in the hot seat");

            var four = new Harness();
            four.AnswerCorrectly(4);
            four.AnswerWrongly(6);
            Check.Equal(0, four.Engine.Result.Prize, "four correct answers is one short of the safe haven");
        }

        [Test]
        public static void LastPlayerOutAfterTheSafeHavenWinsOneThousand()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            Check.True(h.Engine.SafeHavenReached, "safe haven reached after five correct answers");
            Check.Equal(0, h.Engine.CorrectAnswersToSafeHaven, "answers to safe haven");
            h.AnswerWrongly(6);
            Check.Equal(GameEndReason.LastPlayerEliminated, h.Engine.Result.Reason, "reason");
            Check.Equal(1000, h.Engine.Result.Prize, "prize");
            Check.Equal(11, h.Engine.QuestionNumber, "ended on question 11");
        }

        [Test]
        public static void MissingTheFinalQuestionPaysOneThousand()
        {
            var h = new Harness();
            h.AnswerCorrectly(14);
            h.AnswerWrongly();
            Check.Equal(GameEndReason.FinalQuestionMissed, h.Engine.Result.Reason, "reason");
            Check.Equal(1000, h.Engine.Result.Prize, "prize");
            Check.Equal(1, h.Engine.Result.Player.Seat, "player");
            Check.Equal(5, h.Engine.PlayersRemaining, "five players were still in the game");

            var timedOut = new Harness();
            timedOut.AnswerCorrectly(14);
            timedOut.Open();
            timedOut.Advance(45);
            Check.True(timedOut.Engine.Tick(), "clock expires");
            Check.Equal(QuestionStage.TimeUp, timedOut.Engine.Stage, "stage");
            Check.True(timedOut.Engine.Reveal(), "reveal");
            Check.Equal(QuestionOutcome.TimedOut, timedOut.Engine.Outcome, "outcome");
            Check.True(timedOut.Engine.Continue(), "continue");
            Check.Equal(1000, timedOut.Engine.Result.Prize, "prize after running out of time on question 15");
        }

        // ------------------------------------------------------------ pass

        [Test]
        public static void PassHandsTheQuestionToTheNextPlayerWhoMustAnswer()
        {
            var h = new Harness();
            h.Open();
            Check.True(h.Engine.CanUse(Lifeline.Pass), "pass available on question 1");
            h.Advance(5);
            Check.True(h.Engine.UsePass(), "use pass");
            Check.Equal(QuestionStage.PassHandover, h.Engine.Stage, "stage");
            Check.Equal(2, h.Engine.HotSeat.Seat, "next player takes the hot seat");
            Check.True(h.Engine.ForcedToAnswer, "forced to answer");
            Check.Equal(1, h.Engine.PassedBy.Seat, "passed by");
            Check.False(h.Engine.Contestants[0].HasPass, "player 1 spent the pass");
            Check.Sequence(new[] { 2, 3, 4, 5, 6, 1 }, h.Engine.Line.Select(c => c.Seat), "line order");
            Check.False(h.Engine.Clock.IsRunning, "clock stopped");
            Check.Equal(150, h.Engine.Clock.RemainingTenths, "clock reset to the full time");
            Check.False(h.Engine.IsUsableThisQuestion(Lifeline.Pass), "passed question cannot be passed again");
            Check.Equal(1, h.Engine.QuestionNumber, "still question 1");
            Check.Equal(6, h.Engine.PlayersRemaining, "nobody was knocked out");

            Check.True(h.Engine.ResumeClock(), "resume");
            Check.Equal(QuestionStage.ClockRunning, h.Engine.Stage, "stage after resume");
            Check.True(h.Engine.Clock.IsRunning, "clock running");
            Check.False(h.Engine.CanUse(Lifeline.Pass), "forced player cannot pass");
            h.LockRevealContinue(h.Right);

            Check.Equal(2, h.Engine.QuestionNumber, "question 2");
            Check.Equal(2, h.Engine.HotSeat.Seat, "player 2 stays");
            Check.False(h.Engine.ForcedToAnswer, "not forced on the next question");
            h.Open();
            Check.True(h.Engine.CanUse(Lifeline.Pass), "player 2 still holds their own pass");
        }

        [Test]
        public static void APlayerWhoWasPassedTheQuestionCannotDoubleDip()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            Check.Equal(6, h.Engine.QuestionNumber, "question 6");
            h.Open();
            Check.True(h.Engine.CanUse(Lifeline.DoubleDip), "double dip open before the pass");
            Check.True(h.Engine.UsePass(), "use pass");
            Check.True(h.Engine.ResumeClock(), "resume");

            Check.False(h.Engine.CanUse(Lifeline.DoubleDip), "no double dip on a passed question");
            Check.False(h.Engine.IsTeamLifelineUsed(Lifeline.DoubleDip), "double dip is not spent by that");
            Check.True(h.Engine.CanUse(Lifeline.AskAFriend), "ask a friend stays open");
            Check.True(h.Engine.CanUse(Lifeline.TrustTheComputer), "trust the computer stays open");
            Check.False(h.Engine.UseDoubleDip(), "double dip refused");
            h.LockRevealContinue(h.Right);

            h.Open();
            Check.True(h.Engine.CanUse(Lifeline.DoubleDip), "double dip is back on the next question");
        }

        [Test]
        public static void AmountAtRiskFollowsTheOriginalGame()
        {
            var h = new Harness();
            int[] expected = { 750000, 150000, 50000, 30000, 10000 };
            for (int out_ = 0; out_ < 5; out_++)
            {
                Check.Equal(expected[out_], h.Engine.AmountAtRisk, "at risk with " + (6 - out_) + " players");
                h.AnswerWrongly();
            }

            // One player left, no safe haven yet: the whole ¥10,000 is at risk.
            Check.Equal(1, h.Engine.PlayersRemaining, "one player left");
            Check.Equal(10000, h.Engine.AmountAtRisk, "last player before the safe haven");
            h.AnswerCorrectly(5);
            Check.True(h.Engine.SafeHavenReached, "safe haven reached");
            Check.Equal(9000, h.Engine.AmountAtRisk, "last player after the safe haven");

            var perfect = new Harness();
            perfect.AnswerCorrectly(14);
            Check.Equal(999000, perfect.Engine.AmountAtRisk, "question 15 for the million");
            Check.True(perfect.Engine.TakeSecondChance(), "second chance");
            Check.Equal(1999000, perfect.Engine.AmountAtRisk, "question 15 for two million");

            var two = new Harness();
            two.AnswerWrongly(4);
            two.AnswerCorrectly(10);
            Check.Equal(15, two.Engine.QuestionNumber, "question 15");
            Check.Equal(19000, two.Engine.AmountAtRisk, "question 15 for twenty thousand");
        }

        [Test]
        public static void TheEngineRemembersHowEveryQuestionEnded()
        {
            var h = new Harness();
            Check.Equal(QuestionOutcome.None, h.Engine.OutcomeOf(1), "nothing revealed yet");
            Check.Equal(1, h.Engine.LevelPlayedFor(1), "question 1 is played for level 1");
            Check.Equal(0, h.Engine.LevelPlayedFor(2), "question 2 not reached");

            h.AnswerCorrectly();
            h.AnswerWrongly();
            h.Open();
            h.Advance(16);
            h.Engine.Tick();
            Check.True(h.Engine.UsePass(), "forced pass on question 3");
            Check.True(h.Engine.ResumeClock(), "resume");
            h.Advance(16);
            h.Engine.Tick();
            Check.True(h.Engine.Reveal(), "reveal the time-out");

            Check.Equal(QuestionOutcome.Correct, h.Engine.OutcomeOf(1), "question 1");
            Check.Equal(QuestionOutcome.Incorrect, h.Engine.OutcomeOf(2), "question 2");
            Check.Equal(QuestionOutcome.TimedOut, h.Engine.OutcomeOf(3), "question 3");
            Check.Equal(QuestionOutcome.None, h.Engine.OutcomeOf(4), "question 4");
            Check.Equal(2, h.Engine.LevelPlayedFor(2), "question 2 was played for level 2");
            Check.Equal(2, h.Engine.LevelPlayedFor(3), "question 3 was played for level 2 again");
            Check.Throws<ArgumentOutOfRangeException>(() => h.Engine.OutcomeOf(0), "question 0");
            Check.Throws<ArgumentOutOfRangeException>(() => h.Engine.LevelPlayedFor(16), "question 16");
        }

        [Test]
        public static void EveryPlayerHasExactlyOnePass()
        {
            var h = new Harness();
            for (int q = 1; q <= 6; q++)
            {
                h.Open();
                Check.Equal(q, h.Engine.HotSeat.Seat, "hot seat on question " + q);
                Check.True(h.Engine.UsePass(), "pass on question " + q);
                Check.True(h.Engine.ResumeClock(), "resume on question " + q);
                h.LockRevealContinue(h.Right);
            }

            // Player 6 passed question 6 to player 1, who answered it and stays in the Hot Seat.
            Check.Equal(7, h.Engine.QuestionNumber, "question number");
            Check.Equal(1, h.Engine.HotSeat.Seat, "hot seat");
            Check.False(h.Engine.IsHeld(Lifeline.Pass), "player 1 has no pass left");
            Check.True(h.Engine.Contestants.All(c => !c.HasPass), "all passes spent");
            h.Open();
            Check.False(h.Engine.UsePass(), "cannot pass twice");
        }

        [Test]
        public static void PassExpiresAfterQuestionTen()
        {
            var h = new Harness();
            h.AnswerCorrectly(9);
            Check.Equal(10, h.Engine.QuestionNumber, "question 10");
            Check.True(h.Engine.IsHeld(Lifeline.Pass), "pass held on question 10");
            h.AnswerCorrectly();
            Check.Equal(11, h.Engine.QuestionNumber, "question 11");
            Check.False(h.Engine.IsHeld(Lifeline.Pass), "pass gone on question 11");
            h.Open();
            Check.False(h.Engine.UsePass(), "cannot pass on question 11");
            h.Advance(45);
            Check.True(h.Engine.Tick(), "expires");
            Check.Equal(QuestionStage.TimeUp, h.Engine.Stage, "time up without a pass knocks the player out");
        }

        [Test]
        public static void TheLastPlayerCannotPass()
        {
            var h = new Harness();
            h.AnswerWrongly(5);
            Check.Equal(1, h.Engine.PlayersRemaining, "one player left");
            Check.True(h.Engine.IsHeld(Lifeline.Pass), "the pass is still in hand");
            Check.False(h.Engine.IsUsableThisQuestion(Lifeline.Pass), "but there is nobody to pass to");
            h.Open();
            Check.False(h.Engine.UsePass(), "use pass");
            h.Advance(30);
            Check.True(h.Engine.Tick(), "expires");
            Check.Equal(QuestionStage.TimeUp, h.Engine.Stage, "stage");
        }

        [Test]
        public static void RunningOutOfTimeWithAPassForcesThePass()
        {
            var h = new Harness();
            h.Open();
            h.Advance(14.95);
            Check.False(h.Engine.Tick(), "not expired yet");
            Check.Equal(1, h.Engine.Clock.RemainingTenths, "last tenth");
            h.Advance(0.05);
            Check.True(h.Engine.Tick(), "expired");
            Check.Equal(QuestionStage.TimeUpPassRequired, h.Engine.Stage, "stage");
            Check.Equal(0, h.Engine.Clock.RemainingTenths, "clock at zero");
            Check.False(h.Engine.CanReveal, "cannot reveal: the pass must be used");
            Check.True(h.Engine.CanUse(Lifeline.Pass), "pass can be used");
            Check.True(h.Engine.UsePass(), "pass");
            Check.Equal(2, h.Engine.HotSeat.Seat, "player 2 in");
            Check.True(h.Engine.ResumeClock(), "resume");
            Check.Equal(150, h.Engine.Clock.RemainingTenths, "full clock for the forced player");

            // The forced player runs out of time too and cannot pass.
            h.Advance(15.1);
            Check.True(h.Engine.Tick(), "expired again");
            Check.Equal(QuestionStage.TimeUp, h.Engine.Stage, "stage");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.Equal(QuestionOutcome.TimedOut, h.Engine.Outcome, "outcome");
            Check.True(h.Engine.Contestants[1].IsEliminated, "player 2 knocked out");
            Check.Equal(1, h.Engine.Contestants[1].EliminatedOnQuestion, "knocked out on question 1");
            Check.True(h.Engine.Contestants[1].HasPass, "player 2 never used their pass");
            Check.Equal(5, h.Engine.PlayersRemaining, "players remaining drops at the reveal");
            Check.True(h.Engine.Continue(), "continue");
            Check.Equal(2, h.Engine.QuestionNumber, "question 2");
            Check.Equal(3, h.Engine.HotSeat.Seat, "player 3 in");
            Check.True(h.Engine.NewPlayerThisQuestion, "new player");
            Check.Sequence(new[] { 3, 4, 5, 6, 1 }, h.Engine.Line.Select(c => c.Seat), "line order");
            Check.Equal(250000, h.Engine.TopPrize, "top prize dropped");
        }

        [Test]
        public static void AnAnswerGivenInTimeCanBeEnteredAfterTheClockRanOut()
        {
            // The player's word stops the clock; the host's click comes a moment later. With a Pass in hand:
            var h = new Harness();
            h.Open();
            h.Advance(15.05);
            Check.True(h.Engine.CanLockAnswer(h.Right), "the choices stay live when the clock has just run out");
            Check.True(h.Engine.LockAnswer(h.Right), "the answer is entered");
            Check.Equal(QuestionStage.AnswerLocked, h.Engine.Stage, "stage");
            Check.Equal(0, h.Engine.Clock.RemainingTenths, "the clock stays at zero");
            Check.True(h.Engine.HotSeat.HasPass, "the Pass was not used");
            Check.True(h.Engine.LockAnswer(h.Wrong), "and can be corrected like any locked answer");
            Check.True(h.Engine.LockAnswer(h.Right), "back to the right one");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.Equal(QuestionOutcome.Correct, h.Engine.Outcome, "it counts as an answer, not as a time-out");
            Check.False(h.Engine.HotSeat.IsEliminated, "the player stays in");

            // After the stage has been seen as "time is up, the Pass must be used":
            var seen = new Harness();
            seen.Open();
            seen.Advance(15.05);
            Check.True(seen.Engine.Tick(), "expired");
            Check.Equal(QuestionStage.TimeUpPassRequired, seen.Engine.Stage, "stage");
            Check.True(seen.Engine.LockAnswer(seen.Wrong), "a wrong answer that came in time is entered too");
            Check.True(seen.Engine.Reveal(), "reveal");
            Check.Equal(QuestionOutcome.Incorrect, seen.Engine.Outcome, "and counts as wrong");

            // Without a Pass (the question was handed over): until the time-out is revealed.
            var handed = new Harness();
            handed.Open();
            Check.True(handed.Engine.UsePass(), "pass");
            Check.True(handed.Engine.ResumeClock(), "resume");
            handed.Advance(15.05);
            Check.True(handed.Engine.Tick(), "expired");
            Check.Equal(QuestionStage.TimeUp, handed.Engine.Stage, "stage");
            Check.True(handed.Engine.CanReveal, "the time-out can be revealed");
            Check.True(handed.Engine.LockAnswer(handed.Right), "or the answer that came in time is entered");
            Check.Equal(QuestionStage.AnswerLocked, handed.Engine.Stage, "stage");
            Check.True(handed.Engine.Reveal(), "reveal");
            Check.Equal(QuestionOutcome.Correct, handed.Engine.Outcome, "correct");

            // Once the time-out has been acted on, it stands.
            var over = new Harness();
            over.Open();
            Check.True(over.Engine.UsePass(), "pass");
            Check.True(over.Engine.ResumeClock(), "resume");
            over.Advance(15.05);
            Check.True(over.Engine.Tick(), "expired");
            Check.True(over.Engine.Reveal(), "the time-out is revealed");
            Check.Equal(QuestionOutcome.TimedOut, over.Engine.Outcome, "timed out");
            Check.False(over.Engine.LockAnswer(over.Right), "no answer after the reveal");
        }

        // ------------------------------------------------------------ team lifelines

        [Test]
        public static void TeamLifelinesArriveOnTheRightQuestions()
        {
            var h = new Harness();
            for (int q = 1; q <= 15; q++)
            {
                Check.Equal(q <= 10, h.Engine.IsHeld(Lifeline.Pass), "pass held on question " + q);
                Check.Equal(q >= 6, h.Engine.IsHeld(Lifeline.AskAFriend), "ask a friend held on question " + q);
                Check.Equal(q >= 6, h.Engine.IsHeld(Lifeline.DoubleDip), "double dip held on question " + q);
                Check.Equal(q >= 6 && q <= 14, h.Engine.IsHeld(Lifeline.TrustTheComputer), "trust held on question " + q);
                Check.Equal(q >= 11, h.Engine.IsHeld(Lifeline.AskTheAudience), "ask the audience held on question " + q);
                Check.True(AllLifelines.Count(h.Engine.IsHeld) <= 4, "never more than four lifelines at one time");
                h.AnswerCorrectly();
            }
        }

        [Test]
        public static void LifelinesCannotBeUsedBeforeTheClockStarts()
        {
            var h = new Harness();
            h.AnswerCorrectly(10);
            foreach (Lifeline lifeline in AllLifelines)
            {
                Check.False(h.Engine.CanUse(lifeline), lifeline + " before the question is shown");
            }

            h.Engine.ShowQuestion();
            foreach (Lifeline lifeline in AllLifelines)
            {
                Check.False(h.Engine.CanUse(lifeline), lifeline + " before the choices are shown");
            }

            Check.False(h.Engine.UseAskAFriend(), "ask a friend");
            Check.False(h.Engine.UseDoubleDip(), "double dip");
            Check.False(h.Engine.UseTrustTheComputer(), "trust");
            Check.False(h.Engine.UseAskTheAudience(), "audience");
        }

        [Test]
        public static void AskAFriendRestartsTheClockAtTheNextMarkAndClosesLifelines()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.Advance(6);
            Check.True(h.Engine.UseAskAFriend(), "use ask a friend with 24 seconds left");
            Check.Equal(QuestionStage.AskAFriendPaused, h.Engine.Stage, "stage");
            Check.Equal(30, h.Engine.PendingClockSeconds, "24 rounds up to 30");
            Check.Equal(300, h.Engine.Clock.RemainingTenths, "clock shows the rounded time");
            Check.False(h.Engine.Clock.IsRunning, "clock stopped");
            Check.True(h.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "used");
            Check.True(h.Engine.LifelinesClosed, "lifelines closed");
            Check.False(h.Engine.LockAnswer(h.Right), "no answer while the clock is stopped for ask a friend");

            Check.True(h.Engine.ResumeClock(), "resume");
            Check.False(h.Engine.CanUse(Lifeline.Pass), "no pass after ask a friend");
            Check.False(h.Engine.CanUse(Lifeline.DoubleDip), "no double dip after ask a friend");
            Check.False(h.Engine.CanUse(Lifeline.TrustTheComputer), "no trust after ask a friend");
            Check.False(h.Engine.UsePass(), "use pass");

            // Running out of time now knocks the player out even though they still hold a Pass.
            h.Advance(30);
            Check.True(h.Engine.Tick(), "expired");
            Check.Equal(QuestionStage.TimeUp, h.Engine.Stage, "stage");
            Check.True(h.Engine.HotSeat.HasPass, "the pass was never used");

            var late = new Harness();
            late.AnswerCorrectly(5);
            late.Open();
            late.Advance(20);
            Check.True(late.Engine.UseAskAFriend(), "use ask a friend with 10 seconds left");
            Check.Equal(15, late.Engine.PendingClockSeconds, "10 rounds up to 15");
        }

        [Test]
        public static void TeamLifelinesCanBeUsedOncePerGame()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            Check.True(h.Engine.UseAskAFriend(), "ask a friend on question 6");
            Check.True(h.Engine.ResumeClock(), "resume");
            h.LockRevealContinue(h.Right);

            Check.False(h.Engine.IsHeld(Lifeline.AskAFriend), "ask a friend gone on question 7");
            Check.True(h.Engine.IsHeld(Lifeline.DoubleDip), "double dip still there");
            h.Open();
            Check.False(h.Engine.UseAskAFriend(), "cannot use ask a friend twice");
            Check.True(h.Engine.UseDoubleDip(), "double dip on question 7");
            Check.True(h.Engine.LockAnswer(h.Right), "first answer");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.True(h.Engine.Continue(), "continue");

            h.Open();
            Check.False(h.Engine.UseDoubleDip(), "cannot use double dip twice");
            Check.True(h.Engine.UseTrustTheComputer(), "trust on question 8");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.True(h.Engine.Continue(), "continue");
            if (h.Engine.Stage != QuestionStage.GameOver)
            {
                Check.False(h.Engine.IsHeld(Lifeline.TrustTheComputer), "trust gone");
            }
        }

        [Test]
        public static void DoubleDipFirstAnswerCorrectWastesTheLifeline()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.Advance(3);
            Check.True(h.Engine.UseDoubleDip(), "use double dip");
            Check.Equal(QuestionStage.DoubleDipFirstGuess, h.Engine.Stage, "stage");
            Check.False(h.Engine.Clock.IsRunning, "clock stopped for the first answer");
            Check.False(h.Engine.CanResumeClock, "the first answer must be given right away");
            Check.True(h.Engine.LockAnswer(h.Right), "first answer");
            Check.Equal(QuestionStage.DoubleDipFirstLocked, h.Engine.Stage, "stage");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.Equal(QuestionStage.Revealed, h.Engine.Stage, "stage");
            Check.Equal(QuestionOutcome.Correct, h.Engine.Outcome, "outcome");
            Check.True(h.Engine.IsTeamLifelineUsed(Lifeline.DoubleDip), "lifeline spent");
            Check.Equal(6, h.Engine.CorrectAnswers, "correct answers");
        }

        [Test]
        public static void DoubleDipSecondAnswerAfterAWrongFirstAnswer()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.Advance(8);
            Check.True(h.Engine.UseDoubleDip(), "use double dip with 22 seconds left");
            AnswerChoice firstGuess = h.Wrong;
            Check.True(h.Engine.LockAnswer(firstGuess), "first answer");
            Check.True(h.Engine.Reveal(), "reveal first answer");
            Check.Equal(QuestionStage.DoubleDipSecondChance, h.Engine.Stage, "stage");
            Check.Equal(firstGuess, h.Engine.RemovedChoice.Value, "wrong choice removed");
            Check.True(h.Engine.SelectedAnswer == null, "selection cleared");
            Check.Equal(0, h.Engine.Eliminations, "nobody knocked out yet");
            Check.Equal(QuestionOutcome.None, h.Engine.Outcome, "no outcome yet");
            Check.False(h.Engine.LockAnswer(h.Right), "no answer until the clock restarts");

            Check.Equal(30, h.Engine.PendingClockSeconds, "22 rounds up to 30");
            Check.True(h.Engine.ResumeClock(), "resume");
            Check.False(h.Engine.CanLockAnswer(firstGuess), "removed choice cannot be chosen");
            Check.False(h.Engine.LockAnswer(firstGuess), "lock removed choice");
            Check.False(h.Engine.CanUse(Lifeline.AskAFriend), "no other lifeline after double dip");
            Check.False(h.Engine.CanUse(Lifeline.Pass), "no pass after double dip");
            Check.True(h.Engine.LockAnswer(h.Right), "second answer");
            Check.Equal(QuestionStage.AnswerLocked, h.Engine.Stage, "stage");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.Equal(QuestionOutcome.Correct, h.Engine.Outcome, "outcome");
        }

        [Test]
        public static void DoubleDipTwoWrongAnswersKnockThePlayerOut()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            Check.True(h.Engine.UseDoubleDip(), "use double dip");
            Check.True(h.Engine.LockAnswer(h.Wrong), "first answer");
            Check.True(h.Engine.Reveal(), "reveal first");
            Check.True(h.Engine.ResumeClock(), "resume");
            Check.True(h.Engine.LockAnswer(h.OtherWrong), "second answer");
            Check.True(h.Engine.Reveal(), "reveal second");
            Check.Equal(QuestionOutcome.Incorrect, h.Engine.Outcome, "outcome");
            Check.Equal(1, h.Engine.Eliminations, "eliminations");
            Check.Equal(250000, h.Engine.TopPrize, "the prize goes down one level");

            var timeout = new Harness();
            timeout.AnswerCorrectly(5);
            timeout.Open();
            Check.True(timeout.Engine.UseDoubleDip(), "use double dip");
            Check.True(timeout.Engine.LockAnswer(timeout.Wrong), "first answer");
            Check.True(timeout.Engine.Reveal(), "reveal first");
            Check.True(timeout.Engine.ResumeClock(), "resume");
            timeout.Advance(31);
            Check.True(timeout.Engine.Tick(), "expired");
            Check.Equal(QuestionStage.TimeUp, timeout.Engine.Stage, "no forced pass after double dip");
        }

        [Test]
        public static void TrustTheComputerLocksInTheComputersChoice()
        {
            for (int pick = 0; pick < 4; pick++)
            {
                var h = new Harness();
                h.AnswerCorrectly(5);
                h.Open();
                h.NextRandom = pick;
                Check.True(h.Engine.UseTrustTheComputer(), "use trust");
                Check.Equal(QuestionStage.AnswerLocked, h.Engine.Stage, "stage");
                Check.Equal((AnswerChoice)pick, h.Engine.SelectedAnswer.Value, "computer's choice");
                Check.True(h.Engine.AnswerLockedByComputer, "locked by computer");
                Check.False(h.Engine.Clock.IsRunning, "clock stopped");
                Check.False(h.Engine.LockAnswer(h.Right), "the player must accept the computer's answer");
                Check.Equal((AnswerChoice)pick, h.Engine.SelectedAnswer.Value, "unchanged");
                Check.True(h.Engine.Reveal(), "reveal");
                Check.Equal(
                    (AnswerChoice)pick == h.Right ? QuestionOutcome.Correct : QuestionOutcome.Incorrect,
                    h.Engine.Outcome,
                    "outcome for pick " + pick);
            }
        }

        [Test]
        public static void TrustTheComputerIsNotAllowedOnTheFinalQuestion()
        {
            var h = new Harness();
            h.AnswerCorrectly(13);
            Check.Equal(14, h.Engine.QuestionNumber, "question 14");
            Check.True(h.Engine.IsHeld(Lifeline.TrustTheComputer), "held on question 14");
            h.AnswerCorrectly();
            Check.False(h.Engine.IsHeld(Lifeline.TrustTheComputer), "not held on question 15");
            h.Open();
            Check.False(h.Engine.UseTrustTheComputer(), "use trust on question 15");
            Check.True(h.Engine.CanUse(Lifeline.AskAFriend), "ask a friend is fine on question 15");
            Check.True(h.Engine.CanUse(Lifeline.DoubleDip), "double dip is fine on question 15");
            Check.True(h.Engine.CanUse(Lifeline.AskTheAudience), "ask the audience is fine on question 15");
        }

        [Test]
        public static void AskTheAudienceThenDoubleDipOrAskAFriendButNotTrust()
        {
            var h = new Harness();
            h.AnswerCorrectly(10);
            h.Open();
            h.Advance(11);
            Check.True(h.Engine.UseAskTheAudience(), "use ask the audience with 34 seconds left");
            Check.Equal(QuestionStage.AudienceVoting, h.Engine.Stage, "stage");
            Check.Equal(45, h.Engine.PendingClockSeconds, "34 rounds up to 45");
            Check.False(h.Engine.CanResumeClock, "votes first");
            Check.True(h.Engine.AudiencePercentages == null, "no result yet");
            Check.False(h.Engine.SetAudienceVotes(-1, 0, 0, 0), "negative votes refused");
            Check.True(h.Engine.SetAudienceVotes(10, 20, 30, 40), "votes");
            Check.Equal(QuestionStage.AudienceResults, h.Engine.Stage, "stage");
            Check.Sequence(new[] { 10, 20, 30, 40 }, h.Engine.AudiencePercentages, "percentages");
            Check.True(h.Engine.SetAudienceVotes(40, 30, 20, 10), "votes can be corrected");
            Check.Sequence(new[] { 40, 30, 20, 10 }, h.Engine.AudiencePercentages, "corrected percentages");
            Check.True(h.Engine.ResumeClock(), "resume");
            Check.Equal(450, h.Engine.Clock.RemainingTenths, "clock restarted at 45");

            Check.False(h.Engine.CanUse(Lifeline.TrustTheComputer), "trust cannot follow ask the audience");
            Check.False(h.Engine.UseTrustTheComputer(), "use trust");
            Check.True(h.Engine.CanUse(Lifeline.DoubleDip), "double dip can follow");
            Check.True(h.Engine.CanUse(Lifeline.AskAFriend), "ask a friend can follow");

            h.Advance(20);
            Check.True(h.Engine.UseAskAFriend(), "ask a friend with 25 seconds left");
            Check.Equal(30, h.Engine.PendingClockSeconds, "25 rounds up to 30");
            Check.True(h.Engine.ResumeClock(), "resume");
            Check.False(h.Engine.CanUse(Lifeline.DoubleDip), "nothing after ask a friend");
            h.LockRevealContinue(h.Right);
            Check.Equal(12, h.Engine.QuestionNumber, "question 12");
            Check.True(h.Engine.IsHeld(Lifeline.TrustTheComputer), "trust is back for the next question");
            Check.False(h.Engine.IsHeld(Lifeline.AskTheAudience), "ask the audience is spent");
        }

        // ------------------------------------------------------------ second chance

        [Test]
        public static void SecondChanceDoublesTheMillion()
        {
            var h = new Harness();
            h.AnswerCorrectly(13);
            Check.False(h.Engine.SecondChanceAvailable, "not before question 15");
            Check.False(h.Engine.TakeSecondChance(), "take on question 14");
            h.AnswerCorrectly();
            Check.True(h.Engine.SecondChanceAvailable, "offered before question 15");
            Check.Equal(1000000, h.Engine.QuestionValue, "normal value");
            Check.Equal(2000000, h.Engine.SecondChanceValue, "second chance value");
            Check.True(h.Engine.TakeSecondChance(), "take");
            Check.Equal(2000000, h.Engine.QuestionValue, "value");
            Check.Equal(2000000, h.Engine.TopPrize, "top prize");
            foreach (Lifeline lifeline in AllLifelines)
            {
                Check.False(h.Engine.IsHeld(lifeline), lifeline + " given up");
            }

            Check.False(h.Engine.TakeSecondChance(), "cannot take twice");
            h.Open();
            foreach (Lifeline lifeline in AllLifelines)
            {
                Check.False(h.Engine.CanUse(lifeline), lifeline + " cannot be used");
            }

            h.LockRevealContinue(h.Right);
            Check.Equal(2000000, h.Engine.Result.Prize, "prize");
        }

        [Test]
        public static void TheSecondChanceAmountStaysWhenTheQuestionIsMissed()
        {
            foreach (bool timeOut in new[] { false, true })
            {
                var h = new Harness();
                h.AnswerCorrectly(14);
                Check.True(h.Engine.TakeSecondChance(), "take");
                h.Open();
                if (timeOut)
                {
                    h.Advance(46);
                    Check.True(h.Engine.Tick(), "time runs out");
                }
                else
                {
                    Check.True(h.Engine.LockAnswer(h.Wrong), "lock a wrong answer");
                }

                Check.True(h.Engine.Reveal(), "reveal");
                Check.Equal(5, h.Engine.PlayersRemaining, "the player is out");
                Check.Equal(2000000, h.Engine.QuestionValue, "the question was played for two million");
                Check.Equal(2000000, h.Engine.SecondChanceValue, "second chance value");
                Check.Equal(2000000, h.Engine.TopPrize, "top prize");
                Check.True(h.Engine.Continue(), "continue");
                Check.Equal(2000000, h.Engine.QuestionValue, "still two million once the game is over");
                Check.Equal(1000, h.Engine.Result.Prize, "a miss pays ¥1,000");
            }
        }

        [Test]
        public static void TheKnockoutThatEndsTheGameDoesNotLowerTheTopPrize()
        {
            // Six knockouts in a row: the last player was playing for ¥10,000, and that is what stays.
            var h = new Harness();
            h.AnswerWrongly(5);
            Check.Equal(10000, h.Engine.TopPrize, "the last player's top prize");
            h.Open();
            Check.True(h.Engine.LockAnswer(h.Wrong), "lock");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.Equal(0, h.Engine.PlayersRemaining, "nobody left");
            Check.Equal(10000, h.Engine.TopPrize, "top prize after the last knockout");
            Check.Equal(0, h.Engine.AmountAtRisk, "nothing is at risk any more");
            Check.True(h.Engine.Continue(), "continue");
            Check.Equal(10000, h.Engine.TopPrize, "top prize once the game is over");

            // A miss on Question 15 with players left: the question was played under ¥250,000.
            var late = new Harness();
            late.AnswerWrongly();
            late.AnswerCorrectly(13);
            Check.Equal(15, late.Engine.QuestionNumber, "question 15");
            Check.Equal(250000, late.Engine.TopPrize, "top prize");
            late.Open();
            Check.True(late.Engine.LockAnswer(late.Wrong), "lock");
            Check.True(late.Engine.Reveal(), "reveal");
            Check.Equal(4, late.Engine.PlayersRemaining, "the player is out");
            Check.Equal(250000, late.Engine.TopPrize, "top prize after the miss");
            Check.Equal(250000, late.Engine.QuestionValue, "value after the miss");

            // A knockout in the middle of the game still takes the top level off at once.
            var mid = new Harness();
            mid.Open();
            Check.True(mid.Engine.LockAnswer(mid.Wrong), "lock");
            Check.True(mid.Engine.Reveal(), "reveal");
            Check.Equal(250000, mid.Engine.TopPrize, "top prize after an ordinary knockout");
        }

        [Test]
        public static void ALifelineAtAClockMarkOnScreenGainsTheFullFifteenSeconds()
        {
            // Question 11: 15.04 seconds have gone and both screens read 30.0.
            var h = new Harness();
            h.AnswerCorrectly(10);
            h.Open();
            h.Advance(15.04);
            Check.Equal(300, h.Engine.Clock.RemainingTenths, "the clock reads 30.0");
            Check.True(h.Engine.UseAskAFriend(), "ask a friend");
            Check.Equal(45, h.Engine.PendingClockSeconds, "restarts at 45");

            // Question 6: 15.04 seconds have gone and both screens read 15.0.
            var six = new Harness();
            six.AnswerCorrectly(5);
            six.Open();
            six.Advance(15.04);
            Check.Equal(150, six.Engine.Clock.RemainingTenths, "the clock reads 15.0");
            Check.True(six.Engine.UseDoubleDip(), "double dip");
            Check.Equal(30, six.Engine.PendingClockSeconds, "restarts at 30");

            // One tenth of a second later the clock reads 29.9 and the mark is the lower one.
            var later = new Harness();
            later.AnswerCorrectly(10);
            later.Open();
            later.Advance(15.11);
            Check.Equal(299, later.Engine.Clock.RemainingTenths, "the clock reads 29.9");
            Check.True(later.Engine.UseAskTheAudience(), "ask the audience");
            Check.Equal(30, later.Engine.PendingClockSeconds, "restarts at 30");

            // A lifeline called the moment the clock starts keeps the full time.
            var start = new Harness();
            start.AnswerCorrectly(10);
            start.Open();
            Check.True(start.Engine.UseAskAFriend(), "ask a friend at once");
            Check.Equal(45, start.Engine.PendingClockSeconds, "stays at 45");
        }

        [Test]
        public static void SecondChanceIsOneMillionWhenTheMillionIsGone()
        {
            var h = new Harness();
            h.AnswerWrongly();
            h.AnswerCorrectly(13);
            Check.Equal(250000, h.Engine.QuestionValue, "normal value");
            Check.True(h.Engine.SecondChanceAvailable, "offered");
            Check.True(h.Engine.TakeSecondChance(), "take");
            Check.Equal(1000000, h.Engine.QuestionValue, "value");
            h.Open();
            h.LockRevealContinue(h.Wrong);
            Check.Equal(GameEndReason.FinalQuestionMissed, h.Engine.Result.Reason, "reason");
            Check.Equal(1000, h.Engine.Result.Prize, "prize");
        }

        [Test]
        public static void SecondChanceNeedsTwentyThousandStillOnTheTree()
        {
            var two = new Harness();
            two.AnswerWrongly(4);
            two.AnswerCorrectly(10);
            Check.Equal(20000, two.Engine.QuestionValue, "two players left: question 15 is worth 20,000");
            Check.True(two.Engine.SecondChanceAvailable, "offered with 20,000 still in play");
            Check.Equal(1000000, two.Engine.SecondChanceValue, "second chance value");

            var one = new Harness();
            one.AnswerWrongly(5);
            one.AnswerCorrectly(9);
            Check.Equal(10000, one.Engine.QuestionValue, "one player left: question 15 is worth 10,000");
            Check.False(one.Engine.SecondChanceAvailable, "not offered");
            Check.False(one.Engine.TakeSecondChance(), "take");
            Check.Equal(10000, one.Engine.QuestionValue, "unchanged");
        }

        [Test]
        public static void SecondChanceMustBeTakenBeforeTheQuestionIsShown()
        {
            var h = new Harness();
            h.AnswerCorrectly(14);
            Check.True(h.Engine.ShowQuestion(), "show question");
            Check.False(h.Engine.SecondChanceAvailable, "too late");
            Check.False(h.Engine.TakeSecondChance(), "take");
            Check.True(h.Engine.IsHeld(Lifeline.AskAFriend), "lifelines kept");
        }

        // ------------------------------------------------------------ robustness

        [Test]
        public static void ALockedAnswerCanBeCorrectedUntilItIsRevealed()
        {
            var h = new Harness();
            h.Open();
            h.Advance(4);
            Check.True(h.Engine.LockAnswer(h.Wrong), "lock");
            Check.False(h.Engine.Clock.IsRunning, "clock stopped");
            int tenths = h.Engine.Clock.RemainingTenths;
            h.Advance(10);
            Check.Equal(tenths, h.Engine.Clock.RemainingTenths, "clock stays frozen");
            Check.True(h.Engine.LockAnswer(h.Right), "correct the selection");
            Check.Equal(h.Right, h.Engine.SelectedAnswer.Value, "selection");
            Check.False(h.Engine.CanUse(Lifeline.Pass), "no lifeline once an answer is locked");
            Check.True(h.Engine.Reveal(), "reveal");
            Check.False(h.Engine.LockAnswer(h.Wrong), "no change after the reveal");
            Check.Equal(QuestionOutcome.Correct, h.Engine.Outcome, "outcome");
        }

        [Test]
        public static void ActionsOutOfTurnAreRefusedAndChangeNothing()
        {
            var h = new Harness();
            GameEngine e = h.Engine;
            Check.False(e.ShowChoices(), "choices before question");
            Check.False(e.Reveal(), "reveal before answer");
            Check.False(e.Continue(), "continue before reveal");
            Check.False(e.ResumeClock(), "resume with no lifeline");
            Check.False(e.UsePass(), "pass before the clock");
            Check.False(e.LockAnswer(AnswerChoice.A), "answer before the clock");
            Check.False(e.SetAudienceVotes(1, 1, 1, 1), "votes without ask the audience");
            Check.False(e.Tick(), "tick with the clock stopped");
            Check.Equal(QuestionStage.Hidden, e.Stage, "stage unchanged");
            Check.Equal(1, e.QuestionNumber, "question unchanged");

            Check.True(e.ShowQuestion(), "show question");
            Check.False(e.ShowQuestion(), "show question twice");
            Check.True(e.ShowChoices(), "show choices");
            Check.False(e.ShowChoices(), "show choices twice");
            Check.False(e.Reveal(), "reveal with no answer");

            var over = new Harness();
            over.AnswerWrongly(6);
            GameEngine g = over.Engine;
            Check.False(g.ShowQuestion(), "show question after the game");
            Check.False(g.ShowChoices(), "show choices after the game");
            Check.False(g.LockAnswer(AnswerChoice.A), "answer after the game");
            Check.False(g.Reveal(), "reveal after the game");
            Check.False(g.Continue(), "continue after the game");
            Check.False(g.UsePass(), "pass after the game");
            Check.False(g.UseAskAFriend(), "ask a friend after the game");
            Check.False(g.TakeSecondChance(), "second chance after the game");
            foreach (Lifeline lifeline in AllLifelines)
            {
                Check.False(g.IsHeld(lifeline), lifeline + " held after the game");
            }
        }

        [Test]
        public static void EngineNeedsExactlyFifteenQuestions()
        {
            List<Question> questions = Harness.MakeQuestions();
            Check.Throws<ArgumentNullException>(() => new GameEngine(null), "null questions");
            Check.Throws<ArgumentException>(() => new GameEngine(questions.Take(14).ToList()), "fourteen questions");
            questions[3] = null;
            Check.Throws<ArgumentException>(() => new GameEngine(questions), "a missing question");
        }

        [Test]
        public static void ContestantNamesDefaultToPlayerNumbers()
        {
            var engine = new GameEngine(Harness.MakeQuestions(), new[] { "Aiko", "  ", null, "Ren  " });
            Check.Sequence(
                new[] { "Aiko", "Player 2", "Player 3", "Ren", "Player 5", "Player 6" },
                engine.Contestants.Select(c => c.Name),
                "names");
        }

        [Test]
        public static void DefaultRandomSourceCoversAllFourChoices()
        {
            var seen = new HashSet<AnswerChoice>();
            for (int i = 0; i < 400 && seen.Count < 4; i++)
            {
                TimeSpan now = TimeSpan.Zero;
                var engine = new GameEngine(Harness.MakeQuestions(), null, () => now);
                for (int q = 0; q < 5; q++)
                {
                    engine.ShowQuestion();
                    engine.ShowChoices();
                    engine.LockAnswer(engine.CurrentQuestion.Correct);
                    engine.Reveal();
                    engine.Continue();
                }

                engine.ShowQuestion();
                engine.ShowChoices();
                Check.True(engine.UseTrustTheComputer(), "use trust");
                seen.Add(engine.SelectedAnswer.Value);
            }

            Check.Equal(4, seen.Count, "choices the computer picked across many games");
        }

        // ------------------------------------------------------------ random play

        [Test]
        public static void RandomGamesAlwaysFinishAndKeepTheirInvariants()
        {
            int[] allowedPrizes =
            {
                0, 1000, 10000, 20000, 50000, 100000, 250000, 1000000, 2000000
            };
            var endings = new Dictionary<GameEndReason, int>();
            int timeOuts = 0;
            int forcedPasses = 0;

            for (int seed = 0; seed < 3000; seed++)
            {
                var random = new Random(seed);
                TimeSpan now = TimeSpan.Zero;
                var engine = new GameEngine(Harness.MakeQuestions(), null, () => now, n => random.Next(n));
                var usedCounts = new Dictionary<Lifeline, int>();
                int steps = 0;
                int correctBias = random.Next(0, 101);

                while (engine.Stage != QuestionStage.GameOver)
                {
                    steps++;
                    Check.True(steps < 5000, "game " + seed + " did not finish");

                    if (engine.Stage == QuestionStage.ClockRunning)
                    {
                        now += TimeSpan.FromSeconds(random.NextDouble() * 12.0);
                        if (engine.Tick())
                        {
                            timeOuts++;
                            if (engine.Stage == QuestionStage.TimeUpPassRequired)
                            {
                                forcedPasses++;
                            }
                        }
                    }

                    var actions = new List<Func<bool>>();
                    if (engine.SecondChanceAvailable && random.Next(2) == 0)
                    {
                        actions.Add(engine.TakeSecondChance);
                    }

                    if (engine.CanShowQuestion)
                    {
                        actions.Add(engine.ShowQuestion);
                    }

                    if (engine.CanShowChoices)
                    {
                        actions.Add(engine.ShowChoices);
                    }

                    if (engine.Stage == QuestionStage.DoubleDipFirstGuess
                        || (engine.Stage == QuestionStage.ClockRunning && random.Next(3) != 0))
                    {
                        // An answer is on offer in most steps (always for a Double Dip first guess, where it
                        // is the only thing that can happen): the right one as often as this game's bias
                        // says. A step without one lets the clock run on, so that some clocks run out.
                        List<AnswerChoice> open = Enum.GetValues(typeof(AnswerChoice))
                            .Cast<AnswerChoice>()
                            .Where(engine.CanLockAnswer)
                            .ToList();
                        List<AnswerChoice> wrong = open.Where(c => c != engine.CurrentQuestion.Correct).ToList();
                        if (open.Count > 0)
                        {
                            AnswerChoice answer = random.Next(100) < correctBias || wrong.Count == 0
                                ? engine.CurrentQuestion.Correct
                                : wrong[random.Next(wrong.Count)];
                            if (open.Contains(answer))
                            {
                                actions.Add(() => engine.LockAnswer(answer));
                            }
                        }
                    }

                    if (engine.CanReveal)
                    {
                        actions.Add(engine.Reveal);
                    }

                    if (engine.CanContinue)
                    {
                        actions.Add(engine.Continue);
                    }

                    if (engine.CanResumeClock)
                    {
                        actions.Add(engine.ResumeClock);
                    }

                    if (engine.Stage == QuestionStage.AudienceVoting)
                    {
                        actions.Add(() => engine.SetAudienceVotes(random.Next(50), random.Next(50), random.Next(50), random.Next(50)));
                    }

                    foreach (Lifeline lifeline in AllLifelines)
                    {
                        // When time has run out on a player who holds a Pass, the Pass is the only way on.
                        bool forced = lifeline == Lifeline.Pass && engine.Stage == QuestionStage.TimeUpPassRequired;
                        if (!engine.CanUse(lifeline) || (!forced && random.Next(4) != 0))
                        {
                            continue;
                        }

                        Lifeline captured = lifeline;
                        actions.Add(() =>
                        {
                            bool used = Use(engine, captured);
                            if (used && captured != Lifeline.Pass)
                            {
                                int soFar;
                                usedCounts.TryGetValue(captured, out soFar);
                                usedCounts[captured] = soFar + 1;
                            }

                            return used;
                        });
                    }

                    if (actions.Count == 0)
                    {
                        Check.True(
                            engine.Stage == QuestionStage.ClockRunning,
                            "game " + seed + " is stuck in stage " + engine.Stage);
                        continue;
                    }

                    int questionBefore = engine.QuestionNumber;
                    int valueBefore = engine.QuestionValue;
                    QuestionStage stageBefore = engine.Stage;
                    Check.True(actions[random.Next(actions.Count)](), "a legal action was refused in game " + seed + " at stage " + engine.Stage);
                    CheckInvariants(engine, seed, questionBefore);
                    if (engine.QuestionNumber == questionBefore && stageBefore != QuestionStage.Hidden)
                    {
                        Check.Equal(
                            valueBefore,
                            engine.QuestionValue,
                            "the value of a question does not change once it is on the table (game " + seed
                            + ", question " + questionBefore + ", from stage " + stageBefore + " to " + engine.Stage + ")");
                    }
                }

                Check.True(allowedPrizes.Contains(engine.Result.Prize), "prize " + engine.Result.Prize + " in game " + seed);
                Check.True(usedCounts.Values.All(v => v <= 1), "a team lifeline was used twice in game " + seed);
                Check.True(engine.Result.Player != null, "result names a player in game " + seed);
                switch (engine.Result.Reason)
                {
                    case GameEndReason.FinalQuestionCorrect:
                        Check.Equal(15, engine.QuestionNumber, "won on question 15");
                        Check.True(engine.Result.Prize >= 10000, "final prize at least 10,000");
                        break;
                    case GameEndReason.FinalQuestionMissed:
                        Check.Equal(1000, engine.Result.Prize, "missed final question prize");
                        break;
                    case GameEndReason.LastPlayerEliminated:
                        Check.Equal(0, engine.PlayersRemaining, "nobody left");
                        Check.Equal(engine.CorrectAnswers >= 5 ? 1000 : 0, engine.Result.Prize, "last player out prize");
                        break;
                    default:
                        throw new CheckFailedException("game " + seed + " ended without a reason");
                }

                int count;
                endings.TryGetValue(engine.Result.Reason, out count);
                endings[engine.Result.Reason] = count + 1;
            }

            Check.Equal(3, endings.Count, "all three endings were reached by random play");
            Check.True(timeOuts > 100, "random play let clocks run out (" + timeOuts + " times)");
            Check.True(forcedPasses > 20, "random play met the forced Pass (" + forcedPasses + " times)");
        }

        private static bool Use(GameEngine engine, Lifeline lifeline)
        {
            switch (lifeline)
            {
                case Lifeline.Pass:
                    return engine.UsePass();
                case Lifeline.AskAFriend:
                    return engine.UseAskAFriend();
                case Lifeline.TrustTheComputer:
                    return engine.UseTrustTheComputer();
                case Lifeline.DoubleDip:
                    return engine.UseDoubleDip();
                default:
                    return engine.UseAskTheAudience();
            }
        }

        private static void CheckInvariants(GameEngine engine, int seed, int questionBefore)
        {
            string where = " (game " + seed + ", question " + engine.QuestionNumber + ", stage " + engine.Stage + ")";
            Check.True(engine.QuestionNumber >= 1 && engine.QuestionNumber <= 15, "question number in range" + where);
            Check.True(engine.QuestionNumber == questionBefore || engine.QuestionNumber == questionBefore + 1, "questions advance one at a time" + where);
            Check.True(engine.PlayersRemaining >= 0 && engine.PlayersRemaining <= 6, "players remaining in range" + where);
            Check.Equal(engine.Contestants.Count(c => !c.IsEliminated), engine.PlayersRemaining, "players remaining matches contestants" + where);
            Check.True(engine.Clock.RemainingTenths >= 0 && engine.Clock.RemainingTenths <= engine.TimeLimitSeconds * 10, "clock within the time limit" + where);
            Check.True(AllLifelines.Count(engine.IsHeld) <= 4, "at most four lifelines held" + where);

            bool resolved = engine.Stage == QuestionStage.Revealed || engine.Stage == QuestionStage.GameOver;
            if (!resolved)
            {
                Check.Equal(engine.QuestionNumber - engine.Eliminations, engine.QuestionLevel, "question level" + where);
                Check.True(engine.QuestionLevel >= 1 && engine.QuestionLevel <= engine.TopLevel, "question level is on the tree" + where);
                Check.Equal(engine.PlayersRemaining, engine.Line.Count, "line length" + where);
                Check.True(engine.HotSeat != null && !engine.HotSeat.IsEliminated, "hot seat player is in the game" + where);
                Check.Equal(engine.CorrectAnswers + engine.Eliminations, engine.QuestionNumber - 1, "every earlier question was right or a knockout" + where);
            }

            if (engine.Stage == QuestionStage.ClockRunning || engine.Stage == QuestionStage.PassHandover)
            {
                if (engine.ForcedToAnswer)
                {
                    Check.False(engine.CanUse(Lifeline.Pass), "a forced player cannot pass" + where);
                }
            }

            if (engine.QuestionNumber > GameEngine.PassLastQuestion)
            {
                Check.False(engine.IsHeld(Lifeline.Pass), "no pass after question 10" + where);
            }

            if (engine.SecondChanceTaken)
            {
                Check.Equal(15, engine.QuestionNumber, "second chance only on question 15" + where);
                Check.Equal(0, AllLifelines.Count(engine.IsHeld), "no lifelines under the second chance" + where);
            }
        }

        [Test]
        public static void ALifelineCanStillBeUsedWhenTheClockHasRunOut()
        {
            // Question 6 with the Pass in hand: time-out means "must pass" - or what the player asked
            // for in time.
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.Advance(30.5);
            Check.True(h.Engine.Tick(), "time runs out");
            Check.Equal(QuestionStage.TimeUpPassRequired, h.Engine.Stage, "the pass must be used");
            foreach (Lifeline lifeline in new[] { Lifeline.Pass, Lifeline.AskAFriend, Lifeline.TrustTheComputer, Lifeline.DoubleDip })
            {
                Check.True(h.Engine.CanUse(lifeline), lifeline + " can still be used");
            }

            Check.False(h.Engine.CanUse(Lifeline.AskTheAudience), "Ask the Audience is not held on question 6");
            Check.True(h.Engine.UseAskAFriend(), "Ask a Friend is taken");
            Check.Equal(QuestionStage.AskAFriendPaused, h.Engine.Stage, "the clock is stopped for it");
            Check.Equal(15, h.Engine.PendingClockSeconds, "and restarts at 15 seconds");
            Check.True(h.Engine.HotSeat.HasPass, "the pass is still in hand");
            Check.True(h.Engine.ResumeClock(), "the clock restarts");
            h.Advance(15.5);
            Check.True(h.Engine.Tick(), "time runs out again");
            Check.Equal(QuestionStage.TimeUp, h.Engine.Stage, "no pass after Ask a Friend");
            Check.False(AllLifelines.Any(h.Engine.CanUse), "and no other lifeline");

            // Handed the question: no Pass and no Double Dip, but Ask a Friend and Trust the Computer.
            var g = new Harness();
            g.AnswerCorrectly(5);
            g.Open();
            Check.True(g.Engine.UsePass(), "pass");
            Check.True(g.Engine.ResumeClock(), "the next player's clock");
            g.Advance(30.5);
            Check.True(g.Engine.Tick(), "time runs out");
            Check.Equal(QuestionStage.TimeUp, g.Engine.Stage, "the next player cannot pass");
            Check.False(g.Engine.CanUse(Lifeline.Pass), "no pass");
            Check.False(g.Engine.CanUse(Lifeline.DoubleDip), "no Double Dip for a player who was handed the question");
            Check.True(g.Engine.CanUse(Lifeline.AskAFriend), "Ask a Friend can still be used");
            Check.True(g.Engine.CanUse(Lifeline.TrustTheComputer), "Trust the Computer can still be used");
            Check.True(g.Engine.UseTrustTheComputer(), "Trust the Computer is taken");
            Check.Equal(QuestionStage.AnswerLocked, g.Engine.Stage, "the computer's answer is locked in");
            Check.True(g.Engine.Reveal(), "and can be revealed");
            Check.True(g.Engine.Outcome == QuestionOutcome.Correct || g.Engine.Outcome == QuestionOutcome.Incorrect, "as an answer, not as a time-out");

            // A late Double Dip: both answers, the second on a 15 second clock.
            var d = new Harness();
            d.AnswerCorrectly(5);
            d.Open();
            d.Advance(30.5);
            d.Engine.Tick();
            Check.True(d.Engine.UseDoubleDip(), "Double Dip is taken");
            Check.Equal(QuestionStage.DoubleDipFirstGuess, d.Engine.Stage, "waiting for the first answer");
            Check.True(d.Engine.LockAnswer(d.Wrong), "first answer");
            Check.True(d.Engine.Reveal(), "revealed");
            Check.Equal(QuestionStage.DoubleDipSecondChance, d.Engine.Stage, "wrong: a second answer");
            Check.Equal(15, d.Engine.PendingClockSeconds, "on a 15 second clock");
            Check.True(d.Engine.HotSeat.HasPass, "the pass was not used");

            // Once the time-out is revealed nothing can be used.
            var r = new Harness();
            r.AnswerCorrectly(5);
            r.Open();
            r.Engine.UsePass();
            r.Engine.ResumeClock();
            r.Advance(30.5);
            r.Engine.Tick();
            Check.True(r.Engine.Reveal(), "the time-out is revealed");
            Check.Equal(QuestionOutcome.TimedOut, r.Engine.Outcome, "timed out");
            Check.False(AllLifelines.Any(r.Engine.CanUse), "nothing can be used after the reveal");
            Check.False(r.Engine.UseAskAFriend(), "Ask a Friend is refused");

            // Questions 1 to 5 have no lifeline but the Pass.
            var e = new Harness();
            e.Open();
            e.Engine.UsePass();
            e.Engine.ResumeClock();
            e.Advance(15.5);
            e.Engine.Tick();
            Check.Equal(QuestionStage.TimeUp, e.Engine.Stage, "time is up on question 1");
            Check.False(AllLifelines.Any(e.Engine.CanUse), "no lifeline on question 1");
        }

        // ------------------------------------------------------------ capture and restore

        private static readonly Func<Harness, bool> DoShow = x => x.Engine.ShowQuestion();
        private static readonly Func<Harness, bool> DoChoices = x => x.Engine.ShowChoices();
        private static readonly Func<Harness, bool> DoLockRight = x => x.Engine.LockAnswer(x.Right);
        private static readonly Func<Harness, bool> DoLockWrong = x => x.Engine.LockAnswer(x.Wrong);
        private static readonly Func<Harness, bool> DoLockOtherWrong = x => x.Engine.LockAnswer(x.OtherWrong);
        private static readonly Func<Harness, bool> DoReveal = x => x.Engine.Reveal();
        private static readonly Func<Harness, bool> DoContinue = x => x.Engine.Continue();
        private static readonly Func<Harness, bool> DoPass = x => x.Engine.UsePass();
        private static readonly Func<Harness, bool> DoFriend = x => x.Engine.UseAskAFriend();
        private static readonly Func<Harness, bool> DoDip = x => x.Engine.UseDoubleDip();
        private static readonly Func<Harness, bool> DoComputer = x => x.Engine.UseTrustTheComputer();
        private static readonly Func<Harness, bool> DoAudience = x => x.Engine.UseAskTheAudience();
        private static readonly Func<Harness, bool> DoResume = x => x.Engine.ResumeClock();
        private static readonly Func<Harness, bool> DoSecondChance = x => x.Engine.TakeSecondChance();

        private static readonly Func<Harness, bool>[] RightAnswer = { DoShow, DoChoices, DoLockRight, DoReveal, DoContinue };
        private static readonly Func<Harness, bool>[] WrongAnswer = { DoShow, DoChoices, DoLockWrong, DoReveal, DoContinue };

        /// <summary>Lets time pass and checks the clock, as the program does all the time.</summary>
        private static Func<Harness, bool> DoWait(double seconds)
        {
            return x =>
            {
                x.Advance(seconds);
                x.Engine.Tick();
                return true;
            };
        }

        private static Func<Harness, bool> DoVotes(int a, int b, int c, int d)
        {
            return x => x.Engine.SetAudienceVotes(a, b, c, d);
        }

        /// <summary>Fixes what Trust the Computer will pick next.</summary>
        private static Func<Harness, bool> DoRandom(int next)
        {
            return x =>
            {
                x.NextRandom = next;
                return true;
            };
        }

        private static string StateOf(GameEngine engine)
        {
            return engine.Capture().ToText();
        }

        /// <summary>Everything the host and the screens can see or do, as one text.</summary>
        private static string Describe(GameEngine e)
        {
            var parts = new List<string>();
            parts.Add("question " + e.QuestionNumber + " stage " + e.Stage + " level " + e.Level + " time " + e.TimeLimitSeconds);
            parts.Add("top prize " + e.TopPrize + " top level " + e.TopLevel + " value " + e.QuestionValue
                      + " played for " + e.QuestionLevel + " at risk " + e.AmountAtRisk);
            parts.Add("correct " + e.CorrectAnswers + " out " + e.Eliminations + " left " + e.PlayersRemaining
                      + " safe " + e.SafeHavenReached + " to safe " + e.CorrectAnswersToSafeHaven + " new player " + e.NewPlayerThisQuestion);
            parts.Add("hot seat " + (e.HotSeat != null ? e.HotSeat.Name : "nobody")
                      + " line " + string.Join(">", e.Line.Select(c => c.Seat)));
            parts.Add("players " + string.Join("; ", e.Contestants.Select(
                c => c.Seat + " " + c.Name + " pass " + c.HasPass + " out " + c.IsEliminated + " on " + c.EliminatedOnQuestion)));
            parts.Add("selected " + e.SelectedAnswer + " removed " + e.RemovedChoice + " by computer " + e.AnswerLockedByComputer
                      + " forced " + e.ForcedToAnswer + " passed by " + (e.PassedBy != null ? e.PassedBy.Seat : 0)
                      + " closed " + e.LifelinesClosed + " audience " + e.AudienceUsedThisQuestion
                      + " dip " + e.DoubleDipUsedThisQuestion + " outcome " + e.Outcome);
            parts.Add("votes " + (e.AudienceVotes == null ? "none" : string.Join(",", e.AudienceVotes))
                      + " percent " + (e.AudiencePercentages == null ? "none" : string.Join(",", e.AudiencePercentages)));
            parts.Add("second chance taken " + e.SecondChanceTaken + " available " + e.SecondChanceAvailable + " value " + e.SecondChanceValue);
            parts.Add("clock " + e.Clock.Remaining.Ticks + " running " + e.Clock.IsRunning + " held " + e.ClockHeld
                      + " pending " + e.PendingClockSeconds);
            parts.Add("can show " + e.CanShowQuestion + " choices " + e.CanShowChoices + " reveal " + e.CanReveal
                      + " continue " + e.CanContinue + " resume " + e.CanResumeClock + " votes " + e.CanSetAudienceVotes
                      + " lock " + string.Join(",", Enum.GetValues(typeof(AnswerChoice)).Cast<AnswerChoice>().Select(e.CanLockAnswer)));
            foreach (Lifeline lifeline in AllLifelines)
            {
                parts.Add(lifeline + " held " + e.IsHeld(lifeline) + " usable " + e.IsUsableThisQuestion(lifeline)
                          + " can use " + e.CanUse(lifeline)
                          + " spent " + (lifeline != Lifeline.Pass && e.IsTeamLifelineUsed(lifeline)));
            }

            for (int q = 1; q <= GameEngine.QuestionCount; q++)
            {
                parts.Add("question " + q + " " + e.OutcomeOf(q) + " level " + e.LevelPlayedFor(q));
            }

            parts.Add(e.Result == null
                ? "no result"
                : "result " + e.Result.Reason + " prize " + e.Result.Prize + " player " + (e.Result.Player != null ? e.Result.Player.Seat : 0));
            return string.Join(Environment.NewLine, parts);
        }

        private static void SameGame(GameEngine expected, GameEngine actual, string what)
        {
            Check.Equal(StateOf(expected), StateOf(actual), what + ": the complete state");
            Check.Equal(Describe(expected), Describe(actual), what + ": what can be seen and done");
        }

        /// <summary>
        /// Capture, text, parse and restore into a fresh engine built from the same questions. A clock that
        /// was counting down comes back held and is set going again here, so that the copy can be played on
        /// side by side with the original.
        /// </summary>
        private static Harness Copy(Harness h, string what)
        {
            EngineSnapshot taken = h.Engine.Capture();
            string text = taken.ToText();
            EngineSnapshot parsed;
            Check.True(EngineSnapshot.TryParse(text, out parsed), what + ": the text is read back");
            Check.Equal(text, parsed.ToText(), what + ": the text read back says the same");
            Check.True(taken.Equals(parsed), what + ": both snapshots are equal");

            var copy = new Harness { Now = h.Now, NextRandom = h.NextRandom };
            Check.True(copy.Engine.Restore(parsed), what + ": the state is put into a fresh engine");
            Check.False(copy.Engine.Clock.IsRunning, what + ": the clock is stopped after a restore");
            Check.Equal(taken.ClockRemaining, copy.Engine.Clock.Remaining, what + ": the clock shows the time it had");
            Check.Equal(taken.ClockWasRunning, copy.Engine.ClockHeld, what + ": a clock that was running is held");
            if (taken.ClockWasRunning && taken.ClockRemaining > TimeSpan.Zero)
            {
                Check.True(copy.Engine.CanResumeClock, what + ": the held clock can be set going");
                Check.True(copy.Engine.ResumeClock(), what + ": the held clock is set going");
                Check.True(copy.Engine.Clock.IsRunning, what + ": the clock runs again");
            }

            SameGame(h.Engine, copy.Engine, what);
            return copy;
        }

        /// <summary>
        /// Plays a game step by step. Before every step a copy is made through the text; every copy is then
        /// played on with the same steps and must stay the same as the original to the end.
        /// </summary>
        private static Harness PlayWithCopies(string game, IList<Func<Harness, bool>> steps, HashSet<QuestionStage> seen)
        {
            var h = new Harness();
            var copies = new List<Harness>();
            for (int i = 0; i <= steps.Count; i++)
            {
                string what = game + ", step " + (i + 1) + " (question " + h.Engine.QuestionNumber + ", " + h.Engine.Stage + ")";
                seen.Add(h.Engine.Stage);
                copies.Add(Copy(h, what));
                if (i == steps.Count)
                {
                    break;
                }

                Check.True(steps[i](h), what + ": the step is allowed");
                for (int c = 0; c < copies.Count; c++)
                {
                    Check.True(steps[i](copies[c]), what + ": the step is allowed in copy " + (c + 1));
                    SameGame(h.Engine, copies[c].Engine, what + ", copy " + (c + 1) + " after the step");
                }
            }

            return h;
        }

        private static List<Func<Harness, bool>> Steps(params IEnumerable<Func<Harness, bool>>[] groups)
        {
            return groups.SelectMany(g => g).ToList();
        }

        private static IEnumerable<Func<Harness, bool>> Times(int count, IEnumerable<Func<Harness, bool>> steps)
        {
            return Enumerable.Repeat(steps, count).SelectMany(s => s);
        }

        [Test]
        public static void SnapshotCarriesAGameThroughEveryStageAndLifeline()
        {
            var seen = new HashSet<QuestionStage>();
            List<Func<Harness, bool>> steps = Steps(
                // Question 1: an answer corrected before the reveal.
                new[] { DoShow, DoChoices, DoWait(3), DoLockWrong, DoLockRight, DoReveal, DoContinue },
                // Question 2: Pass with the clock running.
                new[] { DoShow, DoChoices, DoWait(4), DoPass, DoResume, DoWait(2), DoLockRight, DoReveal, DoContinue },
                // Question 3: time runs out, the Pass must be used, and time runs out on the next player.
                new[] { DoShow, DoChoices, DoWait(16), DoPass, DoResume, DoWait(16), DoReveal, DoContinue },
                // Question 4: a wrong answer. Question 5: a right one.
                WrongAnswer,
                RightAnswer,
                // Question 6: Ask a Friend.
                new[] { DoShow, DoChoices, DoWait(7), DoFriend, DoResume, DoWait(1), DoLockRight, DoReveal, DoContinue },
                // Question 7: Double Dip, first answer wrong, second right.
                new[] { DoShow, DoChoices, DoWait(20), DoDip, DoLockWrong, DoReveal, DoResume, DoWait(1), DoLockRight, DoReveal, DoContinue },
                // Question 8: Trust the Computer picks B, which is wrong.
                new[] { DoShow, DoChoices, DoWait(5), DoRandom(1), DoComputer, DoReveal, DoContinue },
                Times(2, RightAnswer),
                // Question 11: Ask the Audience, the votes entered and then corrected.
                new[] { DoShow, DoChoices, DoWait(10), DoAudience, DoVotes(10, 20, 30, 40), DoVotes(1, 2, 3, 4), DoResume, DoWait(3), DoLockRight, DoReveal, DoContinue },
                Times(3, RightAnswer),
                // Question 15 with the Second Chance.
                new[] { DoSecondChance, DoShow, DoChoices, DoWait(4), DoLockRight, DoReveal, DoContinue });

            Harness h = PlayWithCopies("full game", steps, seen);
            Check.Equal(QuestionStage.GameOver, h.Engine.Stage, "the game is over");
            Check.Equal(GameEndReason.FinalQuestionCorrect, h.Engine.Result.Reason, "won on Question 15");
            Check.Equal(1000000, h.Engine.Result.Prize, "the Second Chance amount");
            Check.Equal(3, h.Engine.Eliminations, "three players went out on the way");
            Check.True(h.Engine.SecondChanceTaken, "the Second Chance was taken");
            foreach (Lifeline lifeline in AllLifelines.Where(l => l != Lifeline.Pass))
            {
                Check.True(h.Engine.IsTeamLifelineUsed(lifeline), lifeline + " was used");
            }

            foreach (QuestionStage stage in Enum.GetValues(typeof(QuestionStage)))
            {
                Check.True(seen.Contains(stage), "a snapshot was taken at stage " + stage);
            }
        }

        [Test]
        public static void SnapshotCarriesTheWaysAGameCanEnd()
        {
            var seen = new HashSet<QuestionStage>();

            // Second Chance declined, then time runs out on Question 15.
            Harness declined = PlayWithCopies(
                "second chance declined",
                Steps(Times(14, RightAnswer), new[] { DoShow, DoChoices, DoWait(46), DoReveal, DoContinue }),
                seen);
            Check.False(declined.Engine.SecondChanceTaken, "the Second Chance was not taken");
            Check.Equal(GameEndReason.FinalQuestionMissed, declined.Engine.Result.Reason, "Question 15 missed");
            Check.Equal(1000, declined.Engine.Result.Prize, "the player leaves with the safe amount");

            // Second Chance for the doubled amount, missed.
            Harness missed = PlayWithCopies(
                "second chance missed",
                Steps(Times(14, RightAnswer), new[] { DoSecondChance, DoShow, DoChoices, DoLockWrong, DoReveal, DoContinue }),
                seen);
            Check.Equal(2000000, missed.Engine.SecondChanceValue, "the doubled amount was played for");
            Check.Equal(1000, missed.Engine.Result.Prize, "missed: the safe amount");

            // Second Chance for the doubled amount, won.
            Harness won = PlayWithCopies(
                "second chance won",
                Steps(Times(14, RightAnswer), new[] { DoSecondChance }, RightAnswer),
                seen);
            Check.Equal(2000000, won.Engine.Result.Prize, "the doubled amount is won");

            // Everybody knocked out before the safe haven.
            Harness nothing = PlayWithCopies("six knockouts", Steps(Times(6, WrongAnswer)), seen);
            Check.Equal(GameEndReason.LastPlayerEliminated, nothing.Engine.Result.Reason, "the last player is out");
            Check.Equal(0, nothing.Engine.Result.Prize, "nothing is won");
            Check.Equal(0, nothing.Engine.Line.Count, "nobody is left in the line");

            // Everybody knocked out after the safe haven, one of them by the clock.
            Harness safe = PlayWithCopies(
                "six knockouts after the safe haven",
                Steps(
                    Times(5, RightAnswer),
                    Times(3, WrongAnswer),
                    new[] { DoShow, DoChoices, DoWait(31), DoPass, DoResume, DoWait(31), DoReveal, DoContinue },
                    Times(2, WrongAnswer)),
                seen);
            Check.Equal(GameEndReason.LastPlayerEliminated, safe.Engine.Result.Reason, "the last player is out");
            Check.Equal(1000, safe.Engine.Result.Prize, "the safe amount is kept");
            Check.Equal(11, safe.Engine.QuestionNumber, "it ended on Question 11");
        }

        /// <summary>Everything that is allowed right now, with right answers a little more likely.</summary>
        private static List<Func<Harness, bool>> LegalMoves(Harness h, Random random)
        {
            GameEngine e = h.Engine;
            var moves = new List<Func<Harness, bool>>();
            if (e.CanShowQuestion)
            {
                moves.Add(DoShow);
                if (e.SecondChanceAvailable)
                {
                    moves.Add(DoSecondChance);
                }
            }

            if (e.CanShowChoices)
            {
                moves.Add(DoChoices);
            }

            if (e.Stage == QuestionStage.ClockRunning && e.Clock.IsRunning)
            {
                moves.Add(DoWait(0.7));
                moves.Add(DoWait(6));
                moves.Add(DoWait(50));
            }

            if (e.CanLockAnswer(h.Right))
            {
                moves.Add(DoLockRight);
                moves.Add(DoLockRight);
                moves.Add(DoLockRight);
            }

            if (e.CanLockAnswer(h.Wrong))
            {
                moves.Add(DoLockWrong);
            }

            if (e.CanLockAnswer(h.OtherWrong))
            {
                moves.Add(DoLockOtherWrong);
            }

            if (e.CanReveal)
            {
                moves.Add(DoReveal);
                moves.Add(DoReveal);
            }

            if (e.CanContinue)
            {
                moves.Add(DoContinue);
            }

            if (e.CanUse(Lifeline.Pass))
            {
                moves.Add(DoPass);
            }

            if (e.CanUse(Lifeline.AskAFriend))
            {
                moves.Add(DoFriend);
            }

            if (e.CanUse(Lifeline.DoubleDip))
            {
                moves.Add(DoDip);
            }

            if (e.CanUse(Lifeline.TrustTheComputer))
            {
                moves.Add(DoComputer);
            }

            if (e.CanUse(Lifeline.AskTheAudience))
            {
                moves.Add(DoAudience);
            }

            if (e.CanSetAudienceVotes)
            {
                moves.Add(DoVotes(random.Next(60), random.Next(60), random.Next(60), random.Next(60)));
            }

            if (e.CanResumeClock)
            {
                moves.Add(DoResume);
            }

            return moves;
        }

        [Test]
        public static void SnapshotCarriesRandomGamesAtEveryStep()
        {
            for (int seed = 1; seed <= 60; seed++)
            {
                var random = new Random(seed);
                var h = new Harness();
                for (int step = 1; step <= 1500 && h.Engine.Stage != QuestionStage.GameOver; step++)
                {
                    h.Engine.Tick();
                    string what = "game " + seed + ", step " + step + " (question " + h.Engine.QuestionNumber + ", " + h.Engine.Stage + ")";
                    Harness copy = Copy(h, what);

                    List<Func<Harness, bool>> moves = LegalMoves(h, random);
                    Check.True(moves.Count > 0, what + ": something can always be done");
                    Func<Harness, bool> move = moves[random.Next(moves.Count)];
                    int pick = random.Next(4);
                    h.NextRandom = pick;
                    copy.NextRandom = pick;

                    Check.True(move(h), what + ": the move is allowed");
                    Check.True(move(copy), what + ": the move is allowed in the copy");
                    SameGame(h.Engine, copy.Engine, what + " after the move");
                }

                Copy(h, "game " + seed + " at its last step");
            }
        }

        [Test]
        public static void RestoreUndoesARevealExactly()
        {
            // A wrong answer revealed by mistake.
            var h = new Harness();
            h.Open();
            h.Advance(5);
            Check.True(h.Engine.LockAnswer(h.Wrong), "a wrong answer is locked in");
            EngineSnapshot locked = h.Engine.Capture();
            string before = Describe(h.Engine);

            Check.True(h.Engine.Reveal(), "revealed");
            Check.Equal(1, h.Engine.Eliminations, "the player is out");
            Check.True(h.Engine.HotSeat.IsEliminated, "marked as out");
            Check.Equal(250000, h.Engine.TopPrize, "the top prize dropped");

            Check.True(h.Engine.Restore(locked), "back to before the reveal");
            Check.Equal(locked.ToText(), StateOf(h.Engine), "exactly the state before the reveal");
            Check.Equal(before, Describe(h.Engine), "and everything looks as it did");
            Check.Equal(QuestionStage.AnswerLocked, h.Engine.Stage, "the answer is locked in again");
            Check.Equal(0, h.Engine.Eliminations, "nobody is out");
            Check.False(h.Engine.HotSeat.IsEliminated, "the player is back in");
            Check.Equal(0, h.Engine.HotSeat.EliminatedOnQuestion, "with no knockout question");
            Check.Equal(QuestionOutcome.None, h.Engine.OutcomeOf(1), "the question is open again");
            Check.Equal(1000000, h.Engine.TopPrize, "the top prize is back");

            Check.True(h.Engine.LockAnswer(h.Right), "the answer can be corrected");
            Check.True(h.Engine.Reveal(), "and revealed");
            Check.Equal(QuestionOutcome.Correct, h.Engine.Outcome, "this time it is right");

            // A reveal and the move to the next question, both taken back.
            var g = new Harness();
            g.AnswerCorrectly(2);
            g.Open();
            Check.True(g.Engine.LockAnswer(g.Right), "locked in");
            EngineSnapshot third = g.Engine.Capture();
            Check.True(g.Engine.Reveal(), "revealed");
            Check.True(g.Engine.Continue(), "on to question 4");
            Check.True(g.Engine.ShowQuestion(), "question 4 is shown");
            Check.True(g.Engine.Restore(third), "back to question 3");
            Check.Equal(third.ToText(), StateOf(g.Engine), "exactly as it was");
            Check.Equal(3, g.Engine.QuestionNumber, "question 3 again");
            Check.Equal(2, g.Engine.CorrectAnswers, "two correct answers");
            Check.Equal(0, g.Engine.LevelPlayedFor(4), "question 4 has not been reached");

            // The end of the game taken back.
            var o = new Harness();
            o.AnswerCorrectly(14);
            o.Open();
            Check.True(o.Engine.LockAnswer(o.Right), "locked in");
            Check.True(o.Engine.Reveal(), "revealed");
            EngineSnapshot revealed = o.Engine.Capture();
            Check.True(o.Engine.Continue(), "the game ends");
            Check.Equal(1000000, o.Engine.Result.Prize, "won");
            Check.True(o.Engine.Restore(revealed), "back to the reveal");
            Check.True(o.Engine.Result == null, "there is no result yet");
            Check.Equal(QuestionStage.Revealed, o.Engine.Stage, "the answer is on show");
            Check.True(o.Engine.Continue(), "and the game can end again");
            Check.Equal(1000000, o.Engine.Result.Prize, "with the same prize");
        }

        [Test]
        public static void RestoreUndoesALifelineExactly()
        {
            // Ask a Friend, with the clock running.
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.Advance(4);
            EngineSnapshot running = h.Engine.Capture();
            Check.True(running.ClockWasRunning, "the clock was running");
            Check.True(h.Engine.UseAskAFriend(), "Ask a Friend");
            Check.True(h.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "it is spent");

            Check.True(h.Engine.Restore(running), "taken back");
            Check.Equal(running.ToText().Replace("clockRunning=yes", "clockRunning=no"), StateOf(h.Engine),
                "exactly the state before, but for the clock standing still");
            Check.False(h.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "Ask a Friend is back");
            Check.False(h.Engine.LifelinesClosed, "the lifelines are open");
            Check.Equal(QuestionStage.ClockRunning, h.Engine.Stage, "the question is in play");
            Check.False(h.Engine.Clock.IsRunning, "the clock is stopped");
            Check.True(h.Engine.ClockHeld, "it is held");
            Check.Equal(TimeSpan.FromSeconds(26), h.Engine.Clock.Remaining, "at the time it showed");
            h.Advance(10);
            Check.False(h.Engine.Tick(), "no time passes while it is held");
            Check.Equal(TimeSpan.FromSeconds(26), h.Engine.Clock.Remaining, "still 26 seconds");
            Check.True(h.Engine.CanUse(Lifeline.AskAFriend), "Ask a Friend can be used again");
            Check.True(h.Engine.CanLockAnswer(h.Right), "an answer can be entered");
            Check.True(h.Engine.ResumeClock(), "the clock is set going");
            Check.False(h.Engine.ClockHeld, "no longer held");
            h.Advance(1);
            Check.Equal(TimeSpan.FromSeconds(25), h.Engine.Clock.Remaining, "it runs on from 26 seconds");
            Check.False(h.Engine.ResumeClock(), "a running clock cannot be set going twice");

            // Pass.
            var p = new Harness();
            p.Open();
            EngineSnapshot beforePass = p.Engine.Capture();
            Check.True(p.Engine.UsePass(), "pass");
            Check.Equal(2, p.Engine.HotSeat.Seat, "the next player is in the Hot Seat");
            Check.True(p.Engine.Restore(beforePass), "taken back");
            Check.Equal(1, p.Engine.HotSeat.Seat, "the first player is back in the Hot Seat");
            Check.True(p.Engine.HotSeat.HasPass, "with the Pass in hand");
            Check.Sequence(new[] { 1, 2, 3, 4, 5, 6 }, p.Engine.Line.Select(c => c.Seat), "the line is as it was");
            Check.False(p.Engine.ForcedToAnswer, "nobody was handed the question");
            Check.True(p.Engine.PassedBy == null, "nobody passed");

            // Double Dip with a first answer already removed.
            var d = new Harness();
            d.AnswerCorrectly(5);
            d.Open();
            EngineSnapshot beforeDip = d.Engine.Capture();
            Check.True(d.Engine.UseDoubleDip(), "Double Dip");
            Check.True(d.Engine.LockAnswer(d.Wrong), "first answer");
            EngineSnapshot firstLocked = d.Engine.Capture();
            Check.True(d.Engine.Reveal(), "wrong");
            Check.Equal(d.Wrong, d.Engine.RemovedChoice.Value, "the choice is removed");
            Check.True(d.Engine.Restore(firstLocked), "the reveal is taken back");
            Check.Equal(firstLocked.ToText(), StateOf(d.Engine), "exactly as it was");
            Check.False(d.Engine.RemovedChoice.HasValue, "the choice is back on the board");
            Check.True(d.Engine.Restore(beforeDip), "the Double Dip is taken back");
            Check.False(d.Engine.IsTeamLifelineUsed(Lifeline.DoubleDip), "Double Dip is back");
            Check.False(d.Engine.DoubleDipUsedThisQuestion, "and not used on this question");

            // Ask the Audience and its votes.
            var a = new Harness();
            a.AnswerCorrectly(10);
            a.Open();
            Check.True(a.Engine.UseAskTheAudience(), "Ask the Audience");
            EngineSnapshot voting = a.Engine.Capture();
            Check.True(a.Engine.SetAudienceVotes(1, 2, 3, 4), "votes");
            Check.True(a.Engine.Restore(voting), "the votes are taken back");
            Check.True(a.Engine.AudienceVotes == null, "no votes");
            Check.True(a.Engine.AudiencePercentages == null, "no percentages");
            Check.Equal(QuestionStage.AudienceVoting, a.Engine.Stage, "the audience is voting");

            // The Second Chance.
            var s = new Harness();
            s.AnswerCorrectly(14);
            EngineSnapshot offered = s.Engine.Capture();
            Check.True(s.Engine.TakeSecondChance(), "taken");
            Check.Equal(2000000, s.Engine.QuestionValue, "played for the doubled amount");
            Check.True(s.Engine.Restore(offered), "taken back");
            Check.False(s.Engine.SecondChanceTaken, "not taken");
            Check.True(s.Engine.SecondChanceAvailable, "it can be offered again");
            Check.Equal(1000000, s.Engine.QuestionValue, "played for the top of the tree");
        }

        [Test]
        public static void RestoreKeepsWhatTheComputerChose()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.NextRandom = 2;
            Check.True(h.Engine.UseTrustTheComputer(), "Trust the Computer");
            Check.Equal(AnswerChoice.C, h.Engine.SelectedAnswer.Value, "the computer picked C");

            h.NextRandom = 3;
            Harness copy = Copy(h, "after Trust the Computer");
            copy.NextRandom = 0;
            Check.Equal(AnswerChoice.C, copy.Engine.SelectedAnswer.Value, "the pick comes back as it was");
            Check.True(copy.Engine.AnswerLockedByComputer, "locked by the computer");
            Check.False(copy.Engine.CanLockAnswer(AnswerChoice.A), "and cannot be changed");
            Check.False(copy.Engine.UseTrustTheComputer(), "nor picked again");
            Check.True(copy.Engine.IsTeamLifelineUsed(Lifeline.TrustTheComputer), "the lifeline is spent");

            EngineSnapshot picked = h.Engine.Capture();
            Check.True(h.Engine.Reveal(), "revealed");
            Check.True(h.Engine.Restore(picked), "the reveal is taken back");
            Check.Equal(AnswerChoice.C, h.Engine.SelectedAnswer.Value, "still C");
        }

        [Test]
        public static void RestoreBringsBackAClockThatHadRunOut()
        {
            // Captured in the instant between the clock reaching zero and the program noticing.
            var h = new Harness();
            h.AnswerCorrectly(10);
            h.Open();
            h.Advance(60);
            EngineSnapshot expired = h.Engine.Capture();
            Check.True(expired.ClockWasRunning, "the clock was still counted as running");
            Check.Equal(TimeSpan.Zero, expired.ClockRemaining, "with no time left");

            EngineSnapshot parsed;
            Check.True(EngineSnapshot.TryParse(expired.ToText(), out parsed), "read back");
            var copy = new Harness();
            Check.True(copy.Engine.Restore(parsed), "restored");
            Check.False(copy.Engine.CanResumeClock, "a clock with no time left cannot be set going");
            Check.True(copy.Engine.Tick(), "time is up at the next look at the clock");
            Check.Equal(QuestionStage.TimeUp, copy.Engine.Stage, "as in the original game");
            Check.True(h.Engine.Tick(), "the original notices too");
            SameGame(h.Engine, copy.Engine, "after time ran out");
        }

        [Test]
        public static void SnapshotKeepsNamesWhateverTheyContain()
        {
            var names = new[] { "A=B", "Two\nLines", "Back\\slash \\u0041", "\u65E5\u672C \u8A9E", "x\r\ny\u2028z", "  Padded  " };
            var engine = new GameEngine(Harness.MakeQuestions(), names);
            string text = engine.Capture().ToText();
            string plain = new Harness().Engine.Capture().ToText();
            Check.Equal(plain.Split('\n').Length, text.Split('\n').Length, "a name never adds a line");
            Check.Equal(
                plain.Count(c => c == '='),
                text.Count(c => c == '='),
                "nor a '='");

            EngineSnapshot parsed;
            Check.True(EngineSnapshot.TryParse(text, out parsed), "read back");
            Check.Sequence(engine.Contestants.Select(c => c.Name), parsed.ContestantNames, "the names in the snapshot");

            var fresh = new Harness();
            Check.True(fresh.Engine.Restore(parsed), "restored");
            Check.Sequence(
                new[] { "A=B", "Two\nLines", "Back\\slash \\u0041", "\u65E5\u672C \u8A9E", "x\r\ny\u2028z", "Padded" },
                fresh.Engine.Contestants.Select(c => c.Name),
                "the names in the engine");
            Check.Equal(text, StateOf(fresh.Engine), "and the same text again");
        }

        [Test]
        public static void SnapshotTextIsReadWithOtherLineEndings()
        {
            Harness h = AskAFriendOnQuestionSix();
            string text = StateOf(h.Engine);
            Check.True(text.StartsWith(EngineSnapshot.HeaderName + " " + EngineSnapshot.FormatVersion + "\r\n", StringComparison.Ordinal),
                "the first line carries the version");
            Check.True(text.EndsWith("\r\nend\r\n", StringComparison.Ordinal), "the last line closes the text");

            EngineSnapshot parsed;
            Check.True(EngineSnapshot.TryParse(text.Replace("\r\n", "\n"), out parsed), "plain line feeds");
            Check.Equal(text, parsed.ToText(), "the same state");
            Check.True(EngineSnapshot.TryParse("\uFEFF" + text, out parsed), "a byte order mark in front");
            Check.True(EngineSnapshot.TryParse(text + "\r\n\r\n", out parsed), "empty lines after the end");
            Check.True(EngineSnapshot.TryParse(text.Substring(0, text.Length - 2), out parsed), "no line break after the end");
        }

        private static Harness AskAFriendOnQuestionSix()
        {
            var h = new Harness();
            h.AnswerCorrectly(5);
            h.Open();
            h.Advance(4);
            Check.True(h.Engine.UseAskAFriend(), "Ask a Friend on question 6");
            return h;
        }

        /// <summary>The text with the value of one line replaced.</summary>
        private static string WithValue(string text, string key, string value)
        {
            int start = text.IndexOf("\r\n" + key + "=", StringComparison.Ordinal);
            Check.True(start >= 0, "the text has a line for " + key);
            start += 2;
            int end = text.IndexOf("\r\n", start, StringComparison.Ordinal);
            return text.Substring(0, start) + key + "=" + value + text.Substring(end);
        }

        private static void Refused(string text, string what)
        {
            EngineSnapshot parsed;
            Check.False(EngineSnapshot.TryParse(text, out parsed), "refused: " + what);
            Check.True(parsed == null, "no snapshot comes out: " + what);
        }

        [Test]
        public static void DamagedSnapshotTextsAreRefused()
        {
            Harness h = AskAFriendOnQuestionSix();
            string good = StateOf(h.Engine);
            EngineSnapshot parsed;
            Check.True(EngineSnapshot.TryParse(good, out parsed), "the undamaged text is accepted");

            Refused(null, "no text");
            Refused(string.Empty, "an empty text");
            Refused("hello", "some other text");
            Refused("\r\n\r\n", "empty lines only");
            Refused(good.Replace(EngineSnapshot.HeaderName + " 1", EngineSnapshot.HeaderName + " 2"), "another version");
            Refused(good.Replace(EngineSnapshot.HeaderName + " 1", EngineSnapshot.HeaderName), "no version");
            Refused(good.Substring(0, good.Length / 2), "cut in half");
            Refused(good.Substring(0, good.Length - "end\r\n".Length), "the last line missing");
            Refused(good.Replace("\r\nend\r\n", "\r\nextra=1\r\nend\r\n"), "a line too many");
            Refused(new string('x', 300000), "a very long text");

            // Every line is needed, and none may come twice.
            string[] lines = good.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                var without = lines.Where((line, index) => index != i);
                Refused(string.Join("\r\n", without) + "\r\n", "without the line " + lines[i]);

                var twice = lines.Take(i + 1).Concat(lines.Skip(i));
                Refused(string.Join("\r\n", twice) + "\r\n", "with twice the line " + lines[i]);
            }

            // Values that cannot be read.
            Refused(WithValue(good, "questionNumber", "six"), "a word for a number");
            Refused(WithValue(good, "questionNumber", "-6"), "a negative number");
            Refused(WithValue(good, "questionNumber", "+6"), "a number with a sign");
            Refused(WithValue(good, "questionNumber", " 6"), "a number with a space");
            Refused(WithValue(good, "questionNumber", "6.0"), "a number with a decimal point");
            Refused(WithValue(good, "questionNumber", "99999999999999999999999"), "a number far too large");
            Refused(WithValue(good, "stage", "Bogus"), "an unknown stage");
            Refused(WithValue(good, "stage", "4"), "a stage by number");
            Refused(WithValue(good, "stage", "askafriendpaused"), "a stage in other letters");
            Refused(WithValue(good, "clockRunning", "maybe"), "neither yes nor no");
            Refused(WithValue(good, "player1.hasPass", "1"), "a flag by number");
            Refused(WithValue(good, "selectedAnswer", "E"), "a choice that does not exist");
            Refused(WithValue(good, "usedTeamLifelines", "AskAFriend,Bogus"), "an unknown lifeline");
            Refused(WithValue(good, "player1.name", "Bad\\q"), "a name with a broken escape");
            Refused(WithValue(good, "player1.name", "Bad\\u00"), "a name with a short escape");
            Refused(WithValue(good, "player1.name", "Bad\\"), "a name ending in a lone backslash");

            // Values out of range.
            Refused(WithValue(good, "questions", "14"), "another number of questions");
            Refused(WithValue(good, "questionNumber", "0"), "question 0");
            Refused(WithValue(good, "questionNumber", "16"), "question 16");
            Refused(WithValue(good, "line", "1,2,3,4,5,7"), "seat 7");
            Refused(WithValue(good, "line", "0,2,3,4,5,6"), "seat 0");
            Refused(WithValue(good, "line", "1,2,3,4,5,6,1"), "seven in the line");
            Refused(WithValue(good, "clockTicks", "99999999999"), "more time than the question allows");
            Refused(WithValue(good, "resumeSeconds", "45"), "a restart above the question's time");
            Refused(WithValue(good, "resumeSeconds", "0"), "a restart at 0 seconds");
            Refused(WithValue(good, "resumeSeconds", "20"), "a restart off the 15 second marks");
            Refused(WithValue(good, "player1.name", string.Empty), "a player without a name");
            Refused(WithValue(good, "player1.name", "   "), "a name of spaces");
            Refused(WithValue(good, "outcomes", "Correct,Correct,Correct,Correct,Correct"), "too few outcomes");
            Refused(WithValue(good, "levelsPlayed", "1,2,3,4,5,6"), "too few levels");

            // Values that do not fit together.
            Refused(WithValue(good, "questionNumber", "7"), "a question number that the answers so far do not reach");
            Refused(WithValue(good, "questionNumber", "5"), "a question number behind the answers so far");
            Refused(WithValue(good, "stage", "Hidden"), "a lifeline in use on a question not yet shown");
            Refused(WithValue(good, "stage", "GameOver"), "a game over without a result");
            Refused(WithValue(good, "stage", "Revealed"), "a reveal without an outcome");
            Refused(WithValue(good, "stage", "AnswerLocked"), "a locked answer without an answer");
            Refused(WithValue(good, "stage", "AudienceVoting"), "the audience voting on question 6");
            Refused(WithValue(good, "stage", "DoubleDipFirstGuess"), "a Double Dip that was not used");
            Refused(WithValue(good, "stage", "PassHandover"), "a handover without a Pass");
            Refused(WithValue(good, "correctAnswers", "6"), "more correct answers than the questions show");
            Refused(WithValue(good, "eliminations", "1"), "a knockout no question shows");
            Refused(WithValue(good, "questionLevel", "7"), "a level that does not follow from the answers");
            Refused(WithValue(good, "levelsPlayed", "2,2,3,4,5,6,0,0,0,0,0,0,0,0,0"), "levels that do not follow from the answers");
            Refused(WithValue(good, "outcome", "Correct"), "an outcome while the question is open");
            Refused(WithValue(good, "newPlayerThisQuestion", "yes"), "a new player after a correct answer");
            Refused(WithValue(good, "line", "1,1,3,4,5,6"), "a player twice in the line");
            Refused(WithValue(good, "line", "1,2,3,4,5"), "a player missing from the line");
            Refused(WithValue(good, "line", string.Empty), "nobody in the line");
            Refused(WithValue(good, "player2.outOnQuestion", "3"), "a knockout on a question answered correctly");
            Refused(WithValue(good, "usedTeamLifelines", string.Empty), "Ask a Friend in use but not spent");
            Refused(WithValue(good, "usedTeamLifelines", "Pass"), "Pass among the team lifelines");
            Refused(WithValue(good, "usedTeamLifelines", "AskAFriend,AskAFriend"), "a lifeline spent twice");
            Refused(WithValue(good, "usedTeamLifelines", "AskAFriend,AskTheAudience"), "Ask the Audience spent before question 11");
            Refused(WithValue(good, "lifelinesClosed", "no"), "Ask a Friend without closing the lifelines");
            Refused(WithValue(good, "clockRunning", "yes"), "a running clock while Ask a Friend holds it");
            Refused(WithValue(good, "selectedAnswer", "A"), "an answer while Ask a Friend is on");
            Refused(WithValue(good, "removedChoice", "B"), "a removed choice without Double Dip");
            Refused(WithValue(good, "answerLockedByComputer", "yes"), "a computer answer without Trust the Computer");
            Refused(WithValue(good, "doubleDipUsedThisQuestion", "yes"), "Double Dip used but not spent");
            Refused(WithValue(good, "audienceUsedThisQuestion", "yes"), "the audience asked but the lifeline not spent");
            Refused(WithValue(good, "audienceVotes", "1,2,3,4"), "votes without Ask the Audience");
            Refused(WithValue(good, "forcedToAnswer", "yes"), "handed the question by nobody");
            Refused(WithValue(good, "passedBy", "2"), "a Pass nobody was handed");
            Refused(WithValue(good, "secondChanceTaken", "yes"), "the Second Chance before Question 15");
            Refused(WithValue(good, "secondChanceValue", "1000000"), "a Second Chance amount without the Second Chance");
            Refused(WithValue(good, "resultReason", "FinalQuestionCorrect"), "a result while the game is on");
            Refused(WithValue(good, "resultPrize", "1000000"), "a prize while the game is on");
            Refused(WithValue(good, "resultPlayer", "1"), "a winner while the game is on");

            // A Pass that does not fit.
            var p = new Harness();
            p.Open();
            Check.True(p.Engine.UsePass(), "pass on question 1");
            string passed = StateOf(p.Engine);
            Check.True(EngineSnapshot.TryParse(passed, out parsed), "the undamaged text is accepted");
            Refused(WithValue(passed, "passedBy", "2"), "passed by the player now in the Hot Seat");
            Refused(WithValue(passed, "passedBy", "7"), "passed by seat 7");
            Refused(WithValue(passed, "player1.hasPass", "yes"), "passed and still holding the Pass");
            Refused(WithValue(passed, "forcedToAnswer", "no"), "a handover without being handed the question");
        }

        [Test]
        public static void SnapshotWithAnotherPrizeIsNotRestored()
        {
            var h = new Harness();
            h.AnswerCorrectly(15);
            Check.Equal(QuestionStage.GameOver, h.Engine.Stage, "the game is over");
            string good = StateOf(h.Engine);
            Check.Contains("\r\nresultPrize=1000000\r\n", good, "the prize is in the text");

            EngineSnapshot parsed;
            foreach (string prize in new[] { "2000000", "1000", "0", "999999" })
            {
                string changed = WithValue(good, "resultPrize", prize);
                if (!EngineSnapshot.TryParse(changed, out parsed))
                {
                    continue;
                }

                var fresh = new Harness();
                fresh.Open();
                string before = StateOf(fresh.Engine);
                Check.False(fresh.Engine.Restore(parsed), "a prize of " + prize + " is not the engine's prize");
                Check.Equal(before, StateOf(fresh.Engine), "and the engine is left as it was");
            }

            // Changing the Second Chance or the result to make the prize fit is refused as well.
            Refused(WithValue(WithValue(good, "secondChanceTaken", "yes"), "secondChanceValue", "1000000"),
                "a Second Chance amount that the money tree did not offer");
            Refused(WithValue(good, "resultReason", "FinalQuestionMissed"), "an ending that does not match the answer");
            Refused(WithValue(good, "resultPlayer", "2"), "a winner who was not in the Hot Seat");

            var other = new Harness();
            Check.False(other.Engine.Restore(null), "no snapshot, nothing restored");
            Check.True(EngineSnapshot.TryParse(good, out parsed), "the undamaged text is accepted");
            Check.True(other.Engine.Restore(parsed), "and restored");
            Check.Equal(1000000, other.Engine.Result.Prize, "with the prize the engine worked out");
            Check.Equal(1, other.Engine.Result.Player.Seat, "for the player who won it");
        }

        [Test]
        public static void RandomlyDamagedSnapshotTextsNeverBreakAGame()
        {
            // Texts from different moments of a game.
            var texts = new List<string>();
            var h = new Harness();
            var walk = new Random(7);
            for (int step = 0; step < 1500 && h.Engine.Stage != QuestionStage.GameOver; step++)
            {
                h.Engine.Tick();
                texts.Add(StateOf(h.Engine));
                List<Func<Harness, bool>> moves = LegalMoves(h, walk);
                h.NextRandom = walk.Next(4);
                moves[walk.Next(moves.Count)](h);
            }

            texts.Add(StateOf(h.Engine));

            const string Letters = "0123456789-,=.\\ \r\nyesnoABCDabcdtrueNP";
            var random = new Random(20261223);
            int accepted = 0;
            for (int round = 0; round < 3000; round++)
            {
                string text = texts[random.Next(texts.Count)];
                var changed = new System.Text.StringBuilder(text);
                int changes = 1 + random.Next(3);
                for (int i = 0; i < changes; i++)
                {
                    int at = random.Next(changed.Length);
                    switch (random.Next(3))
                    {
                        case 0:
                            changed[at] = Letters[random.Next(Letters.Length)];
                            break;
                        case 1:
                            changed.Remove(at, Math.Min(1 + random.Next(4), changed.Length - at));
                            break;
                        default:
                            changed.Insert(at, Letters[random.Next(Letters.Length)]);
                            break;
                    }
                }

                // Whatever comes out, reading it must not fail; and what is accepted must be a game that
                // can be played on to its end without anything going wrong.
                EngineSnapshot parsed;
                if (!EngineSnapshot.TryParse(changed.ToString(), out parsed))
                {
                    continue;
                }

                var g = new Harness();
                if (!g.Engine.Restore(parsed))
                {
                    continue;
                }

                accepted++;
                EngineSnapshot again;
                Check.True(EngineSnapshot.TryParse(StateOf(g.Engine), out again), "round " + round + ": the restored game can be saved again");
                for (int step = 0; step < 1500 && g.Engine.Stage != QuestionStage.GameOver; step++)
                {
                    g.Advance(0.5);
                    g.Engine.Tick();
                    List<Func<Harness, bool>> moves = LegalMoves(g, random);
                    Check.True(moves.Count > 0, "round " + round + ": the restored game can be played on");
                    g.NextRandom = random.Next(4);
                    moves[random.Next(moves.Count)](g);
                }

                Describe(g.Engine);
            }

            Check.True(accepted < 3000, "damage is noticed");
        }
    }
}
