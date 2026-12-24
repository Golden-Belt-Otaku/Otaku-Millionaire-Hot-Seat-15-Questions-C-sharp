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
    }
}
