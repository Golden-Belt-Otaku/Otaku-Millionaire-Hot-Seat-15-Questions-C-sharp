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
    }
}
