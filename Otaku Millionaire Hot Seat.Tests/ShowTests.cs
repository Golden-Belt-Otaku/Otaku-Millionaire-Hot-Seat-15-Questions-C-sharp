using System;
using System.Collections.Generic;
using System.Linq;
using Otaku_Millionaire_Hot_Seat.Audio;
using Otaku_Millionaire_Hot_Seat.Game;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.Tests
{
    /// <summary>An audio player that plays nothing and writes down what it was asked to play.</summary>
    internal sealed class Recorder : IAudioPlayer
    {
        public readonly List<string> Log = new List<string>();
        public TimeSpan Length = TimeSpan.FromSeconds(3);

        public string NowPlaying { get; private set; }

        public bool IsLooping { get; private set; }

        public bool Muted { get; set; }

        public string Last
        {
            get { return Log.Count == 0 ? null : Log[Log.Count - 1]; }
        }

        public void Play(string soundName, bool loop)
        {
            NowPlaying = soundName;
            IsLooping = loop;
            Log.Add(loop ? soundName + " (loop)" : soundName);
        }

        public void Stop()
        {
            NowPlaying = null;
            IsLooping = false;
            Log.Add("(stop)");
        }

        public TimeSpan DurationOf(string soundName)
        {
            return Length;
        }

        public bool IsAvailable(string soundName)
        {
            return true;
        }
    }

    /// <summary>Drives a <see cref="ShowController"/> the way the host's screen does, with a hand-cranked clock.</summary>
    internal sealed class Studio
    {
        public TimeSpan Now = TimeSpan.Zero;
        public int NextRandom;
        public readonly Recorder Audio = new Recorder();
        public readonly ShowController Show;

        public Studio()
        {
            Show = new ShowController(Harness.MakeQuestions(), null, Audio, () => Now, count => NextRandom % count);
        }

        /// <summary>A studio whose show is resumed from a saved one, at the given time.</summary>
        public Studio(SavedShow saved, TimeSpan now)
        {
            Now = now;
            Show = ShowController.Resume(saved, Audio, () => Now, count => NextRandom % count);
        }

        public GameEngine Engine
        {
            get { return Show.Engine; }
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

        /// <summary>Lets time pass and gives the controller its tick.</summary>
        public void Wait(double seconds)
        {
            Now += TimeSpan.FromSeconds(seconds);
            Show.Tick();
        }

        /// <summary>Clicks the main button, which must be enabled and carry the expected caption.</summary>
        public void Click(string expectedCaption)
        {
            HostView host = Show.Host;
            Check.Equal(expectedCaption, host.StepCaption, "main button caption");
            Check.True(host.StepEnabled, "main button '" + expectedCaption + "' enabled");
            Show.Advance();
        }

        /// <summary>Clicks the main button (waiting whenever it is disabled) until the condition holds.</summary>
        public void ClickUntil(Func<bool> done, string what)
        {
            for (int i = 0; i < 400; i++)
            {
                if (done())
                {
                    return;
                }

                if (Show.Host.StepEnabled && !Show.Host.NeedsAudienceVotes)
                {
                    Show.Advance();
                }
                else
                {
                    Wait(1);
                }
            }

            throw new InvalidOperationException("Never reached: " + what + " (button '" + Show.Host.StepCaption + "')");
        }

        public bool AtQuestionStart
        {
            get { return Show.Phase == ShowPhase.Question && Show.Host.StepCaption == "Show Question"; }
        }

        /// <summary>From the start of the program to Question 1, ready to be shown.</summary>
        public void ToFirstQuestion()
        {
            ClickUntil(() => AtQuestionStart, "question 1");
        }

        /// <summary>From a revealed question to the next question (or the end of the game).</summary>
        public void ToNextQuestion()
        {
            ClickUntil(() => AtQuestionStart || Show.Phase == ShowPhase.Winnings, "the next question");
        }

        public void Open()
        {
            Click("Show Question");
            Click("Show Choices");
        }

        /// <summary>Reveals a locked answer, going through the break that Question 10 has before its reveal.</summary>
        public void RevealLocked()
        {
            if (Engine.QuestionNumber == 10)
            {
                Click("Go To Break");
                Click("Back From Break");
            }

            Click("Reveal Answer");
        }

        public void Play(bool correctly)
        {
            Open();
            Show.ChooseAnswer(correctly ? Right : Wrong);
            RevealLocked();
        }

        public void PlayAndMoveOn(bool correctly)
        {
            Play(correctly);
            ToNextQuestion();
        }

        public HostLifelineView HostLifeline(Lifeline lifeline)
        {
            return Show.Host.Lifelines.Single(l => l.Lifeline == lifeline);
        }
    }

    public static class ShowTests
    {
        [Test]
        public static void OpeningAndLevelOnePresentationFollowTheOriginalOrder()
        {
            var s = new Studio();
            Check.Equal(ShowPhase.Opening, s.Show.Phase, "starts in the opening");
            Check.Equal(PlayerScene.Logo, s.Show.Player.Scene, "logo on the player screen");
            Check.Equal("Opening Screen", s.Show.Host.Title, "title");

            s.Click("Enter Host");
            Check.Equal(SoundNames.OpeningTheme, s.Audio.Last, "opening theme");
            Check.Equal("Enter Host", s.Show.Host.Title, "title after the theme starts");
            s.Click("Introduce Contestants");
            Check.Equal(SoundNames.ContestantIntro, s.Audio.Last, "contestant intro");
            s.Click("First Player In");
            Check.Equal(SoundNames.NextPlayerIn, s.Audio.Last, "first player in");
            s.Click("Show Level 1 Money Tree");

            Check.Equal(ShowPhase.LevelIntro, s.Show.Phase, "money tree screen");
            Check.Equal("Level 1 Money Tree", s.Show.Host.Title, "title");
            Check.Equal(PlayerScene.MoneyTree, s.Show.Player.Scene, "scene");
            Check.False(s.Show.Player.TreeVisible, "player screen is empty at first");

            s.Click("Show Money Tree");
            Check.True(s.Show.Player.TreeVisible, "tree shown");
            Check.Equal("¥1,000,000", s.Show.Player.Rungs[14].Amount, "top amount");
            Check.True(s.Show.Player.Rungs[4].Bold && s.Show.Player.Rungs[14].Bold, "¥1,000 and the top are bold");

            s.Click("Start Money Tree");
            Check.False(s.Show.Host.StepEnabled, "button disabled during the animation");
            s.Wait(1);
            Check.Equal(RungColor.Won, s.Show.Player.Rungs[0].Color, "first amount lit after one second");
            Check.Equal(RungColor.Plain, s.Show.Player.Rungs[1].Color, "second amount not yet");
            s.Wait(14);
            Check.True(s.Show.Player.Rungs.All(r => r.Color == RungColor.Won), "all fifteen lit after fifteen seconds");
            s.Wait(1);
            Check.Equal(RungColor.Orange, s.Show.Player.Rungs[14].Color, "top amount flashes");
            s.Wait(1);
            Check.Equal(RungColor.Won, s.Show.Player.Rungs[14].Color, "and back");
            s.Wait(14);
            Check.True(s.Show.Player.Rungs.All(r => r.Color == RungColor.Plain), "colours reset when the animation ends");

            s.Click("Show Topics");
            Check.True(s.Show.Player.TopicsVisible, "topics");
            Check.Equal("Topic 7", s.Show.Player.Rungs[6].Topic, "topic of question 7");
            s.Click("Hide Topics");
            Check.False(s.Show.Player.TopicsVisible, "amounts again");

            s.Click("Show Lifelines");
            Check.True(s.Show.Player.PassIcon, "pass icon");
            s.Click("Show Lifelines");
            Check.Equal(RungColor.Yellow, s.Show.Player.Rungs[5].Color, "¥1,500 yellow");
            Check.Equal(RungColor.Plain, s.Show.Player.Rungs[4].Color, "¥1,000 plain");
            s.Click("Show Lifelines");
            Check.True(s.Show.Player.AskAFriendIcon, "ask a friend icon");
            s.Click("Show Lifelines");
            Check.True(s.Show.Player.TrustTheComputerIcon, "trust icon");
            s.Click("Show Lifelines");
            Check.True(s.Show.Player.DoubleDipIcon, "double dip icon");
            s.Click("Show Lifelines");
            Check.Equal(RungColor.Orange, s.Show.Player.Rungs[10].Color, "¥20,000 orange");
            Check.Equal(RungColor.Yellow, s.Show.Player.Rungs[9].Color, "¥10,000 still yellow");
            s.Click("Show Lifelines");
            Check.True(s.Show.Player.AskTheAudienceIcon && !s.Show.Player.PassIcon, "ask the audience replaces pass");
            s.Click("Show Lifelines");
            Check.Equal(RungColor.Gold, s.Show.Player.Rungs[14].Color, "top amount gold");
            s.Click("Show Lifelines");
            Check.False(
                s.Show.Player.AskAFriendIcon || s.Show.Player.TrustTheComputerIcon || s.Show.Player.DoubleDipIcon
                || s.Show.Player.AskTheAudienceIcon,
                "lifelines put away");
            Check.False(s.Show.Host.DetailVisible, "general rules not yet");
            s.Click("Show Lifelines");
            Check.True(s.Show.Host.DetailVisible, "general rules");
            Check.False(s.Show.Host.RulesVisible, "level rules not yet");
            s.Click("Show Lifelines");
            Check.True(s.Show.Host.RulesVisible, "level rules");
            Check.True(s.Show.Player.PassIcon, "pass handed out");
            Check.True(s.Show.Player.Rungs.All(r => r.Color == RungColor.Plain), "tree reset");

            s.Click("Start Game");
            Check.Equal(ShowPhase.Question, s.Show.Phase, "question 1");
            Check.Equal(SoundNames.StartGame, s.Audio.Last, "start game sting");
            Check.Equal("Question 01", s.Show.Host.Title, "title");
            Check.Equal(PlayerScene.Question, s.Show.Player.Scene, "scene");
            Check.Equal("¥100", s.Show.Player.QuestionValue, "value");
            Check.Equal("15.0", s.Show.Player.Clock, "clock");
            Check.False(s.Show.Player.QuestionVisible, "question hidden");
        }

        [Test]
        public static void APerfectShowEndsWithTheMillion()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int question = 1; question <= 15; question++)
            {
                Check.Equal(question, s.Engine.QuestionNumber, "question number");
                Check.Equal(MoneyTree.FormatLevel(question), s.Show.Player.QuestionValue, "value of question " + question);
                s.PlayAndMoveOn(true);
            }

            Check.Equal(ShowPhase.Winnings, s.Show.Phase, "winnings");
            Check.Equal(PlayerScene.Winnings, s.Show.Player.Scene, "scene");
            Check.Equal("¥1,000,000", s.Show.Player.AmountWon, "player screen amount");
            Check.Equal("¥1,000,000", s.Show.Host.AmountWon, "host amount");
            Check.Equal("Total Prize Won", s.Show.Player.PrizeCaption, "caption");
            Check.Contains("Player 1", s.Show.Host.Result, "winner");

            string log = string.Join(" | ", s.Audio.Log);
            string[] expectedInOrder =
            {
                "OpeningTheme", "contestentIntro", "Next Player In", "StartGame", "Level1QuestionMusic (loop)",
                "Level1Correct", "Level1QuestionMusic (loop)", "OneThousandYenWon", "FirstandThirdAdBreaksStart",
                "FirstAdBreakEnd", "LevelTransitionMusic", "LevelTransitionMusic", "Question6", "Question6Final",
                "Question6Correct", "QuestionTransitionMusic", "Question7", "Question10Final", "SecondAdBreaksStart",
                "SecondAdBreakEnd", "Question10Correct", "Three Beeps", "Battle Royle Intro (loop)", "LevelTransitionMusic",
                "Question11", "Question11Final", "Question11Correct", "QuestionTransitionMusic", "Questions14and15",
                "Questions14and15FinalAnswer", "Question14Correct", "FirstandThirdAdBreaksStart",
                "FinalAndSecondChanceIntro", "QuestionTransitionMusic", "Question15MillionYenQuestion",
                "Question15MillionYenFinalAnswer", "MilllionYenWin", "End of Game (loop)"
            };
            int from = 0;
            foreach (string name in expectedInOrder)
            {
                int at = s.Audio.Log.IndexOf(name, from);
                Check.True(at >= 0, "sound '" + name + "' in order; log: " + log);
                from = at + 1;
            }

            Check.False(s.Audio.Log.Contains("Next Player In (loop)"), "stings never loop");
            Check.Equal(1, s.Audio.Log.Count(n => n == "OneThousandYenWon"), "safe haven sting once");
        }

        [Test]
        public static void AKnockoutBringsTheNextPlayerInAndTheLadderStays()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            s.Play(false);

            Check.Equal(AnswerMark.Incorrect, s.Show.Host.Mark, "host mark");
            Check.Equal("5", s.Show.Host.PlayersRemaining, "players left");
            Check.Equal("¥250,000", s.Show.Host.TopPrize, "top prize dropped");
            Check.Equal("14", s.Show.Host.QuestionsRemaining, "questions left");
            Check.Equal(SoundNames.Level1Wrong, s.Audio.Last, "wrong sting");
            Check.Equal(ChoiceState.Correct, s.Show.Player.Choices[(int)s.Right].State, "right answer shown to the players");

            s.Click("Next Player In");
            Check.Equal("Player 2", s.Show.Host.HotSeat, "next player in the hot seat");
            Check.Contains("Player 1 (Question 1)", s.Show.Host.Out, "who is out");
            Check.Equal("Level1QuestionMusic (loop)", s.Audio.Last, "level 1 music starts again");
            Check.False(s.Show.Player.QuestionVisible, "question cleared");
            Check.True(s.Show.Player.Choices.All(c => !c.Visible), "choices cleared");
            Check.Equal("Topic 1", s.Show.Player.Topic, "old topic stays until the next question opens");
            Check.Equal("¥150,000", s.Show.Host.AmountAtRisk, "amount at risk for the new player");

            int played = s.Audio.Log.Count;
            s.Click("Next Question");
            Check.Equal(played, s.Audio.Log.Count, "the music keeps running into the next question");
            Check.Equal(2, s.Engine.QuestionNumber, "question 2");
            Check.Equal("¥100", s.Show.Player.QuestionValue, "question 2 is played for ¥100 again");
            Check.Equal("Topic 2", s.Show.Player.Topic, "new topic");
            Check.Equal("Question 02", s.Show.Host.Title, "title");
            Check.True(s.Show.Player.PassIcon, "player 2 holds a pass");
        }

        [Test]
        public static void WhenEverybodyIsOutEarlyNothingIsWon()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(false);
            }

            Check.Equal(6, s.Engine.QuestionNumber, "question 6");
            Check.Equal("1", s.Show.Host.PlayersRemaining, "one player left");
            Check.Equal("¥10,000", s.Show.Host.AmountAtRisk, "everything at risk");
            Check.False(s.Show.Player.PassIcon, "the last player cannot pass");
            s.Play(false);
            s.Click("Show Winnings");

            Check.Equal(ShowPhase.Winnings, s.Show.Phase, "winnings");
            Check.Equal("¥0", s.Show.Player.AmountWon, "nothing won");
            Check.Equal("End of Game (loop)", s.Audio.Last, "end music");
            Check.Contains("No prize", s.Show.Host.Result, "result text");
        }

        [Test]
        public static void TheHostSeesTheRightAnswerOnlyOnceAWrongOneIsLocked()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            s.Open();
            Check.True(s.Show.Host.Choices.All(c => c.State == ChoiceState.Normal), "nothing marked while the clock runs");
            Check.Equal(AnswerMark.None, s.Show.Host.Mark, "no mark yet");
            Check.False(s.Show.Host.StepEnabled, "reveal disabled while the clock runs");

            s.Show.ChooseAnswer(s.Wrong);
            Check.Equal(AnswerMark.Incorrect, s.Show.Host.Mark, "host is told it is wrong");
            Check.Equal(ChoiceState.Locked, s.Show.Host.Choices[(int)s.Wrong].State, "locked answer orange for the host");
            Check.Equal(ChoiceState.Correct, s.Show.Host.Choices[(int)s.Right].State, "host sees the right answer");
            Check.Equal(ChoiceState.Locked, s.Show.Player.Choices[(int)s.Wrong].State, "locked answer orange for the players");
            Check.Equal(ChoiceState.Normal, s.Show.Player.Choices[(int)s.Right].State, "players do not see the right answer yet");

            s.Show.ChooseAnswer(s.Right);
            Check.Equal(AnswerMark.Correct, s.Show.Host.Mark, "a mis-click can be corrected before the reveal");
            s.Click("Reveal Answer");
            Check.Equal(ChoiceState.Correct, s.Show.Player.Choices[(int)s.Right].State, "revealed");
            Check.True(s.Show.Host.QuestionValueWon, "value won");
            Check.False(s.Show.Host.Choices.Any(c => c.Enabled), "choices closed after the reveal");
        }

        [Test]
        public static void PassHandsOverInLevelOneAndIsForcedWhenTimeRunsOut()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            s.Open();
            Check.True(s.HostLifeline(Lifeline.Pass).Enabled, "pass can be used");
            int played = s.Audio.Log.Count;

            s.Wait(15.5);
            Check.Equal("Use Pass", s.Show.Host.StepCaption, "time is up and the pass must be used");
            Check.Equal("0.0", s.Show.Player.Clock, "clock at zero");
            Check.Equal(ClockColor.Red, s.Show.Player.ClockColor, "red clock");
            s.Click("Use Pass");

            Check.Equal("Player 2", s.Show.Host.HotSeat, "question moves to player 2");
            Check.Equal("15.0", s.Show.Player.Clock, "full clock again");
            Check.Equal(ClockColor.Normal, s.Show.Player.ClockColor, "clock colour reset");
            Check.False(s.Show.Player.PassIcon, "players lose the pass icon");
            Check.True(s.HostLifeline(Lifeline.Pass).Visible, "host keeps it for the second click");
            Check.True(s.Show.Player.Choices.All(c => !c.Visible), "choices hidden during the handover");
            Check.True(s.Show.Host.Choices.All(c => c.Visible), "host still sees them");
            Check.True(s.Show.Player.QuestionVisible, "question stays");

            s.Show.UseLifeline(Lifeline.Pass);
            Check.Equal(QuestionStage.ClockRunning, s.Engine.Stage, "second click restarts the clock");
            Check.True(s.Show.Player.Choices.All(c => c.Visible), "choices back");
            Check.False(s.HostLifeline(Lifeline.Pass).Visible, "pass gone for this question");
            Check.Equal(played, s.Audio.Log.Count, "level 1 has no pass sounds");

            s.Wait(15.5);
            Check.Equal("Reveal Answer", s.Show.Host.StepCaption, "second time-out cannot be passed");
            Check.Equal(AnswerMark.Incorrect, s.Show.Host.Mark, "marked wrong");
            s.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.TimedOut, s.Engine.Outcome, "timed out");
            Check.Equal(5, s.Engine.PlayersRemaining, "player 2 is out");
        }

        [Test]
        public static void LevelTwoLifelinesUseTheirMusicAndTheShortClockMusic()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(6, s.Engine.QuestionNumber, "question 6");
            Check.True(
                s.Show.Player.PassIcon && s.Show.Player.AskAFriendIcon && s.Show.Player.TrustTheComputerIcon
                && s.Show.Player.DoubleDipIcon && !s.Show.Player.AskTheAudienceIcon,
                "four lifelines at the start of level 2");
            s.Open();
            Check.Equal("Question6", s.Audio.Last, "clock music");

            s.Wait(20);
            s.Show.UseLifeline(Lifeline.AskAFriend);
            Check.Equal("AskAFriend", s.Audio.Last, "ask a friend music");
            Check.Equal("15.0", s.Show.Player.Clock, "ten seconds left become fifteen");
            Check.False(
                s.Show.Player.PassIcon || s.Show.Player.TrustTheComputerIcon || s.Show.Player.DoubleDipIcon,
                "no other lifeline after ask a friend");
            s.Click("Restart Clock");
            Check.Equal("Question6.15", s.Audio.Last, "fifteen second clock music");
            Check.False(s.Show.Player.AskAFriendIcon, "ask a friend is spent");
            s.Show.ChooseAnswer(s.Right);
            Check.Equal("Question6Final", s.Audio.Last, "final answer music");
            s.Click("Reveal Answer");
            s.ToNextQuestion();

            // Question 7: Pass, after which Double Dip is not offered to the next player.
            s.Open();
            s.Show.UseLifeline(Lifeline.Pass);
            Check.Equal("Next Player In", s.Audio.Last, "pass plays next player in");
            s.Click("Restart Clock");
            Check.Equal("Question7", s.Audio.Last, "full clock music after a pass");
            Check.False(s.Show.Player.DoubleDipIcon, "no double dip on a passed question");
            Check.True(s.Show.Player.TrustTheComputerIcon, "trust the computer stays");
            s.NextRandom = (int)s.Wrong;
            s.Show.UseLifeline(Lifeline.TrustTheComputer);
            Check.Equal("Question7Final", s.Audio.Last, "the computer's answer is final");
            Check.Equal(s.Wrong, s.Engine.SelectedAnswer.Value, "the computer's pick");
            Check.False(s.Show.Host.Choices.Any(c => c.Enabled), "the pick cannot be changed");
            s.Click("Reveal Answer");
            Check.Equal("Question7Wrong", s.Audio.Last, "wrong sting");
            s.Click("Next Player In");
            Check.Equal("Next Player In", s.Audio.Last, "next player in");
            s.Click("Next Question");
            Check.Equal("QuestionTransitionMusic", s.Audio.Last, "transition music");

            // Question 8: Double Dip with a wrong first answer.
            Check.True(s.Show.Player.DoubleDipIcon, "double dip is back");
            s.Open();
            s.Wait(4);
            s.Show.UseLifeline(Lifeline.DoubleDip);
            Check.Equal("DoubleDipLifelineFirstGuess", s.Audio.Last, "double dip music");
            Check.Equal("30.0", s.Show.Player.Clock, "twenty-six seconds become thirty");
            AnswerChoice first = s.Wrong;
            s.Show.ChooseAnswer(first);
            Check.Equal("DoubleDipFinalAnswer", s.Audio.Last, "first answer music");
            Check.Equal(AnswerMark.Incorrect, s.Show.Host.Mark, "host is told");
            Check.True(s.Show.Host.Choices.All(c => c.State != ChoiceState.Correct), "but not shown the right answer");
            s.Click("Reveal First Answer");
            Check.Equal("DoubleDipSecondChance", s.Audio.Last, "second chance music");
            Check.False(s.Show.Player.Choices[(int)first].Visible, "wrong answer removed for the players");
            Check.False(s.Show.Host.Choices[(int)first].Visible, "and for the host");
            s.Click("Restart Clock");
            Check.Equal("Question8", s.Audio.Last, "full clock music at thirty seconds");
            Check.Equal(AnswerMark.None, s.Show.Host.Mark, "mark cleared");
            s.Show.ChooseAnswer(s.Right);
            Check.Equal("Question8Final", s.Audio.Last, "final answer music");
            s.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, s.Engine.Outcome, "second answer right");
        }

        [Test]
        public static void QuestionTenAlwaysHasItsBreakBeforeAnAnswerIsRevealed()
        {
            // A Double Dip whose first answer is right: the break still comes before that answer is revealed.
            var right = new Studio();
            right.ToFirstQuestion();
            for (int i = 0; i < 9; i++)
            {
                right.PlayAndMoveOn(true);
            }

            Check.Equal(10, right.Engine.QuestionNumber, "question 10");
            right.Open();
            right.Show.UseLifeline(Lifeline.DoubleDip);
            right.Show.ChooseAnswer(right.Right);
            right.Click("Go To Break");
            Check.Equal("SecondAdBreaksStart", right.Audio.Last, "into the break");
            right.Show.UseLifeline(Lifeline.DoubleDip);
            Check.Equal("SecondAdBreakEnd", right.Audio.Last, "the icon does what the main button offers");
            Check.Equal(QuestionStage.DoubleDipFirstLocked, right.Engine.Stage, "nothing revealed during the break");
            right.Click("Reveal First Answer");
            Check.Equal(QuestionOutcome.Correct, right.Engine.Outcome, "first answer was right");
            Check.Equal("Question10Correct", right.Audio.Last, "the ¥10,000 sting");
            right.Click("Show Level 3 Money Tree");

            // A Double Dip whose first answer is wrong: one break, before the first answer; none before the second.
            var wrong = new Studio();
            wrong.ToFirstQuestion();
            for (int i = 0; i < 9; i++)
            {
                wrong.PlayAndMoveOn(true);
            }

            wrong.Open();
            wrong.Show.UseLifeline(Lifeline.DoubleDip);
            wrong.Show.ChooseAnswer(wrong.Wrong);
            wrong.Click("Go To Break");
            wrong.Click("Back From Break");
            wrong.Click("Reveal First Answer");
            Check.Equal("DoubleDipSecondChance", wrong.Audio.Last, "second chance");
            wrong.Click("Restart Clock");
            wrong.Show.ChooseAnswer(wrong.Right);
            wrong.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, wrong.Engine.Outcome, "second answer was right");
            Check.Equal(1, wrong.Audio.Log.Count(n => n == "SecondAdBreaksStart"), "exactly one break");

            // A time-out on Question 10 (the last player cannot pass) also goes to the break first.
            var late = new Studio();
            late.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                late.PlayAndMoveOn(false);
            }

            for (int i = 0; i < 4; i++)
            {
                late.PlayAndMoveOn(true);
            }

            Check.Equal(10, late.Engine.QuestionNumber, "question 10 with one player");
            late.Open();
            late.Wait(31);
            late.Click("Go To Break");
            late.Click("Back From Break");
            late.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.TimedOut, late.Engine.Outcome, "timed out");
            late.Click("Show Winnings");
            Check.Equal("¥0", late.Show.Player.AmountWon, "four correct answers are one short of the safe haven");
        }

        [Test]
        public static void AskTheAudienceShowsTheResultWhenTheMusicEnds()
        {
            var s = new Studio();
            s.Audio.Length = TimeSpan.FromSeconds(17.8);
            s.ToFirstQuestion();
            for (int i = 0; i < 10; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(11, s.Engine.QuestionNumber, "question 11");
            Check.True(s.Show.Player.AskTheAudienceIcon && !s.Show.Player.PassIcon, "ask the audience replaced the pass");
            s.Open();
            Check.Equal("Question11", s.Audio.Last, "clock music");
            s.Wait(20);
            s.Show.UseLifeline(Lifeline.AskTheAudience);
            Check.Equal("AskLifelineSurvay (loop)", s.Audio.Last, "survey music loops");
            Check.Equal("30.0", s.Show.Player.Clock, "twenty-five seconds become thirty");
            Check.True(s.Show.Host.NeedsAudienceVotes, "the host is asked for the votes");
            Check.Equal("Enter Audience Votes", s.Show.Host.StepCaption, "caption");

            Check.False(s.Show.SubmitAudienceVotes(-1, 0, 0, 0), "negative numbers are refused");
            Check.True(s.Show.SubmitAudienceVotes(12, 3, 4, 1), "votes accepted");
            Check.Equal("AskLifelineResults", s.Audio.Last, "result music");
            Check.False(s.Show.Player.PollVisible, "result not on screen while the music plays");
            Check.False(s.Show.Host.StepEnabled, "clock cannot be restarted yet");
            s.Wait(17);
            Check.False(s.Show.Player.PollVisible, "still playing");
            s.Wait(1);
            Check.True(s.Show.Player.PollVisible, "result appears when the music ends");
            Check.Sequence(new[] { 60, 15, 20, 5 }, s.Show.Player.PollPercentages, "percentages");
            Check.False(s.Show.Player.TrustTheComputerIcon, "trust the computer is ruled out");
            Check.True(s.Show.Player.DoubleDipIcon && s.Show.Player.AskAFriendIcon, "double dip and ask a friend stay");

            s.Click("Restart Clock");
            Check.Equal("Question11.30", s.Audio.Last, "thirty second clock music");
            Check.False(s.Show.Player.PollVisible, "result taken off the screen");
            Check.False(s.Show.Player.AskTheAudienceIcon, "ask the audience is spent");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            Check.Equal("Question11Correct", s.Audio.Last, "correct sting");
        }

        [Test]
        public static void SecondChanceDoublesTheMillionAndTakesTheLifelines()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 14; i++)
            {
                s.Play(true);
                if (i < 13)
                {
                    s.ToNextQuestion();
                }
            }

            s.Click("Go To Break");
            s.Click("Show Level 4 Money Tree");
            Check.Equal("FinalAndSecondChanceIntro", s.Audio.Last, "level 4 music");
            Check.Equal("Level 4 Money Tree", s.Show.Host.Title, "title");
            Check.True(s.Show.Player.AskAFriendIcon && s.Show.Player.DoubleDipIcon && s.Show.Player.AskTheAudienceIcon, "unused lifelines shown");
            Check.False(s.Show.Player.TrustTheComputerIcon, "trust the computer cannot be used on question 15");
            s.Click("Show Topics");
            Check.True(s.Show.Player.Rungs.Take(14).All(r => r.TopicColor == TopicColor.Correct), "fourteen green topics");
            Check.Equal(TopicColor.Plain, s.Show.Player.Rungs[14].TopicColor, "question 15 not played");
            s.Click("Hide Topics");
            Check.False(s.Show.Host.SecondChanceVisible, "not offered yet");
            Check.Equal(string.Empty, s.Show.Host.SecondChancePrize, "no amount before the offer");
            Check.Equal(string.Empty, s.Show.Host.SecondChanceNormalPrize, "no amount before the offer");
            s.Click("Offer Second Chance");
            Check.True(s.Show.Host.SecondChanceVisible, "offered");
            Check.Equal("¥2,000,000", s.Show.Host.SecondChancePrize, "what the Second Chance is played for");
            Check.Equal("¥1,000,000", s.Show.Host.SecondChanceNormalPrize, "what question 15 is played for without it");
            s.Click("Show Level 4 Rules");
            Check.True(s.Show.Host.SecondChanceVisible, "still offered beside the rules");
            Check.Equal("¥2,000,000", s.Show.Host.SecondChancePrize, "the amounts stay while it is offered");
            Check.Equal("¥1,000,000", s.Show.Host.SecondChanceNormalPrize, "the amounts stay while it is offered");

            s.Show.TakeSecondChance();
            Check.True(s.Show.Host.SecondChanceTaken, "taken");
            Check.False(s.Show.Host.SecondChanceVisible, "button gone");
            Check.Equal(string.Empty, s.Show.Host.SecondChancePrize, "no amount once it is taken");
            Check.True(s.Show.Host.RulesVisible, "level 4 rules");
            Check.Equal("¥2,000,000", s.Show.Player.Rungs[14].Amount, "top of the tree doubled");
            Check.False(
                s.Show.Player.AskAFriendIcon || s.Show.Player.DoubleDipIcon || s.Show.Player.AskTheAudienceIcon,
                "lifelines given up");

            s.Click("Start Level 4");
            Check.Equal("¥2,000,000", s.Show.Player.QuestionValue, "question 15 value");
            Check.Equal("¥1,999,000", s.Show.Host.AmountAtRisk, "amount at risk");
            s.Open();
            s.Show.ChooseAnswer(s.Wrong);
            Check.Equal("¥2,000,000", s.Show.Player.QuestionValue, "value while the answer is locked");
            s.Click("Reveal Answer");
            Check.Equal("MillionYenWrong", s.Audio.Last, "million yen wrong sting");
            Check.Equal("¥2,000,000", s.Show.Host.TopPrize, "the miss does not turn it into a one million question");
            Check.Equal("¥1,999,000", s.Show.Host.AmountAtRisk, "amount at risk as it was played");
            Check.Equal("¥1,000", s.Show.Player.QuestionValue, "the players see what the team leaves with");
            Check.Equal("¥1,000", s.Show.Host.QuestionValue, "and so does the host");
            s.Click("Show Winnings");
            Check.Equal("¥1,000", s.Show.Player.AmountWon, "a miss on question 15 pays ¥1,000");
        }

        [Test]
        public static void TheNextLevelsLifelinesAreNotShownBeforeItsMoneyTreePage()
        {
            // Question 5 answered correctly: the first break.
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 4; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Play(true);
            s.Click("Go To Break");
            Check.True(s.Show.Player.PassIcon, "the Pass stays during the break");
            Check.False(
                s.Show.Player.AskAFriendIcon || s.Show.Player.TrustTheComputerIcon || s.Show.Player.DoubleDipIcon,
                "the Level 2 lifelines are not on the Player Screen during the break");
            Check.False(
                s.HostLifeline(Lifeline.AskAFriend).Visible
                || s.HostLifeline(Lifeline.TrustTheComputer).Visible
                || s.HostLifeline(Lifeline.DoubleDip).Visible,
                "nor on the host's screen");
            s.Click("Back From Break");
            Check.Equal("Level 2 Money Tree", s.Show.Host.Title, "level 2 page");
            Check.False(
                s.Show.Player.AskAFriendIcon || s.Show.Player.TrustTheComputerIcon || s.Show.Player.DoubleDipIcon,
                "not handed out yet");
            s.ClickUntil(() => s.Show.Player.DoubleDipIcon, "the three lifelines handed out");
            Check.Equal("Level 2 Money Tree", s.Show.Host.Title, "handed out on the level 2 page");
            Check.True(s.Show.Player.AskAFriendIcon && s.Show.Player.TrustTheComputerIcon, "all three");

            // Question 5 answered wrongly: the next player is called in before the break.
            var w = new Studio();
            w.ToFirstQuestion();
            for (int i = 0; i < 4; i++)
            {
                w.PlayAndMoveOn(true);
            }

            w.Play(false);
            foreach (string caption in new[] { "Next Player In", "Go To Break" })
            {
                w.Click(caption);
                Check.True(w.Show.Player.PassIcon, "the new player's Pass after '" + caption + "'");
                Check.False(
                    w.Show.Player.AskAFriendIcon || w.Show.Player.TrustTheComputerIcon || w.Show.Player.DoubleDipIcon,
                    "no Level 2 lifelines after '" + caption + "'");
            }

            // Question 10 answered correctly: the three beeps, then the Level 3 page.
            var t = new Studio();
            t.ToFirstQuestion();
            for (int i = 0; i < 9; i++)
            {
                t.PlayAndMoveOn(true);
            }

            t.Play(true);
            t.Click("Show Level 3 Money Tree");
            Check.Equal("Three Beeps", t.Audio.Last, "three beeps");
            Check.False(t.Show.Player.AskTheAudienceIcon, "Ask the Audience is not shown during the three beeps");
            Check.False(t.HostLifeline(Lifeline.AskTheAudience).Visible, "nor on the host's screen");
            t.ClickUntil(() => t.Show.Host.Title == "Level 3 Money Tree", "the level 3 page");
            Check.False(t.Show.Player.AskTheAudienceIcon, "not handed out yet");
            t.ClickUntil(() => t.Show.Player.AskTheAudienceIcon, "Ask the Audience handed out");
            Check.Equal("Level 3 Money Tree", t.Show.Host.Title, "handed out on the level 3 page");

            // Question 10 answered wrongly: the next player's page.
            var u = new Studio();
            u.ToFirstQuestion();
            for (int i = 0; i < 9; i++)
            {
                u.PlayAndMoveOn(true);
            }

            u.Play(false);
            u.Click("Next Player In");
            Check.False(u.Show.Player.AskTheAudienceIcon, "Ask the Audience is not shown after Next Player In");
            Check.False(u.HostLifeline(Lifeline.AskTheAudience).Visible, "nor on the host's screen");
            Check.True(u.Show.Player.AskAFriendIcon && u.Show.Player.DoubleDipIcon, "the team's lifelines stay");

            // Inside a level nothing is held back: the next player's lifelines show at once.
            var v = new Studio();
            v.ToFirstQuestion();
            for (int i = 0; i < 6; i++)
            {
                v.PlayAndMoveOn(true);
            }

            v.Play(false);
            v.Click("Next Player In");
            Check.True(
                v.Show.Player.PassIcon && v.Show.Player.AskAFriendIcon && v.Show.Player.TrustTheComputerIcon
                && v.Show.Player.DoubleDipIcon,
                "question 7 to question 8: all four");
        }

        [Test]
        public static void AMissedFinalQuestionShowsWhatTheTeamLeavesWith()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            s.PlayAndMoveOn(false);
            for (int i = 0; i < 13; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(15, s.Engine.QuestionNumber, "question 15");
            s.Open();
            Check.Equal("¥250,000", s.Show.Player.QuestionValue, "played for ¥250,000");
            Check.True(s.Show.Player.DoubleDipIcon && s.Show.Player.AskTheAudienceIcon, "lifelines in hand");

            // Ask a Friend puts the other lifelines away for this question.
            s.Wait(5);
            s.Show.UseLifeline(Lifeline.AskAFriend);
            s.Click("Restart Clock");
            Check.False(
                s.Show.Player.AskAFriendIcon || s.Show.Player.DoubleDipIcon || s.Show.Player.AskTheAudienceIcon,
                "put away");

            s.Show.ChooseAnswer(s.Wrong);
            Check.Equal("¥250,000", s.Show.Player.QuestionValue, "value while the answer is locked");
            s.Click("Reveal Answer");
            Check.Equal("¥1,000", s.Show.Player.QuestionValue, "the players see what the team leaves with");
            Check.Equal("¥1,000", s.Show.Host.QuestionValue, "and so does the host");
            Check.True(s.Show.Host.QuestionValueWon, "drawn as an amount won");
            Check.Equal("¥250,000", s.Show.Host.TopPrize, "the top prize the question was played under stays");
            Check.Equal("4", s.Show.Host.PlayersRemaining, "the player is out");
            Check.False(
                s.Show.Player.PassIcon || s.Show.Player.AskAFriendIcon || s.Show.Player.TrustTheComputerIcon
                || s.Show.Player.DoubleDipIcon || s.Show.Player.AskTheAudienceIcon,
                "nothing that was put away comes back");
            Check.False(s.Show.Host.Lifelines.Any(l => l.Visible), "nor on the host's screen");
            s.Click("Show Winnings");
            Check.Equal("¥1,000", s.Show.Player.AmountWon, "prize");

            // A right answer keeps the amount that was played for, in green on the host's screen.
            var won = new Studio();
            won.ToFirstQuestion();
            won.PlayAndMoveOn(false);
            for (int i = 0; i < 13; i++)
            {
                won.PlayAndMoveOn(true);
            }

            won.Play(true);
            Check.Equal("¥250,000", won.Show.Player.QuestionValue, "value after a right answer");
            Check.Equal("¥250,000", won.Show.Host.QuestionValue, "host value after a right answer");
            Check.True(won.Show.Host.QuestionValueWon, "won");
            Check.True(won.Show.Player.DoubleDipIcon && won.Show.Player.AskTheAudienceIcon, "unused lifelines stay as they were");
        }

        [Test]
        public static void TheLastKnockoutLeavesTheTopPrizeOnTheHostsScreen()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(false);
            }

            Check.Equal(6, s.Engine.QuestionNumber, "question 6");
            Check.Equal("¥10,000", s.Show.Host.TopPrize, "the last player's top prize");
            s.Play(false);
            Check.Equal("Show Winnings", s.Show.Host.StepCaption, "the game is over");
            Check.Equal("0", s.Show.Host.PlayersRemaining, "nobody left");
            Check.Equal("¥10,000", s.Show.Host.TopPrize, "no lower prize appears after the last knockout");
            s.Click("Show Winnings");
            Check.Equal("¥0", s.Show.Player.AmountWon, "prize");
        }

        [Test]
        public static void TheSolvedQuestionFourteenStaysUpThroughTheBreak()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 13; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Play(true);
            AnswerChoice right = s.Right;
            Check.Equal("Plays the music into the break.", s.Show.Host.Hint, "hint");
            s.Click("Go To Break");
            Check.Equal("FirstandThirdAdBreaksStart", s.Audio.Last, "break music");
            Check.Equal("Question 14", s.Show.Host.Title, "the host's page");
            Check.True(s.Show.Player.QuestionVisible, "the question stays on the Player Screen");
            Check.Equal(ChoiceState.Correct, s.Show.Player.Choices[(int)right].State, "with the right answer in green");
            Check.True(s.Show.Host.QuestionValueWon, "the amount stays marked as won");
            Check.Equal("¥750,000", s.Show.Host.AmountAtRisk, "figures of question 14");
            s.Click("Show Level 4 Money Tree");
            Check.Equal(PlayerScene.MoneyTree, s.Show.Player.Scene, "level 4 page");
            Check.Equal(15, s.Engine.QuestionNumber, "the game moved on to question 15");

            // Question 14 answered wrongly: the question comes down when the next player is called in.
            var w = new Studio();
            w.ToFirstQuestion();
            for (int i = 0; i < 13; i++)
            {
                w.PlayAndMoveOn(true);
            }

            w.Play(false);
            w.Click("Next Player In");
            Check.False(w.Show.Player.QuestionVisible, "cleared for the next player");
            Check.Equal("Plays the music into the break.", w.Show.Host.Hint, "hint");
            w.Click("Go To Break");
            w.Click("Show Level 4 Money Tree");
            Check.Equal(PlayerScene.MoneyTree, w.Show.Player.Scene, "level 4 page");

            // Question 5 still comes down as its break begins.
            var five = new Studio();
            five.ToFirstQuestion();
            for (int i = 0; i < 4; i++)
            {
                five.PlayAndMoveOn(true);
            }

            five.Play(true);
            Check.Equal("Clears the question and plays the music into the break.", five.Show.Host.Hint, "hint");
            five.Click("Go To Break");
            Check.False(five.Show.Player.QuestionVisible, "question 5 is cleared");
        }

        [Test]
        public static void TheClockOnTheScreensNeverFallsBehind()
        {
            // The controller's Tick compares the clock with what the screens were last told, so a new
            // question that starts on the same reading as the last one ended on is still noticed.
            var s = new Studio();
            s.ToFirstQuestion();
            s.Open();
            s.Wait(0.25);
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            s.Click("Next Question");
            s.Click("Show Question");
            s.Click("Show Choices");

            int changes = 0;
            s.Show.Changed += (sender, e) => changes++;
            s.Wait(0.25);
            Check.Equal(1, changes, "the tick was announced");
            Check.Equal("14.8", s.Show.Player.Clock, "player clock");
            Check.Equal("14.8", s.Show.Host.Clock, "host clock");
        }

        [Test]
        public static void SecondChanceIsNotOfferedOnceTwentyThousandIsGone()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(false);
            }

            for (int i = 0; i < 8; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Play(true);
            s.Click("Go To Break");
            s.Click("Show Level 4 Money Tree");
            Check.Equal("Level 4 Money Tree", s.Show.Host.Title, "level 4 page");

            // The page is walked through click by click: the offer never appears and cannot be forced.
            foreach (string caption in new[] { "Show Topics", "Hide Topics", "Show Level 4 Rules", "Start Level 4" })
            {
                Check.False(s.Show.Host.SecondChanceVisible, "no Second Chance button before '" + caption + "'");
                Check.False(s.Show.CanTakeSecondChance, "no Second Chance to take before '" + caption + "'");
                s.Show.TakeSecondChance();
                Check.False(s.Engine.SecondChanceTaken, "taking it does nothing before '" + caption + "'");
                s.Click(caption);
            }

            Check.Equal(15, s.Engine.QuestionNumber, "question 15");
            Check.Equal("¥10,000", s.Show.Player.QuestionValue, "played for ¥10,000");
            Check.False(s.Engine.SecondChanceTaken, "no second chance was possible");
            s.Open();
            Check.Equal("Questions14and15", s.Audio.Last, "regular music");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            Check.Equal("RegularWin", s.Audio.Last, "regular win");
            s.Click("Show Winnings");
            Check.Equal("¥10,000", s.Show.Player.AmountWon, "prize");
        }

        [Test]
        public static void AnAnswerGivenInTimeCanStillBeClickedAfterTheClockRanOut()
        {
            // The player still holds the Pass: "Use Pass" is offered, but the four choices stay live.
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Open();
            s.Wait(30.5);
            Check.Equal("Use Pass", s.Show.Host.StepCaption, "time is up and the pass must be used");
            Check.Contains("came in time", s.Show.Host.Hint, "the hint covers an answer that came in time");
            Check.True(s.Show.Host.Choices.All(c => c.Enabled), "the four choices can still be clicked");
            Check.True(
                s.Show.Host.Choices.All(c => c.State == ChoiceState.Normal),
                "none of them is marked: the host is not shown the answer");
            Check.Equal(AnswerMark.None, s.Show.Host.Mark, "no mark yet");
            s.Show.ChooseAnswer(s.Right);
            Check.Equal("Question6Final", s.Audio.Last, "final answer music");
            Check.Equal(QuestionStage.AnswerLocked, s.Engine.Stage, "the answer is locked in");
            Check.Equal("0.0", s.Show.Player.Clock, "the clock stays at zero");
            Check.Equal(AnswerMark.Correct, s.Show.Host.Mark, "the host is told it is right");
            Check.False(s.HostLifeline(Lifeline.Pass).Enabled, "the Pass can no longer be clicked");
            s.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, s.Engine.Outcome, "it counts as an answer");
            Check.True(s.Engine.HotSeat.HasPass, "and the Pass is still in hand");

            // The question was handed over, so the next player cannot pass: the time-out can be revealed,
            // or the answer that came in time is clicked first.
            var t = new Studio();
            t.ToFirstQuestion();
            t.Open();
            t.Show.UseLifeline(Lifeline.Pass);
            t.Click("Restart Clock");
            t.Wait(15.5);
            Check.Equal("Reveal Answer", t.Show.Host.StepCaption, "time is up and player 2 cannot pass");
            Check.Equal(ShowController.TimeUpHint("Player 2", false), t.Show.Host.Hint, "the hint (no lifeline on Question 1)");
            Check.Contains("came in time", t.Show.Host.Hint, "it covers an answer that came in time");
            Check.Equal(AnswerMark.Incorrect, t.Show.Host.Mark, "marked as a miss meanwhile");
            Check.True(
                t.Show.Host.Choices.All(c => c.Enabled && c.State == ChoiceState.Normal),
                "the choices stay live and unmarked");
            t.Show.ChooseAnswer(t.Wrong);
            Check.Equal(QuestionStage.AnswerLocked, t.Engine.Stage, "locked");
            t.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Incorrect, t.Engine.Outcome, "a wrong answer that came in time is a wrong answer");

            // A time-out that has been revealed stands.
            var u = new Studio();
            u.ToFirstQuestion();
            u.Open();
            u.Show.UseLifeline(Lifeline.Pass);
            u.Click("Restart Clock");
            u.Wait(15.5);
            u.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.TimedOut, u.Engine.Outcome, "timed out");
            Check.True(u.Show.Host.Choices.All(c => !c.Enabled), "the choices are closed");
            u.Show.ChooseAnswer(u.Right);
            Check.Equal(QuestionOutcome.TimedOut, u.Engine.Outcome, "a click after the reveal changes nothing");
        }

        /// <summary>Uses Ask the Audience on the open question and waits for the result to appear.</summary>
        private static string HintAfterTheAudience(Studio s)
        {
            s.Open();
            s.Wait(20);
            s.Show.UseLifeline(Lifeline.AskTheAudience);
            Check.True(s.Show.SubmitAudienceVotes(4, 3, 2, 1), "votes accepted");
            s.Wait(4);
            Check.Equal("Restart Clock", s.Show.Host.StepCaption, "the clock can be restarted");
            Check.True(s.Show.Host.StepEnabled, "the result is on screen");
            return s.Show.Host.Hint;
        }

        [Test]
        public static void TheHintAfterAskTheAudienceNamesOnlyWhatCanStillBeUsed()
        {
            // Nothing spent: Double Dip and Ask a Friend are open, Trust the Computer is ruled out.
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 10; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(
                "Restart the clock at 30 seconds. Player 1 must answer; Double Dip and Ask a Friend may still be used,"
                + " Trust the Computer may not.",
                HintAfterTheAudience(s),
                "nothing spent");

            // Double Dip spent on Question 6 and Ask a Friend on Question 7: nothing is left to name.
            s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Open();
            s.Show.UseLifeline(Lifeline.DoubleDip);
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal First Answer");
            s.ToNextQuestion();
            s.Open();
            s.Show.UseLifeline(Lifeline.AskAFriend);
            s.Click("Restart Clock");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            s.ToNextQuestion();
            for (int i = 0; i < 3; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(11, s.Engine.QuestionNumber, "question 11");
            Check.Equal(
                "Restart the clock at 30 seconds. Player 1 must answer; no other lifeline may be used.",
                HintAfterTheAudience(s),
                "Double Dip and Ask a Friend spent");

            // With Ask the Audience spent as well, the Second Chance hint no longer speaks of lifelines.
            s.Click("Restart Clock");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            s.ToNextQuestion();
            s.PlayAndMoveOn(true);
            s.PlayAndMoveOn(true);
            s.Play(true);
            s.ClickUntil(
                () => s.Show.Host.StepCaption == "Show Level 4 Rules" && s.Show.Host.SecondChanceVisible,
                "the Second Chance offer");
            Check.Equal(
                "Click Second Chance if the player takes it: Question 15 for ¥2,000,000 instead of ¥1,000,000, with no"
                + " lifelines. Otherwise go on: the player keeps the normal prize.",
                s.Show.Host.Hint,
                "no lifeline left to keep");

            // Ask a Friend and Trust the Computer spent: only Double Dip is named, and nothing is said
            // about Trust the Computer, which the team no longer has.
            s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Open();
            s.Show.UseLifeline(Lifeline.AskAFriend);
            s.Click("Restart Clock");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            s.ToNextQuestion();
            s.Open();
            s.NextRandom = (int)s.Right;
            s.Show.UseLifeline(Lifeline.TrustTheComputer);
            s.Click("Reveal Answer");
            s.ToNextQuestion();
            for (int i = 0; i < 3; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(11, s.Engine.QuestionNumber, "question 11");
            Check.Equal(
                "Restart the clock at 30 seconds. Player 1 must answer; Double Dip may still be used.",
                HintAfterTheAudience(s),
                "Ask a Friend and Trust the Computer spent");

            // Question 15: Trust the Computer does not exist there, so it is not mentioned.
            s = new Studio();
            s.ToFirstQuestion();
            for (int i = 0; i < 13; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Play(true);
            s.ClickUntil(
                () => s.Show.Host.StepCaption == "Show Level 4 Rules" && s.Show.Host.SecondChanceVisible,
                "the Second Chance offer");
            Check.Equal(
                "Click Second Chance if the player takes it: Question 15 for ¥2,000,000 instead of ¥1,000,000, with no"
                + " lifelines. Otherwise go on: the player keeps the normal prize and the lifelines.",
                s.Show.Host.Hint,
                "three lifelines left to keep");
            s.ToNextQuestion();
            Check.Equal(15, s.Engine.QuestionNumber, "question 15");
            Check.Equal(
                "Restart the clock at 30 seconds. Player 1 must answer; Double Dip and Ask a Friend may still be used.",
                HintAfterTheAudience(s),
                "question 15");
        }

        [Test]
        public static void TheMoneyTreeHintsTieTheLifelinesToQuestions()
        {
            var s = new Studio();
            var hints = new List<string>();
            s.ClickUntil(
                () =>
                {
                    hints.Add(s.Show.Host.Hint);
                    return s.AtQuestionStart;
                },
                "question 1");
            Check.True(
                hints.Contains("Next: ¥1,500 and up turn yellow: the Level 2 lifelines can be used from Question 6."),
                "the Level 2 lifelines go with Question 6");
            Check.True(
                hints.Contains("Next: ¥20,000 and up turn orange: Ask the Audience can be used from Question 11."),
                "Ask the Audience goes with Question 11");
            Check.False(hints.Any(h => h.Contains("the amounts where")), "no hint ties a lifeline to an amount");
        }

        [Test]
        public static void NoHintThatNamesAPlayerIsLongerThanTheTimeUpHint()
        {
            // The host's window keeps room in its bar for ShowController.TimeUpHint with the longest name.
            // Whatever a show says while it is played with names of that length must not be longer.
            string name = new string('W', 24);
            var names = Enumerable.Range(0, 6).Select(i => name).ToArray();
            int most = ShowController.TimeUpHint(name).Length;
            for (int seed = 0; seed < 40; seed++)
            {
                var audio = new Recorder();
                TimeSpan now = TimeSpan.Zero;
                int random = seed;
                var show = new ShowController(Harness.MakeQuestions(), names, audio, () => now, count => random++ % count);
                var pick = new Random(seed);
                for (int step = 0; step < 4000 && show.Phase != ShowPhase.Winnings; step++)
                {
                    HostView host = show.Host;
                    if (host.Hint.Contains(name))
                    {
                        Check.True(host.Hint.Length <= most, "a hint with names is longer than the time-up hint: " + host.Hint);
                    }

                    int what = pick.Next(10);
                    HostLifelineView[] open = host.Lifelines.Where(l => l.Visible && l.Enabled).ToArray();
                    HostChoiceView[] choices = host.Choices.Where(c => c.Visible && c.Enabled).ToArray();
                    if (host.NeedsAudienceVotes)
                    {
                        show.SubmitAudienceVotes(pick.Next(30), pick.Next(30), pick.Next(30), pick.Next(30));
                    }
                    else if (what == 0 && open.Length > 0)
                    {
                        show.UseLifeline(open[pick.Next(open.Length)].Lifeline);
                    }
                    else if (what <= 2 && choices.Length > 0)
                    {
                        show.ChooseAnswer((AnswerChoice)Array.IndexOf(host.Choices.ToArray(), choices[pick.Next(choices.Length)]));
                    }
                    else if (what == 3 && show.CanTakeSecondChance)
                    {
                        show.TakeSecondChance();
                    }
                    else if (host.StepEnabled)
                    {
                        show.Advance();
                    }
                    else
                    {
                        now += TimeSpan.FromSeconds(pick.Next(1, 20));
                        show.Tick();
                    }
                }

                Check.Equal(ShowPhase.Winnings, show.Phase, "show " + seed + " reaches the winnings");
            }
        }

        /// <summary>A show that stands on a question with its clock running.</summary>
        private static Studio AtQuestion(int number)
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 1; i < number; i++)
            {
                s.PlayAndMoveOn(true);
            }

            Check.Equal(number, s.Engine.QuestionNumber, "question " + number);
            s.Open();
            return s;
        }

        [Test]
        public static void ALifelineAskedForInTimeCanStillBeClickedAfterTheClockRanOut()
        {
            // Question 6, handed over by a Pass: Player 2 cannot pass, and time runs out.
            Studio s = AtQuestion(6);
            s.Show.UseLifeline(Lifeline.Pass);
            s.Click("Restart Clock");
            s.Wait(30.5);
            Check.Equal(QuestionStage.TimeUp, s.Engine.Stage, "time is up and player 2 cannot pass");
            Check.Equal("Reveal Answer", s.Show.Host.StepCaption, "the time-out can be revealed");
            Check.Equal(ShowController.TimeUpHint("Player 2", true), s.Show.Host.Hint, "the hint speaks of a lifeline");
            Check.Equal(ShowController.TimeUpHint("Player 2"), s.Show.Host.Hint, "in its longest wording");
            Check.Contains("or a lifeline came in time", s.Show.Host.Hint, "in these words");
            Check.True(s.HostLifeline(Lifeline.AskAFriend).Enabled, "Ask a Friend can still be clicked");
            Check.True(s.HostLifeline(Lifeline.TrustTheComputer).Enabled, "Trust the Computer can still be clicked");
            Check.False(s.HostLifeline(Lifeline.DoubleDip).Enabled, "Double Dip stays closed to a player who was handed the question");
            Check.False(s.HostLifeline(Lifeline.Pass).Enabled, "and so does the Pass");
            s.Show.UseLifeline(Lifeline.DoubleDip);
            Check.Equal(QuestionStage.TimeUp, s.Engine.Stage, "a click on Double Dip changes nothing");

            s.Show.UseLifeline(Lifeline.AskAFriend);
            Check.Equal(QuestionStage.AskAFriendPaused, s.Engine.Stage, "Ask a Friend is taken");
            Check.Equal(SoundNames.AskAFriend, s.Audio.Last, "with its music");
            Check.Equal(15, s.Engine.PendingClockSeconds, "the clock restarts at 15 seconds");
            Check.Equal("15.0", s.Show.Player.Clock, "which the players see");
            s.Click("Restart Clock");
            Check.Equal(QuestionStage.ClockRunning, s.Engine.Stage, "the clock runs again");
            Check.True(s.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "the lifeline is spent");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, s.Engine.Outcome, "and the question is played to its end");

            // With the Pass in hand: the Pass must be used - unless what the player said in time is
            // clicked instead. Double Dip keeps the Pass and the question.
            Studio t = AtQuestion(6);
            t.Wait(30.5);
            Check.Equal("Use Pass", t.Show.Host.StepCaption, "the pass must be used");
            Check.Equal(
                "Time is up. Player 1 still holds the Pass and must use it. If the final answer or a lifeline came in time, click that instead.",
                t.Show.Host.Hint,
                "the hint");
            Check.True(t.HostLifeline(Lifeline.DoubleDip).Enabled, "Double Dip can still be clicked");
            Check.True(t.HostLifeline(Lifeline.Pass).Enabled, "and so can the Pass");
            t.Show.UseLifeline(Lifeline.DoubleDip);
            Check.Equal(QuestionStage.DoubleDipFirstGuess, t.Engine.Stage, "Double Dip is taken");
            Check.True(t.Engine.HotSeat.HasPass, "the Pass is still in hand");
            Check.Equal("Player 1", t.Engine.HotSeat.Name, "and the same player is in the Hot Seat");
            t.Show.ChooseAnswer(t.Wrong);
            t.Click("Reveal First Answer");
            Check.Equal(QuestionStage.DoubleDipSecondChance, t.Engine.Stage, "the first answer was wrong");
            Check.Equal(15, t.Engine.PendingClockSeconds, "the second answer gets 15 seconds");
            t.Click("Restart Clock");
            t.Show.ChooseAnswer(t.Right);
            t.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, t.Engine.Outcome, "right at the second try");

            // A time-out that has been revealed stands.
            Studio u = AtQuestion(6);
            u.Show.UseLifeline(Lifeline.Pass);
            u.Click("Restart Clock");
            u.Wait(30.5);
            u.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.TimedOut, u.Engine.Outcome, "timed out");
            Check.False(u.Show.Host.Lifelines.Any(l => l.Enabled), "no lifeline can be clicked after the reveal");
            u.Show.UseLifeline(Lifeline.AskAFriend);
            Check.False(u.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "a click after the reveal changes nothing");
            Check.Equal(QuestionOutcome.TimedOut, u.Engine.Outcome, "the time-out stands");

            // The Pass that was used closes the late click as well: the next player has a clock of their own.
            Studio v = AtQuestion(6);
            v.Wait(30.5);
            v.Click("Use Pass");
            Check.Equal(QuestionStage.PassHandover, v.Engine.Stage, "handed over");
            Check.False(v.HostLifeline(Lifeline.AskAFriend).Enabled, "no lifeline while the next player sits down");
        }

        [Test]
        public static void OnQuestionTenALateLifelineIsEnteredBeforeTheBreak()
        {
            Studio s = AtQuestion(10);
            s.Show.UseLifeline(Lifeline.Pass);
            s.Click("Restart Clock");
            s.Wait(30.5);
            Check.Equal(QuestionStage.TimeUp, s.Engine.Stage, "time is up and player 2 cannot pass");
            Check.Equal("Go To Break", s.Show.Host.StepCaption, "the break comes before the reveal");
            Check.Equal(
                "Time is up and Player 2 cannot pass. If the final answer or a lifeline came in time, click that first. Next: the second break.",
                s.Show.Host.Hint,
                "the hint says that time is up before the break, not after it");
            Check.True(s.HostLifeline(Lifeline.AskAFriend).Enabled, "Ask a Friend can still be clicked");
            Check.True(s.Show.Host.Choices.All(c => c.Enabled), "and so can the four choices");
            s.Click("Go To Break");
            Check.False(s.Show.Host.Lifelines.Any(l => l.Enabled), "no lifeline once the break has begun");
            s.Show.UseLifeline(Lifeline.AskAFriend);
            Check.Equal(QuestionStage.TimeUp, s.Engine.Stage, "a click on Ask a Friend changes nothing");
            Check.False(s.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "and the lifeline is not spent");
            s.Click("Back From Break");
            Check.Equal(ShowController.TimeUpHint("Player 2", false), s.Show.Host.Hint, "after the break the hint speaks of the answer only");
            Check.False(s.Show.Host.Lifelines.Any(l => l.Enabled), "no lifeline after the break either");
            s.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.TimedOut, s.Engine.Outcome, "timed out");

            // Entered before the break, the lifeline is used as on any other question, and the break
            // comes when the answer is locked in.
            Studio t = AtQuestion(10);
            t.Show.UseLifeline(Lifeline.Pass);
            t.Click("Restart Clock");
            t.Wait(30.5);
            t.Show.UseLifeline(Lifeline.AskAFriend);
            Check.Equal(QuestionStage.AskAFriendPaused, t.Engine.Stage, "Ask a Friend is taken");
            t.Click("Restart Clock");
            t.Show.ChooseAnswer(t.Right);
            t.Click("Go To Break");
            t.Click("Back From Break");
            t.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, t.Engine.Outcome, "answered, and revealed after the break");

            // With nothing left to click but an answer, the hint before the break speaks of the answer only.
            var n = new Studio();
            n.ToFirstQuestion();
            for (int i = 0; i < 5; i++)
            {
                n.PlayAndMoveOn(true);
            }

            n.Open();
            n.Show.UseLifeline(Lifeline.AskAFriend);
            n.Click("Restart Clock");
            n.Show.ChooseAnswer(n.Right);
            n.RevealLocked();
            n.ToNextQuestion();
            n.Open();
            n.NextRandom = (int)n.Right;
            n.Show.UseLifeline(Lifeline.TrustTheComputer);
            Check.Equal(n.Right, n.Engine.SelectedAnswer.Value, "the computer picks the right answer in this test");
            n.RevealLocked();
            n.ToNextQuestion();
            n.PlayAndMoveOn(true);
            n.PlayAndMoveOn(true);
            Check.Equal(10, n.Engine.QuestionNumber, "question 10");
            n.Open();
            n.Show.UseLifeline(Lifeline.Pass);
            n.Click("Restart Clock");
            n.Wait(30.5);
            Check.Equal(QuestionStage.TimeUp, n.Engine.Stage, "time is up");
            Check.False(n.Show.Host.Lifelines.Any(l => l.Enabled), "no lifeline is left for this player");
            Check.Equal(
                "Time is up and Player 2 cannot pass. If the final answer came in time, click that answer first. Next: the second break.",
                n.Show.Host.Hint,
                "the hint");
        }

        [Test]
        public static void TheRunningClockHintSpeaksOfALifelineOnlyWhenOneCanBeUsed()
        {
            Studio s = AtQuestion(1);
            Check.Equal(
                "The clock is running. Click the answer Player 1 gives as final, or a lifeline they ask for.",
                s.Show.Host.Hint,
                "Player 1 holds the Pass");
            s.Show.UseLifeline(Lifeline.Pass);
            s.Click("Restart Clock");
            Check.Equal(
                "The clock is running. Click the answer Player 2 gives as final.",
                s.Show.Host.Hint,
                "Player 2 was handed Question 1 and has nothing to ask for");
            Check.False(s.Show.Host.Lifelines.Any(l => l.Enabled), "no picture can be clicked either");

            // After Ask a Friend no other lifeline may follow.
            Studio t = AtQuestion(6);
            Check.Contains(", or a lifeline they ask for.", t.Show.Host.Hint, "Question 6 with every lifeline in hand");
            t.Show.UseLifeline(Lifeline.AskAFriend);
            t.Click("Restart Clock");
            Check.Equal("The clock is running. Click the answer Player 1 gives as final.", t.Show.Host.Hint, "after Ask a Friend");

            // The second answer of a Double Dip.
            Studio d = AtQuestion(7);
            d.Show.UseLifeline(Lifeline.DoubleDip);
            d.Show.ChooseAnswer(d.Wrong);
            d.Click("Reveal First Answer");
            d.Click("Restart Clock");
            Check.Equal("The clock is running. Click the answer Player 1 gives as final.", d.Show.Host.Hint, "the second answer of a Double Dip");
        }

        // ================================================================== Undo Last Step

        /// <summary>Everything a view shows, as one text, so that two views can be compared.</summary>
        private static string Dump(object value)
        {
            var text = new System.Text.StringBuilder();
            Dump(value, text);
            return text.ToString();
        }

        private static void Dump(object value, System.Text.StringBuilder text)
        {
            if (value == null)
            {
                text.Append("null");
            }
            else if (value is string || value.GetType().IsPrimitive || value.GetType().IsEnum)
            {
                text.Append(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
            }
            else if (value is System.Collections.IEnumerable)
            {
                text.Append('[');
                foreach (object item in (System.Collections.IEnumerable)value)
                {
                    Dump(item, text);
                    text.Append(';');
                }

                text.Append(']');
            }
            else
            {
                text.Append('{');
                foreach (System.Reflection.FieldInfo field in value.GetType().GetFields().OrderBy(f => f.Name, StringComparer.Ordinal))
                {
                    text.Append(field.Name).Append('=');
                    Dump(field.GetValue(value), text);
                    text.Append(' ');
                }

                text.Append('}');
            }
        }

        /// <summary>Both screens and the game, as one text.</summary>
        private static string Screens(ShowController show)
        {
            HostView host = show.Host;
            string hint = host.Hint;
            foreach (string note in new[] { ShowController.UndoneNote, ShowController.ResumedNote })
            {
                if (hint.StartsWith(note, StringComparison.Ordinal))
                {
                    hint = hint.Substring(note.Length);
                }
            }

            string hostText = Dump(host).Replace("Hint=" + host.Hint + " ", "Hint=" + hint + " ");
            return hostText + "\n" + Dump(show.Player) + "\n" + show.Engine.Capture().ToText();
        }

        [Test]
        public static void UndoingTheRevealOfAWrongAnswerBringsThePlayerBackIn()
        {
            Studio s = AtQuestion(1);
            s.Show.ChooseAnswer(s.Wrong);
            Check.False(s.Show.CanUndo, "locking an answer in is not a step to undo: another choice can be clicked");
            string before = Screens(s.Show);
            string topPrize = s.Show.Host.TopPrize;

            s.Click("Reveal Answer");
            Check.Equal(5, s.Engine.PlayersRemaining, "Player 1 is out");
            Check.False(topPrize == s.Show.Host.TopPrize, "the top prize has dropped");
            Check.Equal(1, s.Show.History.Count, "the answer is on the record");
            Check.True(s.Show.CanUndo, "the reveal can be undone");
            Check.Equal("the answer to Question 1 was revealed", s.Show.UndoDescription, "what is undone");

            Check.True(s.Show.Undo(), "undone");
            Check.Equal("(stop)", s.Audio.Last, "the sting of the wrong answer is stopped and nothing is played");
            Check.Equal(before, Screens(s.Show), "both screens and the game are as before the reveal");
            Check.Equal(6, s.Engine.PlayersRemaining, "Player 1 is back in");
            Check.Equal(topPrize, s.Show.Host.TopPrize, "the top prize is back");
            Check.Equal("Player 1", s.Show.Host.HotSeat, "in the Hot Seat");
            Check.Equal(string.Empty, s.Show.Host.Out, "nobody is out");
            Check.Equal(0, s.Show.History.Count, "the undone step is off the record");
            Check.Equal(ShowController.UndoneNote + "Shows the players the correct answer.", s.Show.Host.Hint, "the bar says so");
            Check.False(s.Show.CanUndo, "one step can be taken back, not two");
            Check.False(s.Show.Undo(), "a second undo does nothing");

            // The show goes on from there as if the reveal had never happened.
            s.Show.ChooseAnswer(s.Right);
            Check.Equal("Shows the players the correct answer.", s.Show.Host.Hint, "the note is gone after the next step");
            s.Click("Reveal Answer");
            Check.Equal(QuestionOutcome.Correct, s.Engine.Outcome, "this time the answer is right");
            Check.Equal(6, s.Engine.PlayersRemaining, "everybody is still in");
        }

        [Test]
        public static void UndoGoesBackToTheLastRevealHoweverFarTheShowHasMovedOn()
        {
            Studio s = AtQuestion(2);
            s.Show.ChooseAnswer(s.Wrong);
            string before = Screens(s.Show);
            s.Click("Reveal Answer");
            s.Click("Next Player In");
            s.Click("Next Question");
            s.Click("Show Question");
            Check.Equal(3, s.Engine.QuestionNumber, "question 3 is open");
            Check.Equal("Player 2", s.Show.Host.HotSeat, "with Player 2");

            Check.True(s.Show.Undo(), "undone");
            Check.Equal(before, Screens(s.Show), "back on Question 2 with the answer locked in");
            Check.Equal("Reveal Answer", s.Show.Host.StepCaption, "the main button");
        }

        [Test]
        public static void UndoingALifelineGivesItBackWithTheClockStopped()
        {
            Studio s = AtQuestion(6);
            s.Wait(7);
            Check.Equal("23.0", s.Show.Host.Clock, "the clock before the lifeline");
            int recorded = s.Show.History.Count;
            s.Show.UseLifeline(Lifeline.AskAFriend);
            Check.Equal(recorded + 1, s.Show.History.Count, "the lifeline is on the record");
            Check.True(s.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "Ask a Friend is spent");
            Check.Equal("Ask a Friend was used on Question 6", s.Show.UndoDescription, "what is undone");
            s.Wait(20);

            Check.True(s.Show.Undo(), "undone");
            Check.False(s.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "Ask a Friend is back");
            Check.True(s.HostLifeline(Lifeline.AskAFriend).Enabled, "and can be clicked");
            Check.True(s.Show.Player.AskAFriendIcon, "the players see it again");
            Check.Equal(recorded, s.Show.History.Count, "it is off the record");
            Check.Equal("23.0", s.Show.Host.Clock, "the clock shows the time of that moment");
            s.Wait(5);
            Check.Equal("23.0", s.Show.Player.Clock, "and stands still");
            Check.Equal("Restart Clock", s.Show.Host.StepCaption, "the main button restarts it");
            Check.Equal(
                ShowController.UndoneNote
                + "The clock is stopped at 23.0. Click the answer or the lifeline Player 1 asked for, or restart the clock at 30 seconds.",
                s.Show.Host.Hint,
                "the hint");

            s.Click("Restart Clock");
            Check.Equal("30.0", s.Show.Host.Clock, "the next 15 second mark, as after a lifeline");
            Check.Equal(Cues.ClockMusic(6, false, 30), s.Audio.Last, "with the music of that mark");
            s.Wait(1);
            Check.Equal("29.0", s.Show.Host.Clock, "it runs");
            Check.True(s.Engine.Clock.IsRunning, "the clock is running");

            // The lifeline the player really asked for can be clicked without restarting the clock.
            Studio t = AtQuestion(6);
            t.Wait(20);
            t.Show.UseLifeline(Lifeline.AskAFriend);
            t.Show.Undo();
            t.Show.UseLifeline(Lifeline.DoubleDip);
            Check.Equal(QuestionStage.DoubleDipFirstGuess, t.Engine.Stage, "Double Dip in place of Ask a Friend");
            Check.False(t.Engine.IsTeamLifelineUsed(Lifeline.AskAFriend), "Ask a Friend is still in hand");
            Check.Equal(1, t.Show.History.Count(e => e.Kind == ShowEventKind.Lifeline), "one lifeline on the record");
            Check.Equal((int)Lifeline.DoubleDip, t.Show.History.Last().Value, "Double Dip");

            // So can the answer.
            Studio u = AtQuestion(3);
            u.Wait(4);
            u.Show.UseLifeline(Lifeline.Pass);
            Check.Equal("Player 2", u.Show.Host.HotSeat, "passed to Player 2");
            u.Show.Undo();
            Check.Equal("Player 1", u.Show.Host.HotSeat, "Player 1 is back in the Hot Seat");
            Check.True(u.Engine.Contestants[0].HasPass, "with the Pass");
            Check.Equal("11.0", u.Show.Host.Clock, "the clock of that moment");
            u.Show.ChooseAnswer(u.Right);
            Check.Equal(QuestionStage.AnswerLocked, u.Engine.Stage, "the answer is locked in");

            // On Questions 1 to 5 the clock restarts at the full 15 seconds and the looping music comes back.
            Studio v = AtQuestion(3);
            v.Wait(4);
            v.Show.UseLifeline(Lifeline.Pass);
            v.Show.Undo();
            v.Click("Restart Clock");
            Check.Equal("15.0", v.Show.Host.Clock, "15 seconds");
            Check.Equal(SoundNames.Level1QuestionMusic + " (loop)", v.Audio.Last, "the Level 1 music");

            // A clock that waits with no time left is a clock that has run out.
            Studio w = AtQuestion(6);
            w.Now += TimeSpan.FromSeconds(31);
            w.Show.UseLifeline(Lifeline.AskAFriend);
            Check.Equal(QuestionStage.AskAFriendPaused, w.Engine.Stage, "asked for in time, clicked late");
            w.Show.Undo();
            w.Show.Tick();
            Check.Equal(QuestionStage.TimeUpPassRequired, w.Engine.Stage, "time is up again");
        }

        [Test]
        public static void TrustTheComputerUndoneAndUsedAgainLocksInTheSameAnswer()
        {
            Studio s = AtQuestion(6);
            s.NextRandom = 2;
            s.Show.UseLifeline(Lifeline.TrustTheComputer);
            Check.Equal(AnswerChoice.C, s.Engine.SelectedAnswer.Value, "the computer chose C");
            Check.True(s.Show.Undo(), "undone");
            Check.False(s.Engine.IsTeamLifelineUsed(Lifeline.TrustTheComputer), "the lifeline is back");
            Check.False(s.Engine.SelectedAnswer.HasValue, "no answer is locked in");

            s.NextRandom = 0;
            s.Show.UseLifeline(Lifeline.TrustTheComputer);
            Check.Equal(AnswerChoice.C, s.Engine.SelectedAnswer.Value, "the computer's answer for this question stays C");

            // Undone for good, the lifeline chooses afresh on a later question.
            s.Show.Undo();
            s.Show.ChooseAnswer(s.Right);
            s.RevealLocked();
            s.ToNextQuestion();
            s.Open();
            s.NextRandom = 1;
            s.Show.UseLifeline(Lifeline.TrustTheComputer);
            Check.Equal(AnswerChoice.B, s.Engine.SelectedAnswer.Value, "a new choice on Question 7");
        }

        [Test]
        public static void UndoIsOfferedOnlyWhileThereIsAStepToTakeBack()
        {
            var s = new Studio();
            Check.False(s.Show.CanUndo, "not before the show");
            Check.Equal(string.Empty, s.Show.UndoDescription, "nothing to describe");
            Check.False(s.Show.Undo(), "and Undo does nothing");
            s.ToFirstQuestion();
            Check.False(s.Show.CanUndo, "not before the first lifeline or reveal");
            s.Open();
            Check.False(s.Show.CanUndo, "not while the first question is played");

            // A game in which every player goes out: the winnings page offers no undo.
            s.Show.ChooseAnswer(s.Wrong);
            s.RevealLocked();
            while (true)
            {
                Check.True(s.Show.CanUndo, "after a reveal");
                s.ToNextQuestion();
                if (s.Show.Phase == ShowPhase.Winnings)
                {
                    break;
                }

                s.Play(false);
            }

            Check.False(s.Show.CanUndo, "not on the Winnings page");
            Check.False(s.Show.Undo(), "Undo does nothing there");
            Check.Equal(ShowPhase.Winnings, s.Show.Phase, "the winnings stay");
        }

        [Test]
        public static void UndoTakesBackTheSecondChanceAndTheFirstDoubleDipAnswer()
        {
            Studio s = AtLevelFour();
            Check.True(s.Show.CanTakeSecondChance, "the Second Chance is offered");
            string before = Screens(s.Show);
            s.Show.TakeSecondChance();
            Check.True(s.Engine.SecondChanceTaken, "taken");
            Check.Equal("the Second Chance was taken", s.Show.UndoDescription, "what is undone");
            Check.True(s.Show.Undo(), "undone");
            Check.False(s.Engine.SecondChanceTaken, "not taken");
            Check.True(s.Show.CanTakeSecondChance, "and offered again");
            Check.Equal(before, Screens(s.Show), "both screens as before");

            Studio d = AtQuestion(7);
            d.Show.UseLifeline(Lifeline.DoubleDip);
            d.Show.ChooseAnswer(d.Wrong);
            string locked = Screens(d.Show);
            d.Click("Reveal First Answer");
            Check.Equal(QuestionStage.DoubleDipSecondChance, d.Engine.Stage, "the first answer was wrong");
            Check.Equal("the first Double Dip answer to Question 7 was revealed", d.Show.UndoDescription, "what is undone");
            d.Show.Undo();
            Check.Equal(locked, Screens(d.Show), "the first answer is locked in again, not yet revealed");
            Check.True(d.Engine.IsTeamLifelineUsed(Lifeline.DoubleDip), "Double Dip itself stays used");
        }

        /// <summary>A show on the Level 4 money tree page with the Second Chance on offer.</summary>
        private static Studio AtLevelFour()
        {
            var s = new Studio();
            s.ToFirstQuestion();
            for (int i = 1; i < GameEngine.QuestionCount - 1; i++)
            {
                s.PlayAndMoveOn(true);
            }

            s.Play(true);
            s.ClickUntil(() => s.Show.CanTakeSecondChance, "the Second Chance offer");
            return s;
        }

        // ================================================================== the record of results

        [Test]
        public static void TheResultsRecordTellsWhoDidWhatWithoutQuestionsOrAnswers()
        {
            var s = new Studio();
            Check.Equal(string.Empty, s.Show.ResultsRecord(DateTime.Now), "no record before the winnings");
            s.ToFirstQuestion();
            s.PlayAndMoveOn(true);                                  // 1: Player 1 right
            s.Open();                                               // 2: Player 1 passes, Player 2 wrong
            s.Show.UseLifeline(Lifeline.Pass);
            s.Click("Restart Clock");
            s.Show.ChooseAnswer(s.Wrong);
            s.RevealLocked();
            s.ToNextQuestion();
            s.Open();                                               // 3: Player 3 runs out of time (the Pass is used first)
            s.Wait(16);
            s.Click("Use Pass");
            s.Click("Restart Clock");
            s.Wait(16);
            s.Click("Reveal Answer");
            s.ToNextQuestion();
            s.PlayAndMoveOn(true);                                  // 4
            s.PlayAndMoveOn(true);                                  // 5
            s.Open();                                               // 6: Ask a Friend, undone, then Double Dip
            s.Show.UseLifeline(Lifeline.AskAFriend);
            s.Show.Undo();
            s.Show.UseLifeline(Lifeline.DoubleDip);
            s.Show.ChooseAnswer(s.Wrong);
            s.Click("Reveal First Answer");
            s.Click("Restart Clock");
            s.Show.ChooseAnswer(s.Right);
            s.RevealLocked();
            s.ToNextQuestion();
            while (s.Engine.QuestionNumber < GameEngine.QuestionCount)
            {
                s.PlayAndMoveOn(true);
            }

            s.Play(true);
            s.ToNextQuestion();
            Check.Equal(ShowPhase.Winnings, s.Show.Phase, "the winnings");

            string record = s.Show.ResultsRecord(new DateTime(2026, 3, 4, 19, 5, 0));
            string[] lines = record.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            Check.Equal("Show ended: 2026-03-04 19:05", lines[0], "the date and time");
            Check.Equal("Players: Player 1, Player 2, Player 3, Player 4, Player 5, Player 6", lines[1], "the names");
            Check.Equal("Question 1: Player 1 answered correctly.", lines[2], "question 1");
            Check.Equal(
                "Question 2: Player 1 passed the question to Player 2. Player 2 answered wrong and is out.",
                lines[3],
                "question 2");
            Check.Equal(
                "Question 3: Player 3 passed the question to Player 4. Player 4 ran out of time and is out.",
                lines[4],
                "question 3");
            Check.Contains("Question 6: ", lines[7], "question 6");
            Check.Contains(" used Double Dip. ", lines[7], "the lifeline that was used");
            Check.False(record.Contains("Ask a Friend"), "the lifeline that was undone is not on the record");
            Check.Equal(GameEngine.QuestionCount + 6, lines.Length, "two lines on top, fifteen questions, four lines below");
            Check.Equal("Second Chance: " + (s.Engine.SecondChanceTaken ? "taken." : "offered and not taken."), lines[17], "the Second Chance");
            Check.Equal("Result: " + s.Show.Host.Result, lines[18], "the result as the Winnings page words it");
            Check.Equal("Prize: " + MoneyTree.Format(s.Engine.Result.Prize), lines[19], "the prize the game worked out");
            Check.Equal("Winner: " + s.Engine.Result.Player.Name, lines[20], "the winner");

            foreach (Question question in s.Engine.Questions)
            {
                Check.False(record.Contains(question.Lines[0]), "no question text");
                Check.False(record.Contains(question.Topic + " "), "no topic");
                foreach (string choice in question.Choices)
                {
                    Check.False(record.Contains(choice), "no choice");
                }
            }

            // A game that nobody wins.
            var n = new Studio();
            n.ToFirstQuestion();
            while (n.Show.Phase != ShowPhase.Winnings)
            {
                n.PlayAndMoveOn(false);
            }

            string none = n.Show.ResultsRecord(DateTime.Now);
            Check.Contains("Second Chance: Question 15 was not reached.", none, "no Second Chance");
            Check.Contains("Prize: " + MoneyTree.Format(0), none, "no prize");
            Check.Contains("Winner: nobody", none, "no winner");
            Check.Contains("Question 6: Player 6 answered wrong and is out.", none, "the last player out");
        }

        // ================================================================== the show in progress

        /// <summary>A show and the clock it shares with the shows that are resumed from it.</summary>
        private sealed class Pair
        {
            public TimeSpan Now;
            public ShowController First;
        }

        /// <summary>
        /// One thing a host could do next, chosen from what the first show offers, done to every show
        /// that is given. Returns false when the game is over.
        /// </summary>
        private static bool RandomStep(Random random, Pair pair, params ShowController[] shows)
        {
            ShowController lead = shows[0];
            if (lead.Phase == ShowPhase.Winnings)
            {
                return false;
            }

            HostView host = lead.Host;
            var actions = new List<Action<ShowController>>();
            if (host.NeedsAudienceVotes || (host.PollCanBeCorrected && random.Next(6) == 0))
            {
                int a = random.Next(30), b = random.Next(30), c = random.Next(30), d = random.Next(30);
                actions.Add(show => show.SubmitAudienceVotes(a, b, c, d));
            }
            else if (host.StepEnabled)
            {
                actions.Add(show => show.Advance());
                actions.Add(show => show.Advance());
            }

            if (lead.CanTakeSecondChance && random.Next(2) == 0)
            {
                actions.Add(show => show.TakeSecondChance());
            }

            if (host.Phase == ShowPhase.Question)
            {
                HostChoiceView[] choices = host.Choices;
                for (int i = 0; i < choices.Length; i++)
                {
                    if (choices[i].Enabled)
                    {
                        // Right more often than not, so that games get far.
                        var choice = (AnswerChoice)i;
                        bool right = choice == lead.Engine.CurrentQuestion.Correct;
                        for (int weight = right ? 5 : 1; weight > 0; weight--)
                        {
                            actions.Add(show => show.ChooseAnswer(choice));
                        }
                    }
                }

                foreach (HostLifelineView lifeline in host.Lifelines)
                {
                    if (lifeline.Visible && lifeline.Enabled)
                    {
                        Lifeline which = lifeline.Lifeline;
                        actions.Add(show => show.UseLifeline(which));
                    }
                }
            }

            double seconds = random.Next(4) == 0 ? 20 : 1.5;
            if (actions.Count == 0 || random.Next(5) == 0)
            {
                pair.Now += TimeSpan.FromSeconds(seconds);
                foreach (ShowController show in shows)
                {
                    show.Tick();
                }

                return true;
            }

            Action<ShowController> action = actions[random.Next(actions.Count)];
            foreach (ShowController show in shows)
            {
                action(show);
            }

            return true;
        }

        /// <summary>True when a show that is resumed from this moment stands exactly as the show itself does:
        /// no clock is counting down and no timed step is under way.</summary>
        private static bool Still(ShowController show, SavedShow saved)
        {
            return !show.Engine.Clock.IsRunning
                   && saved.State.Wait == ShowController.WaitKind.None
                   && !(saved.State.Phase == ShowPhase.LevelIntro && saved.State.Level == 1 && saved.State.Step == 2);
        }

        [Test]
        public static void AShowThatIsWrittenDownAndReadBackGoesOnExactlyAsTheShowItself()
        {
            int resumed = 0;
            int compared = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var random = new Random(seed);
                var pair = new Pair();
                var names = new[] { "Akira", "Bao = 2", "Chi\nyo \\n", " ", null, "\u5c71\u7530" };
                pair.First = new ShowController(Harness.MakeQuestions(), names, new Recorder(), () => pair.Now, count => 1 % count);

                for (int step = 0; step < 4000; step++)
                {
                    if (pair.First.Phase == ShowPhase.Winnings)
                    {
                        // The show is over: there is nothing left to resume.
                        SavedShow over;
                        Check.False(SavedShow.TryParse(pair.First.Capture().ToText(), out over), "a finished show is not read back");
                        break;
                    }

                    // Written down and read back at every step of the game.
                    SavedShow saved = pair.First.Capture();
                    string text = saved.ToText();
                    SavedShow read;
                    string at = "game " + seed + " step " + step + " (question " + pair.First.Engine.QuestionNumber
                                + ", " + pair.First.Engine.Stage + ", button '" + pair.First.Host.StepCaption + "')";
                    Check.True(SavedShow.TryParse(text, out read), "the saved show is read back at " + at);
                    Check.Equal(text, read.ToText(), "and is the same text at " + at);
                    Check.Equal(saved.Body, pair.First.Capture().Body, "writing it down changes nothing at " + at);

                    // Every so many steps a second show is made from the text and played to the end of
                    // the game - more often from a moment at which nothing is moving.
                    bool still = Still(pair.First, saved);
                    if (still ? step % 12 == seed % 12 : step % 19 == seed % 19)
                    {
                        resumed++;
                        TimeSpan now = pair.Now;
                        var again = new Random(seed * 1000 + step);
                        ShowController original = ShowController.Resume(saved, new Recorder(), () => pair.Now, count => 1 % count);
                        ShowController twin = ShowController.Resume(read, new Recorder(), () => pair.Now, count => 1 % count);
                        Check.True(original != null && twin != null, "the show is resumed at " + at);
                        Check.True(twin.Host.Hint.StartsWith(ShowController.ResumedNote, StringComparison.Ordinal), "the bar says the show was resumed at " + at);
                        Check.False(twin.Engine.Clock.IsRunning, "the clock of a resumed show is stopped at " + at);
                        Check.False(twin.CanUndo, "a resumed show has nothing to undo at " + at);
                        if (still)
                        {
                            compared++;
                            Check.Equal(Screens(pair.First), Screens(twin), "the resumed show stands where the show stood at " + at);
                        }

                        // The show itself cannot be played on twice, so the twin, which went through
                        // the text, is played beside a show resumed from what was never written.
                        ShowController lead = original;
                        for (int more = 0; more < 4000; more++)
                        {
                            if (!RandomStep(again, pair, lead, twin))
                            {
                                break;
                            }

                            if (more % 4 == 0 || lead.Phase == ShowPhase.Winnings)
                            {
                                Check.Equal(Screens(lead), Screens(twin), "after " + (more + 1) + " more steps from " + at);
                                Check.Equal(Dump(lead.History), Dump(twin.History), "the record after " + (more + 1) + " more steps from " + at);
                            }
                        }

                        Check.Equal(ShowPhase.Winnings, twin.Phase, "the resumed show is played to its end from " + at);
                        Check.Equal(lead.ResultsRecord(DateTime.MinValue), twin.ResultsRecord(DateTime.MinValue), "with the same record of results from " + at);
                        pair.Now = now;
                    }

                    if (!RandomStep(random, pair, pair.First))
                    {
                        break;
                    }
                }

                Check.Equal(ShowPhase.Winnings, pair.First.Phase, "game " + seed + " ends");
            }

            Console.WriteLine("      (" + resumed + " resumed shows, " + compared + " from a moment at which nothing moved)");
            Check.True(resumed > 60, "many resumed shows were played (" + resumed + ")");
            Check.True(compared > 40, "many of them from a moment at which nothing moved (" + compared + ")");
        }

        [Test]
        public static void AResumedShowGoesOnLikeTheShowThatWasNeverInterrupted()
        {
            // A scripted game, interrupted after every click at which nothing is moving; the resumed
            // show is then given the rest of the script, and must end exactly as the uninterrupted one.
            var script = new List<Action<Studio>>();
            Action<Action<Studio>> add = script.Add;
            add(s => s.ToFirstQuestion());
            add(s => s.Click("Show Question"));
            add(s => s.Click("Show Choices"));
            add(s => s.Show.ChooseAnswer(s.Wrong));
            add(s => s.Click("Reveal Answer"));
            add(s => s.Click("Next Player In"));
            add(s => s.Click("Next Question"));
            add(s => s.Open());
            add(s => s.Show.UseLifeline(Lifeline.Pass));
            add(s => s.Click("Restart Clock"));
            add(s => s.Show.ChooseAnswer(s.Right));
            add(s => s.Click("Reveal Answer"));
            add(s => s.ToNextQuestion());
            for (int i = 3; i <= 5; i++)
            {
                add(s => s.Play(true));
                add(s => s.Click(s.Engine.QuestionNumber == 5 ? "Go To Break" : "Next Question"));
            }

            add(s => s.Click("Back From Break"));
            add(s => s.ToNextQuestion());
            add(s => s.Open());
            add(s => s.Show.UseLifeline(Lifeline.AskAFriend));
            add(s => s.Click("Restart Clock"));
            add(s => s.Show.ChooseAnswer(s.Right));
            add(s => s.Click("Reveal Answer"));
            add(s => s.ToNextQuestion());
            add(s => s.Open());
            add(s => s.Show.UseLifeline(Lifeline.DoubleDip));
            add(s => s.Show.ChooseAnswer(s.Wrong));
            add(s => s.Click("Reveal First Answer"));
            add(s => s.Click("Restart Clock"));
            add(s => s.Show.ChooseAnswer(s.Right));
            add(s => s.Click("Reveal Answer"));
            add(s => s.ToNextQuestion());
            add(s => s.Open());
            add(s => s.Show.UseLifeline(Lifeline.TrustTheComputer));
            add(s => s.Click("Reveal Answer"));
            add(s => s.ToNextQuestion());
            add(s => s.PlayAndMoveOn(true));
            add(s => s.Open());
            add(s => s.Show.ChooseAnswer(s.Right));
            add(s => s.Click("Go To Break"));
            add(s => s.Click("Back From Break"));
            add(s => s.Click("Reveal Answer"));
            add(s => s.ToNextQuestion());
            add(s => s.Open());
            add(s => s.Show.UseLifeline(Lifeline.AskTheAudience));
            add(s => s.Show.SubmitAudienceVotes(3, 9, 0, 4));
            add(s => s.Wait(4));
            add(s => s.Click("Restart Clock"));
            add(s => s.Show.ChooseAnswer(s.Right));
            add(s => s.Click("Reveal Answer"));
            add(s => s.ToNextQuestion());
            add(s => s.PlayAndMoveOn(true));
            add(s => s.PlayAndMoveOn(true));
            add(s => s.Play(true));

            add(s => s.ClickUntil(() => s.Show.CanTakeSecondChance, "the Second Chance"));
            add(s => s.Show.TakeSecondChance());
            add(s => s.Click("Start Level 4"));
            add(s => s.Play(true));
            add(s => s.Click("Show Winnings"));

            var whole = new Studio();
            whole.NextRandom = 1;
            foreach (Action<Studio> step in script)
            {
                step(whole);
            }

            Check.Equal(ShowPhase.Winnings, whole.Show.Phase, "the script plays a whole game");
            string end = Screens(whole.Show);
            string record = whole.Show.ResultsRecord(DateTime.MinValue);

            int interrupted = 0;
            for (int cut = 0; cut < script.Count; cut++)
            {
                var first = new Studio();
                first.NextRandom = 1;
                for (int i = 0; i <= cut; i++)
                {
                    script[i](first);
                }

                if (first.Show.Phase == ShowPhase.Winnings)
                {
                    continue;
                }

                SavedShow saved;
                Check.True(SavedShow.TryParse(first.Show.Capture().ToText(), out saved), "read back after step " + cut);
                if (!Still(first.Show, saved))
                {
                    continue;
                }

                interrupted++;
                var second = new Studio(saved, first.Now);
                second.NextRandom = 1;
                Check.Equal(Screens(first.Show), Screens(second.Show), "the resumed show stands where the show stood after step " + cut);
                for (int i = cut + 1; i < script.Count; i++)
                {
                    script[i](second);
                }

                Check.Equal(end, Screens(second.Show), "the same end when interrupted after step " + cut);
                Check.Equal(record, second.Show.ResultsRecord(DateTime.MinValue), "the same record when interrupted after step " + cut);
            }

            Check.True(interrupted > 30, "the game was interrupted at many moments (" + interrupted + ")");
        }

        [Test]
        public static void AShowInterruptedWhileSomethingMovesComesBackStandingStill()
        {
            // The clock was counting down: it waits, and restarts at the next 15 second mark.
            Studio s = AtQuestion(7);
            s.Wait(12.5);
            ShowController clock = ShowController.Resume(s.Show.Capture(), s.Audio, () => s.Now);
            Check.True(clock.Engine.ClockHeld, "the clock waits");
            Check.Equal("17.5", clock.Host.Clock, "at the time it showed");
            Check.Equal("Restart Clock", clock.Host.StepCaption, "the main button");
            Check.Equal(
                ShowController.ResumedNote
                + "The clock is stopped at 17.5. Click the answer or the lifeline Player 1 asked for, or restart the clock at 30 seconds.",
                clock.Host.Hint,
                "the bar says what to do next");
            s.Audio.Log.Clear();
            clock.Advance();
            Check.Equal("30.0", clock.Host.Clock, "restarted at 30 seconds");
            Check.Sequence(new[] { Cues.ClockMusic(7, false, 30) }, s.Audio.Log, "with the music of that mark and no other sound");

            // The audience result was waiting for its music to end: it is shown.
            Studio a = AtQuestion(11);
            a.Show.UseLifeline(Lifeline.AskTheAudience);
            a.Show.SubmitAudienceVotes(1, 2, 3, 4);
            Check.False(a.Show.Player.PollVisible, "the result is not shown while the music plays");
            ShowController poll = ShowController.Resume(a.Show.Capture(), null, () => a.Now);
            Check.True(poll.Player.PollVisible, "the result is on the Player Screen");
            Check.Equal("Restart Clock", poll.Host.StepCaption, "the clock can be restarted");
            Check.True(poll.Host.StepEnabled, "at once");

            // The three beeps were playing: the Level 3 money tree page is open.
            Studio b = AtQuestion(10);
            b.Show.ChooseAnswer(b.Right);
            b.RevealLocked();
            b.Click("Show Level 3 Money Tree");
            Check.Equal(ShowPhase.Question, b.Show.Phase, "the three beeps are playing");
            ShowController beeps = ShowController.Resume(b.Show.Capture(), null, () => b.Now);
            Check.Equal(ShowPhase.LevelIntro, beeps.Phase, "the money tree page");
            Check.Equal("Level 3 Money Tree", beeps.Host.Title, "of Level 3");

            // The Level 1 money tree was lighting up: the host starts it again.
            var t = new Studio();
            t.ClickUntil(() => t.Show.Host.StepCaption == "Start Money Tree", "the money tree");
            t.Click("Start Money Tree");
            t.Wait(5);
            ShowController tree = ShowController.Resume(t.Show.Capture(), null, () => t.Now);
            Check.Equal("Start Money Tree", tree.Host.StepCaption, "the main button");
            Check.True(tree.Host.StepEnabled, "can be clicked again");
        }

        [Test]
        public static void AClockInterruptedJustAfterItWasRestartedGetsTheSameTimeAgain()
        {
            // Ask a Friend with 8 seconds left gives 15. The show is written down in the same click as
            // Restart Clock, so the clock still reads 15.0: resumed, it restarts at 15 and not at 30.
            Studio s = AtQuestion(7);
            s.Wait(22);
            s.Show.UseLifeline(Lifeline.AskAFriend);
            s.Click("Restart Clock");
            Check.Equal("15.0", s.Show.Host.Clock, "restarted at 15 seconds");
            ShowController friend = ShowController.Resume(s.Show.Capture(), s.Audio, () => s.Now);
            Check.True(friend.Engine.ClockHeld, "the clock waits");
            Check.Equal("15.0", friend.Host.Clock, "at the time it showed");
            Check.Equal(
                ShowController.ResumedNote
                + ShowController.HeldClockHint("Player 1", false, "15.0", 15),
                friend.Host.Hint,
                "the bar names 15 seconds");
            Check.True(friend.Host.Hint.EndsWith("or restart the clock at 15 seconds.", StringComparison.Ordinal), "in these words");
            s.Audio.Log.Clear();
            friend.Advance();
            Check.Equal("15.0", friend.Host.Clock, "the player gets the 15 seconds of the lifeline, not 30");
            Check.Sequence(new[] { Cues.ClockMusic(7, false, 15) }, s.Audio.Log, "with the music of that mark");

            // A moment later the clock reads 14.9: still 15.
            Studio m = AtQuestion(7);
            m.Wait(22);
            m.Show.UseLifeline(Lifeline.AskAFriend);
            m.Click("Restart Clock");
            m.Wait(0.15);
            ShowController moment = ShowController.Resume(m.Show.Capture(), null, () => m.Now);
            Check.Equal("14.9", moment.Host.Clock, "a moment later");
            moment.Advance();
            Check.Equal("15.0", moment.Host.Clock, "the same 15 seconds");

            // The same after Undo Last Step: the clock that was restarted at 15 comes back at 15.
            Studio u = AtQuestion(7);
            u.Wait(20);
            u.Show.UseLifeline(Lifeline.AskAFriend);
            Check.True(u.Show.Undo(), "undone");
            Check.Equal("10.0", u.Show.Host.Clock, "the clock of that moment");
            u.Click("Restart Clock");
            Check.Equal("15.0", u.Show.Host.Clock, "restarted at 15 seconds");
            ShowController undone = ShowController.Resume(u.Show.Capture(), null, () => u.Now);
            Check.True(undone.Host.Hint.EndsWith("or restart the clock at 15 seconds.", StringComparison.Ordinal), "the bar names 15 seconds");
            undone.Advance();
            Check.Equal("15.0", undone.Host.Clock, "not 30");

            // Question 11 (45 seconds): a restart at 30 comes back as 30, a question just opened as 45.
            Studio q = AtQuestion(11);
            q.Wait(20);
            q.Show.UseLifeline(Lifeline.AskAFriend);
            q.Click("Restart Clock");
            Check.Equal("30.0", q.Show.Host.Clock, "25 seconds left become 30");
            ShowController thirty = ShowController.Resume(q.Show.Capture(), null, () => q.Now);
            thirty.Advance();
            Check.Equal("30.0", thirty.Host.Clock, "not 45");

            Studio o = AtQuestion(11);
            ShowController opened = ShowController.Resume(o.Show.Capture(), null, () => o.Now);
            opened.Advance();
            Check.Equal("45.0", opened.Host.Clock, "the full time of the question");
        }

        [Test]
        public static void ASavedShowThatIsDamagedOrCannotBeIsNotRead()
        {
            Studio s = AtQuestion(8);
            s.Show.UseLifeline(Lifeline.DoubleDip);
            s.Show.ChooseAnswer(s.Wrong);
            SavedShow good = s.Show.Capture();
            string text = good.ToText();
            SavedShow read;
            Check.True(SavedShow.TryParse(text, out read), "the text itself is read");
            Check.Equal(8, read.QuestionNumber, "the question");
            Check.Equal("at Question 8", read.Where, "in words");
            Check.Sequence(s.Engine.Contestants.Select(c => c.Name), read.ContestantNames, "the names");
            Check.Equal(Dump(s.Engine.Questions.Select(q => q.ToString() + "|" + string.Join("|", q.Choices) + "|" + q.Correct + "|" + q.SourcePath)),
                Dump(read.Questions.Select(q => q.ToString() + "|" + string.Join("|", q.Choices) + "|" + q.Correct + "|" + q.SourcePath)),
                "the questions as they were imported");
            Check.True(SavedShow.TryParse("\uFEFF" + text.Replace("\r\n", "\n") + "\n\n", out read), "other line ends and a mark in front do no harm");

            Check.False(SavedShow.TryParse(null, out read), "nothing");
            Check.True(read == null, "no show comes out");
            Check.False(SavedShow.TryParse(string.Empty, out read), "an empty text");
            Check.False(SavedShow.TryParse("hello", out read), "another text");
            Check.False(SavedShow.TryParse(text.Replace(SavedShow.HeaderName + " 1", SavedShow.HeaderName + " 2"), out read), "another version");
            Check.False(SavedShow.TryParse(text.Substring(0, text.Length - "end\r\n".Length), out read), "without its last line");

            // Cut short anywhere (a power cut in the middle of writing).
            for (int length = 0; length < text.Length - 2; length += 37)
            {
                Check.False(SavedShow.TryParse(text.Substring(0, length), out read), "cut short after " + length + " characters");
            }

            Check.True(SavedShow.TryParse(text.Substring(0, text.Length - 2), out read), "the last line end may be missing");
            Check.False(SavedShow.TryParse(text.Substring(0, text.Length - 3), out read), "but not a letter of the last line");

            // One character changed anywhere, one line lost or doubled anywhere.
            var random = new Random(5);
            for (int i = 0; i < 400; i++)
            {
                int at = random.Next(text.Length);
                char other = (char)(text[at] == 'x' ? 'y' : 'x');
                if (text[at] == '\r' || text[at] == '\n')
                {
                    continue;
                }

                string changed = text.Substring(0, at) + other + text.Substring(at + 1);
                Check.False(SavedShow.TryParse(changed, out read), "character " + at + " changed");
            }

            string[] lines = text.Split(new[] { "\r\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length - 1; i++)
            {
                var without = new List<string>(lines);
                without.RemoveAt(i);
                Check.False(SavedShow.TryParse(string.Join("\r\n", without), out read), "line " + i + " lost");
                var twice = new List<string>(lines);
                twice.Insert(i, lines[i]);
                Check.False(SavedShow.TryParse(string.Join("\r\n", twice), out read), "line " + i + " doubled");
            }

            // A text that is whole and unchanged but tells of a show that cannot be.
            Func<Action<ControllerState>, string> with = change =>
            {
                ControllerState state = s.Show.Capture().State;
                change(state);
                return new SavedShow(s.Engine.Questions.ToList(), good.Game, state, DateTime.Now).ToText();
            };
            Check.True(SavedShow.TryParse(with(state => { }), out read), "unchanged, it is read");
            Check.False(SavedShow.TryParse(with(state => state.Phase = ShowPhase.Winnings), out read), "the winnings are never written down");
            Check.False(SavedShow.TryParse(with(state => state.Phase = ShowPhase.Opening), out read), "the opening in the middle of Question 8");
            Check.False(SavedShow.TryParse(with(state => state.Phase = ShowPhase.LevelIntro), out read), "a money tree page in the middle of Question 8");
            Check.False(SavedShow.TryParse(with(state => state.Beat = ShowController.Beat.Ready), out read), "a question not yet shown with an answer locked in");
            Check.False(SavedShow.TryParse(with(state => state.Beat = ShowController.Beat.After), out read), "a question revealed that is not");
            Check.False(SavedShow.TryParse(with(state => state.Moved = true), out read), "moved on in the middle of the question");
            Check.False(SavedShow.TryParse(with(state => state.Blank = true), out read), "a blank screen in the middle of the question");
            Check.False(SavedShow.TryParse(with(state => state.BreakStage = 1), out read), "the break of Question 10 on Question 8");
            Check.False(SavedShow.TryParse(with(state => state.BreakStage = 3), out read), "a break that does not exist");
            Check.False(SavedShow.TryParse(with(state => state.PollVisible = true), out read), "an audience result without the audience");
            Check.False(SavedShow.TryParse(with(state => state.Wait = ShowController.WaitKind.ThreeBeeps), out read), "three beeps on Question 8");
            Check.False(SavedShow.TryParse(with(state => state.After = new[] { ShowController.AfterStep.NextQuestion }), out read), "steps after a reveal that has not happened");
            Check.False(SavedShow.TryParse(with(state => state.Pick = 4), out read), "a fifth choice");
            Check.False(SavedShow.TryParse(with(state => state.PickQuestion = 16), out read), "a sixteenth question");
            Check.False(SavedShow.TryParse(with(state => state.History = new[] { new ShowEvent(9, ShowEventKind.Answer, 1, 1, 0) }), out read), "the record of a question not yet reached");
            Check.False(SavedShow.TryParse(with(state => state.History = new[] { new ShowEvent(8, ShowEventKind.Lifeline, 7, 1, 0) }), out read), "a seventh player");
            Check.False(SavedShow.TryParse(with(state => state.History = new[] { new ShowEvent(8, ShowEventKind.Lifeline, 1, 9, 0) }), out read), "a lifeline that does not exist");

            // The steps after a reveal must be steps that follow that question.
            Studio r = AtQuestion(4);
            r.Show.ChooseAnswer(r.Right);
            r.Click("Reveal Answer");
            SavedShow revealed = r.Show.Capture();
            Func<ShowController.AfterStep[], string> after = steps =>
            {
                ControllerState state = r.Show.Capture().State;
                state.After = steps;
                return new SavedShow(r.Engine.Questions.ToList(), revealed.Game, state, DateTime.Now).ToText();
            };
            Check.True(SavedShow.TryParse(after(new[] { ShowController.AfterStep.NextQuestion }), out read), "Next Question after Question 4");
            Check.False(SavedShow.TryParse(after(new ShowController.AfterStep[0]), out read), "nothing to do after a reveal");
            Check.False(SavedShow.TryParse(after(new[] { ShowController.AfterStep.ShowWinnings }), out read), "the winnings after Question 4");
            Check.False(SavedShow.TryParse(after(new[] { ShowController.AfterStep.NextPlayerIn, ShowController.AfterStep.NextQuestion }), out read), "a next player after a right answer");

            // Texts damaged at random never do worse than not being read.
            for (int i = 0; i < 300; i++)
            {
                var damaged = new System.Text.StringBuilder(text);
                for (int hits = random.Next(1, 4); hits > 0; hits--)
                {
                    int at = random.Next(damaged.Length);
                    switch (random.Next(3))
                    {
                        case 0:
                            damaged.Remove(at, Math.Min(random.Next(1, 40), damaged.Length - at));
                            break;
                        case 1:
                            damaged.Insert(at, (char)random.Next(32, 127));
                            break;
                        default:
                            damaged[at] = (char)random.Next(1, 0x3000);
                            break;
                    }
                }

                SavedShow.TryParse(damaged.ToString(), out read);
            }
        }

        [Test]
        public static void TheShowInProgressIsKeptAsAFileAndTheResultsAreAddedToAnother()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "omhs-tests-" + Guid.NewGuid().ToString("N"));
            var problems = new List<Exception>();
            Action<Exception> listener = ShowStore.ProblemFound;
            ShowStore.ProblemFound = problems.Add;
            try
            {
                // The folder is made when the first file is written.
                var store = new ShowStore(System.IO.Path.Combine(folder, "kept"));
                SavedShow read;
                Check.False(store.HasShow, "no show at first");
                Check.Equal(SavedShowFound.None, store.Read(out read), "nothing to read");

                Studio s = AtQuestion(2);
                Check.True(store.Save(s.Show.Capture()), "saved");
                Check.True(store.HasShow, "the file is there");
                Check.Sequence(new[] { ShowStore.ShowFileName }, System.IO.Directory.GetFiles(System.IO.Path.Combine(folder, "kept")).Select(System.IO.Path.GetFileName), "and no other file beside it");
                DateTime written = System.IO.File.GetLastWriteTimeUtc(store.ShowPath);
                System.IO.File.SetLastWriteTimeUtc(store.ShowPath, written.AddDays(-1));
                Check.True(store.Save(s.Show.Capture()), "saved again");
                Check.Equal(written.AddDays(-1), System.IO.File.GetLastWriteTimeUtc(store.ShowPath), "the same show is not written twice");

                s.Show.ChooseAnswer(s.Wrong);
                s.Click("Reveal Answer");
                Check.True(store.Save(s.Show.Capture()), "the next step is written over the old file");
                Check.Sequence(new[] { ShowStore.ShowFileName }, System.IO.Directory.GetFiles(System.IO.Path.Combine(folder, "kept")).Select(System.IO.Path.GetFileName), "still one file");
                Check.Equal(SavedShowFound.Readable, new ShowStore(System.IO.Path.Combine(folder, "kept")).Read(out read), "another run of the program finds it");
                Check.Equal(s.Show.Capture().Body, read.Body, "as it was written");
                ShowController resumed = ShowController.Resume(read, null, () => s.Now);
                Check.Equal(Screens(s.Show), Screens(resumed), "and resumes it");
                Check.True(store.HasShow, "reading leaves the file where it is");

                // A file that cannot be read is set aside, once.
                System.IO.File.WriteAllText(store.UnreadablePath, "an older one");
                System.IO.File.WriteAllText(store.ShowPath, System.IO.File.ReadAllText(store.ShowPath).Replace("Topic 3", "Topic X"));
                Check.Equal(SavedShowFound.Unreadable, store.Read(out read), "a changed file is not read");
                Check.True(read == null, "no show comes out");
                Check.False(store.HasShow, "the file is gone from its place");
                Check.Contains("Topic X", System.IO.File.ReadAllText(store.UnreadablePath), "and set aside in place of the older one");
                Check.Equal(SavedShowFound.None, store.Read(out read), "the next start finds nothing");

                // Taken away when the show is over.
                Check.True(store.Save(s.Show.Capture()), "saved once more (the same show as before the damage)");
                Check.True(store.HasShow, "written although it is the show that was written last: the file was gone");
                store.Delete();
                Check.False(store.HasShow, "deleted");
                Check.False(System.IO.File.Exists(store.UnreadablePath), "and with it the copy that was set aside: it holds the answers too");
                store.Delete();

                // The copy that was set aside goes as well when there is no show in progress beside it.
                System.IO.File.WriteAllText(store.UnreadablePath, "set aside earlier");
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "kept", "Other.txt"), "not the program's");
                store.Delete();
                Check.Sequence(new[] { "Other.txt" }, System.IO.Directory.GetFiles(System.IO.Path.Combine(folder, "kept")).Select(System.IO.Path.GetFileName), "only the program's own files are taken away");
                System.IO.File.Delete(System.IO.Path.Combine(folder, "kept", "Other.txt"));

                // Results are added, never written over.
                Check.False(store.AppendResults(string.Empty), "nothing to add");
                Check.True(store.AppendResults("Show ended: one\r\nWinner: nobody\r\n"), "the first show");
                Check.True(store.AppendResults("Show ended: two"), "the second show");
                Check.Equal(
                    "Show ended: one\r\nWinner: nobody\r\n\r\nShow ended: two\r\n\r\n",
                    System.IO.File.ReadAllText(store.ResultsPath),
                    "both, with an empty line after each");
                Check.Equal(0, problems.Count, "no problem so far");

                // A folder that cannot be written to: no file, no exception, and one note for the log.
                string blocked = System.IO.Path.Combine(folder, "a file");
                System.IO.File.WriteAllText(blocked, "in the way");
                var nowhere = new ShowStore(System.IO.Path.Combine(blocked, "below"));
                Check.False(nowhere.Save(s.Show.Capture()), "not saved");
                Check.False(nowhere.Save(s.Show.Capture()), "not saved the second time either");
                Check.False(nowhere.AppendResults("Show ended: three"), "no results");
                Check.False(nowhere.HasShow, "no show");
                Check.Equal(SavedShowFound.None, nowhere.Read(out read), "nothing to read");
                nowhere.Delete();
                Check.Equal(2, problems.Count, "one note for the show that could not be saved and one for the results");

                // A listener that fails does not reach the show.
                ShowStore.ProblemFound = problem => { throw new InvalidOperationException("the log is broken"); };
                Check.False(new ShowStore(System.IO.Path.Combine(blocked, "below")).Save(s.Show.Capture()), "still only not saved");
            }
            finally
            {
                ShowStore.ProblemFound = listener;
                if (System.IO.Directory.Exists(folder))
                {
                    System.IO.Directory.Delete(folder, true);
                }
            }
        }

        [Test]
        public static void TheShowTellsWhenAStepWasTakenAndNotWhileTheClockCountsDown()
        {
            var s = new Studio();
            int steps = 0;
            s.Show.StepTaken += (sender, e) => steps++;
            s.ToFirstQuestion();
            Check.True(steps > 20, "every click on the way to Question 1 is a step");
            s.Open();
            steps = 0;
            for (int i = 0; i < 100; i++)
            {
                s.Wait(0.1);
            }

            Check.Equal(0, steps, "ten seconds of the clock counting down are no step");
            s.Wait(6);
            Check.Equal(1, steps, "the clock running out is one");
            s.Wait(3);
            Check.Equal(1, steps, "and no more after that");
            s.Show.UseLifeline(Lifeline.Pass);
            Check.Equal(2, steps, "a lifeline");
            s.Click("Restart Clock");
            s.Show.ChooseAnswer(s.Right);
            s.Click("Reveal Answer");
            Check.Equal(5, steps, "the clock restarted, an answer, the reveal");
            s.Show.Undo();
            Check.Equal(6, steps, "and Undo Last Step");
        }

        // ---------------------------------------------------------------- what the host is told (HostNotices)

        private static Question NoticeQuestion(string text, string a = "Naruto", string b = "Bleach", string c = "One Piece", string d = "Akira")
        {
            return new Question("Anime", new[] { text, string.Empty, string.Empty }, new[] { a, b, c, d }, AnswerChoice.A, text + ".txt");
        }

        [Test]
        public static void QuestionsAreNamedAsAListTheHostCanRead()
        {
            Check.Equal(string.Empty, HostNotices.QuestionList(null), "no list");
            Check.Equal(string.Empty, HostNotices.QuestionList(new int[0]), "an empty list");
            Check.Equal("Question 4", HostNotices.QuestionList(new[] { 4 }), "one");
            Check.Equal("Questions 4 and 9", HostNotices.QuestionList(new[] { 4, 9 }), "two");
            Check.Equal("Questions 5 and 6", HostNotices.QuestionList(new[] { 5, 6 }), "two neighbours are not a run");
            Check.Equal("Questions 4, 9 and 12 to 15", HostNotices.QuestionList(new[] { 4, 9, 12, 13, 14, 15 }), "a run of three or more");
            Check.Equal("Questions 1 to 15", HostNotices.QuestionList(Enumerable.Range(1, 15).ToList()), "all of them");
        }

        [Test]
        public static void TheSameQuestionInTwoRowsIsFoundByItsFileAndByItsText()
        {
            var questions = new Question[15];
            var files = new string[15];
            for (int i = 0; i < 15; i++)
            {
                questions[i] = NoticeQuestion("Which show is number " + (i + 1) + "?");
                files[i] = @"C:\Quiz\" + (i + 1) + ".txt";
            }

            Check.Equal(0, HostNotices.SameQuestions(questions, files).Count, "fifteen different questions");
            Check.Equal(0, HostNotices.SameQuestions(null, null).Count, "no questions at all");
            Check.Equal(0, HostNotices.SameQuestions(new Question[15], new string[15]).Count, "an empty list");

            // The same text in another file: other capitals and blanks, the choices in another order.
            questions[5] = NoticeQuestion("  which SHOW is  number 5? ", "Akira", "One Piece", "Bleach", "naruto");
            IList<IList<int>> same = HostNotices.SameQuestions(questions, files);
            Check.Equal(1, same.Count, "one pair");
            Check.Sequence(new[] { 5, 6 }, same[0], "Questions 5 and 6");
            Check.Equal(1, HostNotices.SameQuestions(questions, null).Count, "found without the files as well");

            // The same file in two rows, whatever the capitals of its path; and a third row with the
            // text of the pair above joins that pair.
            files[11] = @"c:\quiz\2.TXT";
            questions[14] = NoticeQuestion("Which show is number 5?");
            same = HostNotices.SameQuestions(questions, files);
            Check.Equal(2, same.Count, "two groups");
            Check.Sequence(new[] { 2, 12 }, same[0], "the file used twice comes first: it has the lower number");
            Check.Sequence(new[] { 5, 6, 15 }, same[1], "three rows with one question");

            // A row without a question is not looked at, and a file that is not known is no file.
            questions[1] = null;
            files[2] = string.Empty;
            files[3] = string.Empty;
            same = HostNotices.SameQuestions(questions, files);
            Check.Equal(1, same.Count, "only the three rows are left");
            Check.Sequence(new[] { 5, 6, 15 }, same[0], "the three rows");
        }

        [Test]
        public static void BeforeTheShowStartsTheHostIsAskedOnceAboutAllThatNeedsALook()
        {
            var none = new List<IList<int>>();
            Check.True(HostNotices.StartQuestion(null, null) == null, "nothing to ask about");
            Check.True(HostNotices.StartQuestion(new int[0], none) == null, "nothing to ask about, with empty lists");

            Check.Equal(
                "The file of Question 7 could not be read again. The copy imported earlier will be used.\r\n\r\nStart the show anyway?",
                HostNotices.StartQuestion(new[] { 7 }, none),
                "one file is gone");
            Check.Equal(
                "The files of Questions 7 and 9 could not be read again. The copies imported earlier will be used.\r\n\r\nStart the show anyway?",
                HostNotices.StartQuestion(new[] { 7, 9 }, null),
                "two files are gone");
            Check.Equal(
                "Questions 5 and 6 are the same question.\r\n\r\nStart the show anyway?",
                HostNotices.StartQuestion(null, new List<IList<int>> { new[] { 5, 6 } }),
                "the same question twice");
            Check.Equal(
                "The files of Questions 1 to 15 could not be read again. The copies imported earlier will be used.\r\n\r\n"
                + "Questions 2 and 12 are the same question.\r\n\r\n"
                + "Questions 5, 6 and 15 are the same question.\r\n\r\n"
                + "Start the show anyway?",
                HostNotices.StartQuestion(Enumerable.Range(1, 15).ToList(), new List<IList<int>> { new[] { 2, 12 }, new[] { 5, 6, 15 } }),
                "everything in one question");
            Check.True(HostNotices.StartQuestion(null, new List<IList<int>> { null, new[] { 3 } }) == null, "a group of one is no group");
        }

        [Test]
        public static void TheWelcomePageSaysWhatIsWrongWithTheSounds()
        {
            Check.Equal(string.Empty, HostNotices.SoundsNotice(0, 60, null), "all is well");
            Check.Equal(string.Empty, HostNotices.SoundsNotice(0, 60, new string[0]), "all is well, with an empty list");
            Check.Equal(
                "This copy of the program has no sounds: the show will run silently.",
                HostNotices.SoundsNotice(60, 60, null),
                "the small build without sounds");
            Check.Equal(
                "1 sound of the show is missing from this copy of the program: nothing will be heard at that moment of the show.",
                HostNotices.SoundsNotice(1, 60, null),
                "one sound is missing");
            Check.Equal(
                "3 sounds of the show are missing from this copy of the program: nothing will be heard at those moments of the show.",
                HostNotices.SoundsNotice(3, 60, null),
                "three are missing");
            Check.Equal(
                "1 file in the Sounds folder cannot be played and the built-in sound is used instead: OpeningTheme.wav.",
                HostNotices.SoundsNotice(0, 60, new[] { "OpeningTheme.wav" }),
                "one file that cannot be played");
            Check.Equal(
                "3 files in the Sounds folder cannot be played and the built-in sounds are used instead: a.wav, b.wav, c.wav.",
                HostNotices.SoundsNotice(0, 60, new[] { "a.wav", "b.wav", "c.wav" }),
                "three files");
            Check.Equal(
                "7 files in the Sounds folder cannot be played and the built-in sounds are used instead: a.wav, b.wav, c.wav, d.wav, e.wav and 2 more.",
                HostNotices.SoundsNotice(0, 60, new[] { "a.wav", "b.wav", "c.wav", "d.wav", "e.wav", "f.wav", "g.wav" }),
                "more files than a sentence names");

            // Without built-in sounds nothing is used instead.
            Check.Equal(
                "This copy of the program has no sounds: the show will run silently. 2 files in the Sounds folder cannot be played: a.wav, b.wav.",
                HostNotices.SoundsNotice(60, 60, new[] { "a.wav", "b.wav" }),
                "no sounds, and files that cannot be played");
            Check.Equal(string.Empty, HostNotices.SoundsNotice(0, 0, null), "a show that calls for no sound");
        }

        [Test]
        public static void TheHostIsAskedBeforeANewShowReplacesASavedOne()
        {
            Check.Equal(
                "A show that was interrupted at Question 9 (24/12/2026 14:05) is still saved. Starting a new show discards it: "
                + "it can then no longer be resumed.\r\n\r\nStart the new show?",
                HostNotices.DiscardSavedShowQuestion("at Question 9", "24/12/2026 14:05"),
                "where it stood and when");
            Check.Equal(
                "A show that was interrupted before Question 6 is still saved. Starting a new show discards it: "
                + "it can then no longer be resumed.\r\n\r\nStart the new show?",
                HostNotices.DiscardSavedShowQuestion(" before Question 6 ", null),
                "without a time");
            Check.Contains("A show that was interrupted is still saved.", HostNotices.DiscardSavedShowQuestion(null, " "), "with nothing known of it");

            // The words the saved show has for where it stood fit into the question.
            Studio s = AtQuestion(9);
            SavedShow saved = s.Show.Capture();
            Check.Contains("interrupted at Question 9 ", HostNotices.DiscardSavedShowQuestion(saved.Where, "now"), "from a saved show");
        }

        [Test]
        public static void TheWelcomePageSaysWhichDisplayThePlayerScreenWillTake()
        {
            Check.Equal(string.Empty, HostNotices.StartDisplayLine(1, 1, 1), "one display: nothing");
            Check.Equal(string.Empty, HostNotices.StartDisplayLine(0, 0, 0), "no display that Windows knows of");
            Check.Equal(
                "When the show starts, the Player Screen opens full screen on display 2. This window is on display 1: "
                + "if the room can see it here, drag it to the other display before you click Start The Show.",
                HostNotices.StartDisplayLine(2, 2, 1),
                "two displays");
            Check.Contains("on display 1. This window is on display 2:", HostNotices.StartDisplayLine(2, 1, 2), "the other way round");
            Check.Contains("on display 3. This window is on display 1:", HostNotices.StartDisplayLine(3, 3, 1), "three displays");
            Check.Equal(string.Empty, HostNotices.StartDisplayLine(2, 2, 2), "both on one display: nothing sure to say");
            Check.Equal(string.Empty, HostNotices.StartDisplayLine(2, 0, 1), "a display without a number");
            Check.Equal(string.Empty, HostNotices.StartDisplayLine(2, 2, 0), "a window without a display");
        }

        [Test]
        public static void ADisplayHasTheNumberWindowsGivesIt()
        {
            Check.Equal(1, HostNotices.DisplayNumber(@"\\.\DISPLAY1", 0), "the first display");
            Check.Equal(2, HostNotices.DisplayNumber(@"\\.\DISPLAY2", 0), "the number is read from the name, not from the place in the list");
            Check.Equal(12, HostNotices.DisplayNumber(@"\\.\DISPLAY12", 3), "two digits");
            Check.Equal(3, HostNotices.DisplayNumber("\\\\.\\DISPLAY3\0left over", 0), "leftovers behind a zero character are not read");
            Check.Equal(4, HostNotices.DisplayNumber("Projector", 3), "a name without a number: the place in the list");
            Check.Equal(1, HostNotices.DisplayNumber(null, 0), "no name");
            Check.Equal(2, HostNotices.DisplayNumber(string.Empty, 1), "an empty name");
            Check.Equal(1, HostNotices.DisplayNumber("DISPLAY0", 0), "a zero is no number of a display");
            Check.Equal(1, HostNotices.DisplayNumber("Display", -5), "a place before the list");
        }

        [Test]
        public static void TheBarSaysWhereThePlayerScreenIsWhileAShowRuns()
        {
            Check.Equal(string.Empty, HostNotices.DisplayLine(false, 1, true, 1, false, true, null), "no show: nothing");
            Check.Equal(string.Empty, HostNotices.DisplayLine(false, 2, true, 2, true, false, "Help"), "no show, two displays: nothing");

            // One display, however the Player Screen stands.
            Check.Equal(HostNotices.OneDisplay, HostNotices.DisplayLine(true, 1, true, 1, false, true, null), "one display");
            Check.Equal(
                HostNotices.OneDisplayWithoutPlayerScreen,
                HostNotices.DisplayLine(true, 1, false, 0, false, false, null),
                "one display, Player Screen hidden");
            Check.Equal(
                HostNotices.OneDisplayWithoutPlayerScreen,
                HostNotices.DisplayLine(true, 0, false, 0, false, false, null),
                "no display that Windows knows of");
            Check.Contains("behind this window", HostNotices.OneDisplay, "where the Player Screen is");
            Check.Contains("right and wrong marks", HostNotices.OneDisplay, "what the room would see");
            Check.Contains("not on screen", HostNotices.OneDisplayWithoutPlayerScreen, "that the Player Screen is away");
            Check.Contains("right and wrong marks", HostNotices.OneDisplayWithoutPlayerScreen, "what the room would see, here too");

            Check.Equal("Player Screen is on display 2.", HostNotices.DisplayLine(true, 2, true, 2, true, false, null), "two displays, all as it should be");
            Check.Equal("Player Screen is on display 3.", HostNotices.DisplayLine(true, 3, true, 3, true, false, null), "three displays");
            Check.Equal(
                "Player Screen is on display 2, not full screen (F11).",
                HostNotices.DisplayLine(true, 2, true, 2, false, false, null),
                "taken out of full screen");
            Check.Equal(
                "Player Screen is on display 1, the same display as this window: Player Screen > Move To Next Display puts it on the other one.",
                HostNotices.DisplayLine(true, 2, true, 1, true, true, "Help"),
                "both windows on one of two displays");
            Check.Equal(
                "The Player Screen is not on screen: the Player Screen menu shows it again.",
                HostNotices.DisplayLine(true, 2, false, 0, false, false, null),
                "hidden or put aside");
            Check.Equal(
                "Warning: The window \"How To Run The Show\" is covering the Player Screen on display 2. Move it back to this display or close it.",
                HostNotices.DisplayLine(true, 2, true, 2, true, false, " How To Run The Show "),
                "the help lies on the Player Screen");
            Check.Equal(
                "Warning: A window of the program is covering the Player Screen on display 2. Move it back to this display or close it.",
                HostNotices.DisplayLine(true, 2, true, 2, true, false, string.Empty),
                "a window without a title");
        }
    }
}
