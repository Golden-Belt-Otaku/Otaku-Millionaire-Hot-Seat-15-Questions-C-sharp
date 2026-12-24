using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Otaku_Millionaire_Hot_Seat.Audio;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Show
{
    /// <summary>
    /// Runs the show. The host's screen tells it what the host clicked; it applies the rules through the
    /// <see cref="GameEngine"/>, starts the right sound, and describes what the Player Screen
    /// (<see cref="Player"/>) and the host's screen (<see cref="Host"/>) show. It contains no user interface.
    /// </summary>
    public sealed class ShowController
    {
        /// <summary>Length of the money tree animation of Level 1, in seconds.</summary>
        public const int TreeAnimationSeconds = 31;

        /// <summary>Caption above the amount at the end of the game.</summary>
        public const string PrizeCaption = "Total Prize Won";

        /// <summary>The general rules shown on the Level 1 money tree screen.</summary>
        public const string GeneralRules =
            "1. First question is worth ¥100.\r\n" +
            "2. Question 15 will depend on how well you do.\r\n" +
            "3. In order to stop the clock, you must use a lifeline\r\n" +
            "or say with your answer, \"Final Answer.\"\r\n" +
            "4. Guess an answer and get it wrong, two things\r\n" +
            "happen: First, the prize money shrinks. Second, you\r\n" +
            "are out of the game.\r\n" +
            "5. Last player in the game or the player\r\n" +
            "facing Question 15 will be the only player\r\n" +
            "that will get a prize.";

        private static readonly string[] LevelRules =
        {
            "1. General Otaku Knowledge\r\n2. Five Questions\r\n3. 15 Seconds",
            "1. Anime or Manga Knowledge\r\n2. Five Questions\r\n3. 30 Seconds",
            "1. Hard Anime or Manga Knowledge\r\n2. Four Questions\r\n3. 45 Seconds",
            "1. One Question\r\n2. Question may not be in the Otaku Realm.\r\n3. 45 Seconds"
        };

        private static readonly Lifeline[] LifelineOrder =
        {
            Lifeline.Pass, Lifeline.AskAFriend, Lifeline.TrustTheComputer, Lifeline.DoubleDip, Lifeline.AskTheAudience
        };

        /// <summary>Where a question stands from the host's point of view.</summary>
        private enum Beat
        {
            /// <summary>The question is loaded; nothing of it is shown yet.</summary>
            Ready,

            /// <summary>The question text is shown.</summary>
            Shown,

            /// <summary>The choices are shown: the clock, the answers and the lifelines are in play.</summary>
            Play,

            /// <summary>The answer has been revealed; what remains are the steps that lead away from it.</summary>
            After
        }

        /// <summary>A step that leads away from a revealed question.</summary>
        private enum AfterStep
        {
            NextPlayerIn,
            NextQuestion,
            GoToBreak,
            BackFromBreak,
            ToLevelThree,
            ToLevelFour,
            ShowWinnings
        }

        /// <summary>What the main button does right now.</summary>
        private sealed class Step
        {
            public string Caption;
            public string Hint;
            public bool Enabled;
            public bool NeedsAudienceVotes;
            public Action Run;

            public Step(string caption, string hint, Action run)
            {
                Caption = caption;
                Hint = hint;
                Run = run;
                Enabled = run != null;
            }
        }

        private readonly GameEngine _engine;
        private readonly IAudioPlayer _audio;
        private readonly Func<TimeSpan> _now;
        private readonly List<AfterStep> _after = new List<AfterStep>();

        private ShowPhase _phase = ShowPhase.Opening;
        private int _step;
        private int _level;
        private Beat _beat = Beat.Ready;
        private bool _moved;
        private int _breakStage;
        private bool _pollVisible;
        private bool _safeHavenJustWon;
        private bool _blank;
        private TimeSpan _animationStart;
        private int _animationTick;
        private Action _dueAction;
        private TimeSpan _dueAt;
        private string _waitCaption = string.Empty;
        private string _waitHint = string.Empty;
        private string _heldTopic = string.Empty;
        private string _heldValue = string.Empty;
        private string _heldClock = string.Empty;
        private string _lastClock = string.Empty;
        private PlayerView _player;
        private HostView _host;

        /// <param name="questions">The fifteen questions in the order they are asked.</param>
        /// <param name="contestantNames">Up to six names in line order; null or blank entries become
        /// "Player 1" to "Player 6".</param>
        /// <param name="audio">Where the sounds are played; null plays nothing.</param>
        /// <param name="timeSource">Time source for the clock and the timed steps; null uses a stopwatch.</param>
        /// <param name="randomIndex">Random source for Trust the Computer; null uses the engine's own.</param>
        public ShowController(
            IList<Question> questions,
            IList<string> contestantNames = null,
            IAudioPlayer audio = null,
            Func<TimeSpan> timeSource = null,
            Func<int, int> randomIndex = null)
        {
            if (timeSource == null)
            {
                Stopwatch watch = Stopwatch.StartNew();
                timeSource = () => watch.Elapsed;
            }

            _now = timeSource;
            _audio = audio ?? new SilentAudioPlayer();
            _engine = new GameEngine(questions, contestantNames, timeSource, randomIndex);
        }

        /// <summary>Raised after anything changed that either screen shows.</summary>
        public event EventHandler Changed;

        /// <summary>The rules and the state of the game.</summary>
        public GameEngine Engine
        {
            get { return _engine; }
        }

        /// <summary>Where the sounds are played.</summary>
        public IAudioPlayer Audio
        {
            get { return _audio; }
        }

        /// <summary>The part of the show the host is in.</summary>
        public ShowPhase Phase
        {
            get { return _phase; }
        }

        /// <summary>What the Player Screen shows now. A new object is handed out after every change.</summary>
        public PlayerView Player
        {
            get { return _player ?? (_player = BuildPlayer()); }
        }

        /// <summary>What the host's screen shows now. A new object is handed out after every change.</summary>
        public HostView Host
        {
            get { return _host ?? (_host = BuildHost()); }
        }

        /// <summary>True when the Second Chance can be taken right now.</summary>
        public bool CanTakeSecondChance
        {
            get
            {
                return _phase == ShowPhase.LevelIntro && _level == 4 && _step >= 3 && _engine.SecondChanceAvailable;
            }
        }

        // ================================================================== what the host does

        /// <summary>The host clicked the main button.</summary>
        public void Advance()
        {
            RunNextStep();
            Notify();
        }

        /// <summary>Carries out what the main button offers right now, if it offers anything.</summary>
        private void RunNextStep()
        {
            Step step = NextStep();
            if (step.Enabled && step.Run != null && !step.NeedsAudienceVotes)
            {
                step.Run();
            }
        }

        /// <summary>The host clicked one of the four choices: it becomes the player's final answer.</summary>
        public void ChooseAnswer(AnswerChoice choice)
        {
            if (_phase == ShowPhase.Question && _beat == Beat.Play && _dueAction == null)
            {
                QuestionStage before = _engine.Stage;
                if (_engine.LockAnswer(choice))
                {
                    if (before == QuestionStage.ClockRunning || before == QuestionStage.TimeUp
                        || before == QuestionStage.TimeUpPassRequired)
                    {
                        PlayFinalAnswer();
                    }
                    else if (before == QuestionStage.DoubleDipFirstGuess)
                    {
                        Play(SoundNames.DoubleDipFinalAnswer);
                    }
                }
            }

            Notify();
        }

        /// <summary>
        /// The host clicked a lifeline icon. The first click uses the lifeline. Where the lifeline stops the
        /// clock, clicking the same icon again does what the main button offers at that point (restart the
        /// clock, or reveal the first Double Dip answer), as in the original game.
        /// </summary>
        public void UseLifeline(Lifeline lifeline)
        {
            if (_phase == ShowPhase.Question && _beat == Beat.Play && _dueAction == null && !ClosedByTheBreak(lifeline))
            {
                QuestionStage stage = _engine.Stage;
                switch (lifeline)
                {
                    case Lifeline.Pass:
                        if (stage == QuestionStage.PassHandover)
                        {
                            RunNextStep();
                        }
                        else if (_engine.UsePass() && _engine.QuestionNumber >= SoundNames.FirstNumberedQuestion)
                        {
                            Play(SoundNames.NextPlayerIn);
                        }

                        break;

                    case Lifeline.AskAFriend:
                        if (stage == QuestionStage.AskAFriendPaused)
                        {
                            RunNextStep();
                        }
                        else if (_engine.UseAskAFriend())
                        {
                            Play(SoundNames.AskAFriend);
                        }

                        break;

                    case Lifeline.DoubleDip:
                        if (stage == QuestionStage.DoubleDipFirstLocked || stage == QuestionStage.DoubleDipSecondChance)
                        {
                            RunNextStep();
                        }
                        else if (_engine.UseDoubleDip())
                        {
                            Play(SoundNames.DoubleDipFirstGuess);
                        }

                        break;

                    case Lifeline.TrustTheComputer:
                        if (_engine.UseTrustTheComputer())
                        {
                            PlayFinalAnswer();
                        }

                        break;

                    case Lifeline.AskTheAudience:
                        if (_engine.UseAskTheAudience())
                        {
                            _pollVisible = false;
                            PlayLoop(SoundNames.AskLifelineSurvey);
                        }

                        break;
                }
            }

            Notify();
        }

        /// <summary>
        /// The host entered the hands counted for A, B, C and D. The result music plays and the percentages
        /// appear on the Player Screen when it ends. Entering the numbers again corrects them.
        /// Returns false when the numbers are not accepted.
        /// </summary>
        public bool SubmitAudienceVotes(int votesA, int votesB, int votesC, int votesD)
        {
            bool accepted = false;
            if (_phase == ShowPhase.Question && _beat == Beat.Play)
            {
                bool first = _engine.Stage == QuestionStage.AudienceVoting;
                accepted = _engine.SetAudienceVotes(votesA, votesB, votesC, votesD);
                if (accepted && first)
                {
                    Play(SoundNames.AskLifelineResults);
                    Wait(
                        _audio.DurationOf(SoundNames.AskLifelineResults),
                        "Restart Clock",
                        "The audience result appears on the Player Screen when the music ends.",
                        () => _pollVisible = true);
                }
            }

            Notify();
            return accepted;
        }

        /// <summary>The host clicked the Second Chance button on the Level 4 money tree screen.</summary>
        public void TakeSecondChance()
        {
            if (CanTakeSecondChance && _engine.TakeSecondChance())
            {
                _step = 4;
            }

            Notify();
        }

        /// <summary>
        /// Keeps the clock and the timed steps moving. Call it many times a second (every 30 milliseconds or
        /// so) for as long as the show runs.
        /// </summary>
        public void Tick()
        {
            bool changed = false;

            if (_phase == ShowPhase.Question)
            {
                if (_engine.Tick())
                {
                    changed = true;
                }

                string clock = ClockText();
                if (clock != _lastClock)
                {
                    _lastClock = clock;
                    changed = true;
                }
            }

            if (_phase == ShowPhase.LevelIntro && _level == 1 && _step == 2)
            {
                int tick = (int)Math.Floor((_now() - _animationStart).TotalSeconds);
                if (tick != _animationTick)
                {
                    _animationTick = tick;
                    if (tick >= TreeAnimationSeconds)
                    {
                        _step = 3;
                    }

                    changed = true;
                }
            }

            if (_dueAction != null && _now() >= _dueAt)
            {
                Action action = _dueAction;
                _dueAction = null;
                action();
                changed = true;
            }

            if (changed)
            {
                Notify();
            }
        }

        // ================================================================== the main button

        private Step NextStep()
        {
            if (_dueAction != null)
            {
                return new Step(_waitCaption, _waitHint, null);
            }

            switch (_phase)
            {
                case ShowPhase.Opening:
                    return NextOpeningStep();
                case ShowPhase.LevelIntro:
                    return NextTreeStep();
                case ShowPhase.Question:
                    return NextQuestionStep();
                default:
                    return new Step("End Game", "The game is over. End Game closes the program.", null) { Enabled = true };
            }
        }

        private Step NextOpeningStep()
        {
            switch (_step)
            {
                case 0:
                    return new Step("Enter Host", "Plays the opening theme.", () =>
                    {
                        Play(SoundNames.OpeningTheme);
                        _step = 1;
                    });
                case 1:
                    return new Step("Introduce Contestants", "Plays the contestant introduction music.", () =>
                    {
                        Play(SoundNames.ContestantIntro);
                        _step = 2;
                    });
                case 2:
                    return new Step(
                        "First Player In",
                        "Plays the music that brings " + _engine.HotSeat.Name + " to the Hot Seat.",
                        () =>
                        {
                            Play(SoundNames.NextPlayerIn);
                            _step = 3;
                        });
                default:
                    return new Step(
                        "Show Level 1 Money Tree",
                        "Takes the logo off the Player Screen and opens the Level 1 money tree screen.",
                        () => EnterLevel(1));
            }
        }

        private Step NextTreeStep()
        {
            switch (_level)
            {
                case 1:
                    return NextLevelOneStep();
                case 2:
                    return NextLevelTwoStep();
                case 3:
                    return NextLevelThreeStep();
                default:
                    return NextLevelFourStep();
            }
        }

        private Step NextLevelOneStep()
        {
            switch (_step)
            {
                case 0:
                    return new Step("Show Money Tree", "Shows the money tree on the Player Screen.", StepForward);
                case 1:
                    return new Step(
                        "Start Money Tree",
                        "Lights the money tree from ¥100 up to ¥1,000,000. This takes about half a minute.",
                        () =>
                        {
                            _animationStart = _now();
                            _animationTick = 0;
                            _step = 2;
                        });
                case 2:
                    return new Step("Start Money Tree", "The money tree is lighting up.", null);
                case 3:
                    return new Step("Show Topics", "Shows the fifteen topics in place of the amounts.", StepForward);
                case 4:
                    return new Step("Hide Topics", "Brings the amounts back.", StepForward);
                case 5:
                    return Lifelines("Next: the Pass lifeline appears.");
                case 6:
                    return Lifelines("Next: ¥1,500 and up turn yellow: the Level 2 lifelines can be used from Question 6.");
                case 7:
                    return Lifelines("Next: the Ask a Friend lifeline appears.");
                case 8:
                    return Lifelines("Next: the Trust the Computer lifeline appears.");
                case 9:
                    return Lifelines("Next: the Double Dip lifeline appears.");
                case 10:
                    return Lifelines("Next: ¥20,000 and up turn orange: Ask the Audience can be used from Question 11.");
                case 11:
                    return Lifelines("Next: Ask the Audience takes the place of Pass.");
                case 12:
                    return Lifelines("Next: ¥1,000,000 turns gold.");
                case 13:
                    return Lifelines("Next: the lifelines are put away.");
                case 14:
                    return Lifelines("Next: the general rules appear on this screen only.");
                case 15:
                    return Lifelines("Next: the money tree is reset, the Pass is handed out and the Level 1 rules appear.");
                default:
                    return new Step("Start Game", "Opens Question 1.", LoadQuestion);
            }
        }

        private Step NextLevelTwoStep()
        {
            switch (_step)
            {
                case 0:
                    return new Step("Show Topics", "Shows the topics. Green were answered correctly, red were missed.", StepForward);
                case 1:
                    return new Step("Hide Topics", "Brings the money tree back.", StepForward);
                case 2:
                    return Lifelines("Next: the Ask a Friend lifeline appears.");
                case 3:
                    return Lifelines("Next: the Trust the Computer lifeline appears.");
                case 4:
                    return Lifelines("Next: the Double Dip lifeline appears.");
                case 5:
                    return new Step("Show Lifelines", "Next: the Level 2 rules appear and the level music starts.", () =>
                    {
                        Play(SoundNames.LevelTransitionMusic);
                        _step = 6;
                    });
                default:
                    return new Step("Start Level 2", "Opens Question 6.", () =>
                    {
                        Play(SoundNames.LevelTransitionMusic);
                        LoadQuestion();
                    });
            }
        }

        private Step NextLevelThreeStep()
        {
            switch (_step)
            {
                case 0:
                    return new Step("Show Topics", "Shows the topics. Green were answered correctly, red were missed.", StepForward);
                case 1:
                    return new Step("Hide Topics", "Brings the money tree back.", StepForward);
                case 2:
                    return Lifelines("Next: the Ask the Audience lifeline appears. The Pass is no longer in play.");
                case 3:
                    return new Step("Show Lifelines", "Next: the Level 3 rules appear.", StepForward);
                default:
                    return new Step("Start Level 3", "Opens Question 11.", () =>
                    {
                        Play(SoundNames.LevelTransitionMusic);
                        LoadQuestion();
                    });
            }
        }

        private Step NextLevelFourStep()
        {
            switch (_step)
            {
                case 0:
                    return new Step("Show Topics", "Shows the topics. Green were answered correctly, red were missed.", StepForward);
                case 1:
                    return new Step("Hide Topics", "Brings the money tree back.", StepForward);
                case 2:
                    if (_engine.SecondChanceAvailable)
                    {
                        return new Step(
                            "Offer Second Chance",
                            "Shows the Second Chance button: " + SecondChanceOffer(),
                            StepForward);
                    }

                    return new Step(
                        "Show Level 4 Rules",
                        "¥20,000 is no longer on the money tree, so there is no Second Chance. Next: the Level 4 rules appear.",
                        () => _step = 4);
                case 3:
                    return new Step(
                        "Show Level 4 Rules",
                        "Click Second Chance if the player takes it: " + SecondChanceOffer()
                        + (LifelineLeftForQuestionFifteen
                            ? " Otherwise go on: the player keeps the normal prize and the lifelines."
                            : " Otherwise go on: the player keeps the normal prize."),
                        StepForward);
                default:
                    return new Step(
                        "Start Level 4",
                        _engine.SecondChanceTaken
                            ? "Opens Question 15, played for " + MoneyTree.Format(_engine.QuestionValue) + " with no lifelines."
                            : "Opens Question 15, played for " + MoneyTree.Format(_engine.QuestionValue) + ".",
                        LoadQuestion);
            }
        }

        private Step Lifelines(string hint)
        {
            return new Step("Show Lifelines", hint, StepForward);
        }

        private void StepForward()
        {
            _step++;
        }

        /// <summary>True while the team holds a lifeline that can be used on Question 15.</summary>
        private bool LifelineLeftForQuestionFifteen
        {
            get
            {
                return !_engine.IsTeamLifelineUsed(Lifeline.AskAFriend)
                       || !_engine.IsTeamLifelineUsed(Lifeline.DoubleDip)
                       || !_engine.IsTeamLifelineUsed(Lifeline.AskTheAudience);
            }
        }

        /// <summary>
        /// The hint when the clock has run out on a player who cannot pass, in its longest wording. No
        /// other hint that names a player is longer, so the host's window keeps room in its bar for
        /// this one.
        /// </summary>
        public static string TimeUpHint(string player)
        {
            return TimeUpHint(player, true);
        }

        /// <summary>The hint when the clock has run out on a player who cannot pass.</summary>
        /// <param name="player">The player in the Hot Seat.</param>
        /// <param name="lifelineOpen">True while a lifeline that was asked for in time can still be clicked.</param>
        public static string TimeUpHint(string player, bool lifelineOpen)
        {
            return "Time is up and " + player + " cannot pass. Shows the correct answer; " + player + " is out. "
                   + InTime(lifelineOpen, "first");
        }

        /// <summary>
        /// What the hints say, once the clock has run out, about the click that records what the player
        /// said in time: the final answer, or a lifeline while one can still be clicked.
        /// </summary>
        private static string InTime(bool lifelineOpen, string when)
        {
            return lifelineOpen
                ? "If the final answer or a lifeline came in time, click that " + when + "."
                : "If the final answer came in time, click that answer " + when + ".";
        }

        /// <summary>True when the clock has run out and the time-out has not been acted on yet.</summary>
        private bool ClockRanOut
        {
            get { return _engine.Stage == QuestionStage.TimeUp || _engine.Stage == QuestionStage.TimeUpPassRequired; }
        }

        /// <summary>
        /// On Question 10 a lifeline that was asked for in time is entered before the show goes to its
        /// break. Once the break has begun the clock is not started again: the players have waited
        /// through the break for the answer, not for another 15 seconds. (The Pass that must be used
        /// is not a late click and is never closed by this.)
        /// </summary>
        private bool ClosedByTheBreak(Lifeline lifeline)
        {
            return ClockRanOut && lifeline != Lifeline.Pass && _breakStage != 0;
        }

        /// <summary>True when a click on the lifeline's picture uses it now.</summary>
        private bool CanUseNow(Lifeline lifeline)
        {
            return _engine.CanUse(lifeline) && !ClosedByTheBreak(lifeline);
        }

        /// <summary>
        /// True while the clock has run out and a lifeline other than the Pass can still be clicked for a
        /// player who asked for it in time.
        /// </summary>
        private bool LateLifelineOpen
        {
            get { return ClockRanOut && LifelineOrder.Any(l => l != Lifeline.Pass && CanUseNow(l)); }
        }

        /// <summary>
        /// What can still be used once the audience has voted: only what the team still holds and this
        /// question allows. Trust the Computer may not follow Ask the Audience, which is worth saying only
        /// while the team still has it.
        /// </summary>
        private string LifelinesAfterTheAudience()
        {
            bool dip = _engine.IsUsableThisQuestion(Lifeline.DoubleDip);
            bool friend = _engine.IsUsableThisQuestion(Lifeline.AskAFriend);
            if (!dip && !friend)
            {
                return "no other lifeline may be used";
            }

            string open = dip && friend
                ? "Double Dip and Ask a Friend may still be used"
                : dip ? "Double Dip may still be used" : "Ask a Friend may still be used";
            return _engine.IsHeld(Lifeline.TrustTheComputer) ? open + ", Trust the Computer may not" : open;
        }

        private string SecondChanceOffer()
        {
            return "Question 15 for " + MoneyTree.Format(_engine.SecondChanceValue) + " instead of "
                   + MoneyTree.Format(_engine.QuestionValue) + ", with no lifelines.";
        }

        private Step NextQuestionStep()
        {
            switch (_beat)
            {
                case Beat.Ready:
                    return new Step(
                        "Show Question",
                        "Shows the question to the players. The clock does not start yet.",
                        () =>
                        {
                            if (_engine.ShowQuestion())
                            {
                                _beat = Beat.Shown;
                                if (_engine.QuestionNumber == 1)
                                {
                                    PlayLoop(SoundNames.Level1QuestionMusic);
                                }
                            }
                        });

                case Beat.Shown:
                    return new Step(
                        "Show Choices",
                        "Shows the four choices and starts the " + _engine.TimeLimitSeconds + " second clock.",
                        () =>
                        {
                            if (_engine.ShowChoices())
                            {
                                _beat = Beat.Play;
                                PlayClockMusic();
                            }
                        });

                case Beat.Play:
                    return NextPlayStep();

                default:
                    return NextAfterStep();
            }
        }

        private Step NextPlayStep()
        {
            string player = _engine.HotSeat != null ? _engine.HotSeat.Name : string.Empty;
            string mark = _engine.PendingClockSeconds + " seconds";

            switch (_engine.Stage)
            {
                case QuestionStage.ClockRunning:
                    // A lifeline is spoken of only while one can be used: not after Ask a Friend or
                    // Double Dip, not when the question was passed to a player who holds no other, and
                    // not on Question 15 after the Second Chance.
                    return new Step(
                        "Reveal Answer",
                        "The clock is running. Click the answer " + player + " gives as final"
                        + (LifelineOrder.Any(l => _engine.IsUsableThisQuestion(l)) ? ", or a lifeline they ask for." : "."),
                        null);

                case QuestionStage.TimeUpPassRequired:
                    return new Step(
                        "Use Pass",
                        "Time is up. " + player + " still holds the Pass and must use it. " + InTime(LateLifelineOpen, "instead"),
                        () => UseLifeline(Lifeline.Pass));

                case QuestionStage.PassHandover:
                    return new Step(
                        "Restart Clock",
                        player + " takes the Hot Seat and must answer this question. Restart the clock at " + mark
                        + " when they are seated.",
                        RestartClock);

                case QuestionStage.AskAFriendPaused:
                    return new Step(
                        "Restart Clock",
                        "Ask a Friend: restart the clock at " + mark + " when the companion is ready. No other lifeline may follow.",
                        RestartClock);

                case QuestionStage.DoubleDipFirstGuess:
                    return new Step(
                        "Reveal First Answer",
                        "Double Dip: the clock is stopped. Click the first answer " + player + " gives as final.",
                        null);

                case QuestionStage.DoubleDipFirstLocked:
                    if (BreakBeforeReveal != null)
                    {
                        return BreakBeforeReveal;
                    }

                    return new Step(
                        "Reveal First Answer",
                        "Double Dip: shows whether the first answer is right. If it is wrong it is removed and "
                        + player + " answers again.",
                        Reveal);

                case QuestionStage.DoubleDipSecondChance:
                    return new Step(
                        "Restart Clock",
                        "The first answer was wrong and has been removed. Restart the clock at " + mark + " for the second answer.",
                        RestartClock);

                case QuestionStage.AudienceVoting:
                    return new Step(
                        "Enter Audience Votes",
                        "Ask the Audience: count the raised hands for each choice and enter the four numbers.",
                        () => { })
                    {
                        NeedsAudienceVotes = true
                    };

                case QuestionStage.AudienceResults:
                    if (!_pollVisible)
                    {
                        return new Step(
                            "Restart Clock",
                            "The audience result appears on the Player Screen when the music ends.",
                            null);
                    }

                    return new Step(
                        "Restart Clock",
                        "Restart the clock at " + mark + ". " + player + " must answer; " + LifelinesAfterTheAudience()
                        + ".",
                        RestartClock);

                case QuestionStage.AnswerLocked:
                case QuestionStage.TimeUp:
                    if (BreakBeforeReveal != null)
                    {
                        return BreakBeforeReveal;
                    }

                    return new Step(
                        "Reveal Answer",
                        _engine.Stage == QuestionStage.TimeUp
                            ? TimeUpHint(player, LateLifelineOpen)
                            : "Shows the players the correct answer.",
                        Reveal);

                default:
                    return new Step("Reveal Answer", string.Empty, null);
            }
        }

        /// <summary>
        /// Question 10 keeps the players waiting: once an answer is locked in (or time is up) the show goes
        /// to its second break and only reveals the answer after coming back. This is that pair of steps, or
        /// null when the break is not due (another question, or the break has already been taken). With a
        /// Double Dip the break comes before the first answer is revealed, so every game has it exactly once.
        /// </summary>
        private Step BreakBeforeReveal
        {
            get
            {
                if (_engine.QuestionNumber != 10 || _breakStage >= 2)
                {
                    return null;
                }

                if (_breakStage == 0)
                {
                    // When the clock ran out, the host is told so here and not only after the break:
                    // what the player said in time is entered before it.
                    string hint = _engine.Stage == QuestionStage.TimeUp
                        ? "Time is up and " + (_engine.HotSeat != null ? _engine.HotSeat.Name : string.Empty) + " cannot pass. "
                          + InTime(LateLifelineOpen, "first") + " Next: the second break."
                        : "Plays the music into the second break. The answer is revealed after it.";
                    return new Step("Go To Break", hint, () =>
                    {
                        Play(SoundNames.SecondAdBreaksStart);
                        _breakStage = 1;
                    });
                }

                return new Step("Back From Break", "Plays the music out of the break. The answer is revealed next.", () =>
                {
                    Play(SoundNames.SecondAdBreakEnd);
                    _breakStage = 2;
                });
            }
        }

        private Step NextAfterStep()
        {
            if (_after.Count == 0)
            {
                return new Step("Next Question", string.Empty, null);
            }

            AfterStep step = _after[0];
            Action run = () =>
            {
                _after.RemoveAt(0);
                RunAfterStep(step);
            };

            switch (step)
            {
                case AfterStep.NextPlayerIn:
                    Contestant next = _engine.Line.Count > 1 ? _engine.Line[1] : null;
                    return new Step(
                        "Next Player In",
                        _engine.HotSeat.Name + " is out and the top prize drops to " + MoneyTree.Format(_engine.TopPrize)
                        + ". Clears the question and calls " + (next != null ? next.Name : "the next player")
                        + " to the Hot Seat.",
                        run);

                case AfterStep.NextQuestion:
                    return new Step(
                        "Next Question",
                        "Opens Question " + (_moved ? _engine.QuestionNumber : _engine.QuestionNumber + 1) + ".",
                        run);

                case AfterStep.GoToBreak:
                    return new Step(
                        "Go To Break",
                        _moved || _engine.QuestionNumber == GameEngine.QuestionCount - 1
                            ? "Plays the music into the break."
                            : "Clears the question and plays the music into the break.",
                        run);

                case AfterStep.BackFromBreak:
                    return new Step(
                        "Back From Break",
                        "Plays the music out of the break and opens the Level 2 money tree screen.",
                        run);

                case AfterStep.ToLevelThree:
                    return new Step(
                        "Show Level 3 Money Tree",
                        "Plays three beeps, then opens the Level 3 money tree screen.",
                        run);

                case AfterStep.ToLevelFour:
                    return new Step(
                        "Show Level 4 Money Tree",
                        "Opens the Level 4 money tree screen for the final question.",
                        run);

                default:
                    return new Step("Show Winnings", "Ends the game and shows the prize on both screens.", run);
            }
        }

        // ================================================================== carrying the steps out

        private void EnterLevel(int level)
        {
            _phase = ShowPhase.LevelIntro;
            _level = level;
            _step = 0;
            _blank = false;
            _moved = false;
            _after.Clear();
        }

        private void LoadQuestion()
        {
            _phase = ShowPhase.Question;
            _beat = Beat.Ready;
            _moved = false;
            _blank = false;
            _breakStage = 0;
            _pollVisible = false;
            _after.Clear();

            int question = _engine.QuestionNumber;
            if (question == 1)
            {
                Play(SoundNames.StartGame);
            }
            else if (question < SoundNames.FirstNumberedQuestion)
            {
                // Questions 1 to 5 share one looping piece. It is already running again when a new player
                // has just been called in.
                if (_audio.NowPlaying != SoundNames.Level1QuestionMusic || !_audio.IsLooping)
                {
                    PlayLoop(SoundNames.Level1QuestionMusic);
                }
            }
            else if (question == 6 || question == 11)
            {
                // The level music started on the money tree screen keeps playing.
            }
            else if (question < GameEngine.QuestionCount && _safeHavenJustWon)
            {
                Play(SoundNames.LevelTransitionMusic);
            }
            else
            {
                Play(SoundNames.QuestionTransitionMusic);
            }

            _safeHavenJustWon = false;
        }

        private void Reveal()
        {
            int question = _engine.QuestionNumber;
            int value = _engine.QuestionValue;
            bool million = Cues.IsMillionYenQuestion(question, value);

            if (!_engine.Reveal())
            {
                return;
            }

            if (_engine.Stage == QuestionStage.DoubleDipSecondChance)
            {
                Play(SoundNames.DoubleDipSecondChance);
                return;
            }

            bool correct = _engine.Outcome == QuestionOutcome.Correct;
            Play(correct ? Cues.Correct(question, value, million) : Cues.Wrong(question, million));
            _safeHavenJustWon = correct && value == MoneyTree.SafeHavenPrize;
            _pollVisible = false;
            _beat = Beat.After;

            _after.Clear();
            if (question == GameEngine.QuestionCount || _engine.PlayersRemaining == 0)
            {
                _after.Add(AfterStep.ShowWinnings);
                return;
            }

            if (!correct)
            {
                _after.Add(AfterStep.NextPlayerIn);
            }

            switch (question)
            {
                case 5:
                    _after.Add(AfterStep.GoToBreak);
                    _after.Add(AfterStep.BackFromBreak);
                    break;
                case 10:
                    _after.Add(AfterStep.ToLevelThree);
                    break;
                case 14:
                    _after.Add(AfterStep.GoToBreak);
                    _after.Add(AfterStep.ToLevelFour);
                    break;
                default:
                    _after.Add(AfterStep.NextQuestion);
                    break;
            }
        }

        private void RunAfterStep(AfterStep step)
        {
            int finished = _moved ? _engine.QuestionNumber - 1 : _engine.QuestionNumber;

            switch (step)
            {
                case AfterStep.NextPlayerIn:
                    MoveOn();
                    if (finished < 5)
                    {
                        PlayLoop(SoundNames.Level1QuestionMusic);
                    }
                    else if (finished >= SoundNames.FirstNumberedQuestion)
                    {
                        Play(SoundNames.NextPlayerIn);
                    }

                    break;

                case AfterStep.NextQuestion:
                    MoveOn();
                    LoadQuestion();
                    break;

                case AfterStep.GoToBreak:
                    // After Question 5 the question comes down as the break begins. After Question 14 it
                    // stays up through the break music and comes down when the Level 4 screen opens.
                    if (finished != GameEngine.QuestionCount - 1)
                    {
                        MoveOn();
                    }

                    Play(SoundNames.FirstAndThirdAdBreaksStart);
                    break;

                case AfterStep.BackFromBreak:
                    Play(SoundNames.FirstAdBreakEnd);
                    EnterLevel(2);
                    break;

                case AfterStep.ToLevelThree:
                    MoveOn();
                    _blank = true;
                    Play(SoundNames.ThreeBeeps);
                    Wait(
                        _audio.DurationOf(SoundNames.ThreeBeeps),
                        "Show Level 3 Money Tree",
                        "Three beeps, then the Level 3 money tree screen opens.",
                        () =>
                        {
                            EnterLevel(3);
                            PlayLoop(SoundNames.BattleRoyaleIntro);
                        });
                    break;

                case AfterStep.ToLevelFour:
                    MoveOn();
                    EnterLevel(4);
                    Play(SoundNames.FinalAndSecondChanceIntro);
                    break;

                default:
                    _engine.Continue();
                    _phase = ShowPhase.Winnings;
                    PlayLoop(SoundNames.EndOfGame);
                    break;
            }
        }

        /// <summary>
        /// Leaves the revealed question behind in the engine: after a knockout the next player takes the Hot
        /// Seat. The Player Screen keeps the old topic, value and clock until the next question is opened.
        /// </summary>
        private void MoveOn()
        {
            if (_moved)
            {
                return;
            }

            _heldTopic = _engine.CurrentQuestion.Topic;
            _heldValue = MoneyTree.Format(_engine.QuestionValue);
            _heldClock = ClockText();
            _engine.Continue();
            _moved = true;
        }

        private void RestartClock()
        {
            if (_engine.Stage == QuestionStage.AudienceResults && !_pollVisible)
            {
                return;
            }

            int seconds = _engine.PendingClockSeconds;
            if (_engine.ResumeClock())
            {
                _pollVisible = false;
                if (_engine.QuestionNumber >= SoundNames.FirstNumberedQuestion)
                {
                    Play(Cues.ClockMusic(_engine.QuestionNumber, IsMillionYenQuestion, seconds));
                }
            }
        }

        private void Wait(TimeSpan time, string caption, string hint, Action then)
        {
            _waitCaption = caption;
            _waitHint = hint;
            _dueAt = _now() + (time > TimeSpan.Zero ? time : TimeSpan.Zero);
            _dueAction = then;
        }

        private void Notify()
        {
            _player = null;
            _host = null;
            if (_phase == ShowPhase.Question)
            {
                // Tick() compares the clock with what the screens were last told.
                _lastClock = ClockText();
            }

            EventHandler handler = Changed;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        // ================================================================== sound

        private bool IsMillionYenQuestion
        {
            get { return Cues.IsMillionYenQuestion(_engine.QuestionNumber, _engine.QuestionValue); }
        }

        private void Play(string sound)
        {
            _audio.Play(sound, false);
        }

        private void PlayLoop(string sound)
        {
            _audio.Play(sound, true);
        }

        /// <summary>Starts the music under a clock that begins at the question's full time.</summary>
        private void PlayClockMusic()
        {
            if (_engine.QuestionNumber >= SoundNames.FirstNumberedQuestion)
            {
                Play(Cues.ClockMusic(_engine.QuestionNumber, IsMillionYenQuestion, _engine.TimeLimitSeconds));
            }
        }

        private void PlayFinalAnswer()
        {
            if (_engine.QuestionNumber >= SoundNames.FirstNumberedQuestion)
            {
                Play(Cues.FinalAnswer(_engine.QuestionNumber, IsMillionYenQuestion));
            }
        }

        // ================================================================== what the Player Screen shows

        private PlayerView BuildPlayer()
        {
            var view = new PlayerView { Rungs = BuildRungs() };

            switch (_phase)
            {
                case ShowPhase.Opening:
                    view.Scene = PlayerScene.Logo;
                    break;

                case ShowPhase.LevelIntro:
                    view.Scene = PlayerScene.MoneyTree;
                    view.TreeVisible = _level != 1 || _step >= 1;
                    view.TopicsVisible = _level == 1 ? _step == 4 : _step == 1;
                    FillIcons(view);
                    break;

                case ShowPhase.Question:
                    if (_blank)
                    {
                        view.Scene = PlayerScene.MoneyTree;
                    }
                    else
                    {
                        view.Scene = PlayerScene.Question;
                        FillQuestion(view);
                    }

                    FillIcons(view);
                    break;

                default:
                    view.Scene = PlayerScene.Winnings;
                    view.PrizeCaption = PrizeCaption;
                    view.AmountWon = MoneyTree.Format(_engine.Result != null ? _engine.Result.Prize : 0);
                    break;
            }

            return view;
        }

        private RungView[] BuildRungs()
        {
            var rungs = new RungView[MoneyTree.LevelCount];
            bool presentation = _phase == ShowPhase.LevelIntro && _level == 1;

            for (int level = 1; level <= MoneyTree.LevelCount; level++)
            {
                var rung = new RungView
                {
                    Level = level,
                    Amount = MoneyTree.FormatLevel(level),
                    Bold = level == MoneyTree.SafeHavenLevel || level == MoneyTree.LevelCount,
                    Topic = _engine.Questions[level - 1].Topic
                };

                switch (_engine.OutcomeOf(level))
                {
                    case QuestionOutcome.None:
                        rung.TopicColor = TopicColor.Plain;
                        break;
                    case QuestionOutcome.Correct:
                        rung.TopicColor = TopicColor.Correct;
                        break;
                    default:
                        rung.TopicColor = TopicColor.Wrong;
                        break;
                }

                if (presentation)
                {
                    rung.Color = PresentationColor(level);
                }
                else
                {
                    bool secondChanceRung = _engine.SecondChanceTaken && level == MoneyTree.LevelCount;
                    rung.AmountVisible = level <= _engine.TopLevel || secondChanceRung;
                    if (secondChanceRung)
                    {
                        rung.Amount = MoneyTree.Format(_engine.SecondChanceValue);
                    }

                    if (level <= _engine.CorrectAnswers)
                    {
                        rung.Color = RungColor.Won;
                    }
                    else if (level == _engine.TopLevel && _engine.Eliminations > 0)
                    {
                        rung.Color = RungColor.TopPrize;
                    }
                }

                rungs[level - 1] = rung;
            }

            return rungs;
        }

        /// <summary>Colour of an amount during the Level 1 presentation of the money tree and the lifelines.</summary>
        private RungColor PresentationColor(int level)
        {
            if (_step == 2)
            {
                int tick = _animationTick;
                if (tick <= MoneyTree.LevelCount)
                {
                    return level <= tick ? RungColor.Won : RungColor.Plain;
                }

                if (level == MoneyTree.LevelCount && tick % 2 == 0)
                {
                    return RungColor.Orange;
                }

                return RungColor.Won;
            }

            if (_step >= 7 && _step <= 15)
            {
                if (_step >= 13 && level == MoneyTree.LevelCount)
                {
                    return RungColor.Gold;
                }

                if (_step >= 11 && level >= 11)
                {
                    return RungColor.Orange;
                }

                if (level >= 6)
                {
                    return RungColor.Yellow;
                }
            }

            return RungColor.Plain;
        }

        private void FillIcons(PlayerView view)
        {
            if (_phase == ShowPhase.LevelIntro && _level == 1)
            {
                view.PassIcon = (_step >= 6 && _step <= 11) || _step >= 16;
                view.AskAFriendIcon = _step >= 8 && _step <= 13;
                view.TrustTheComputerIcon = _step >= 9 && _step <= 13;
                view.DoubleDipIcon = _step >= 10 && _step <= 13;
                view.AskTheAudienceIcon = _step >= 12 && _step <= 13;
                return;
            }

            view.PassIcon = IconShown(Lifeline.Pass, false);
            view.AskAFriendIcon = IconShown(Lifeline.AskAFriend, false);
            view.TrustTheComputerIcon = IconShown(Lifeline.TrustTheComputer, false);
            view.DoubleDipIcon = IconShown(Lifeline.DoubleDip, false);
            view.AskTheAudienceIcon = IconShown(Lifeline.AskTheAudience, false);
        }

        /// <summary>
        /// True when a lifeline icon is on screen. An icon shows while its lifeline can still be used on the
        /// question at hand; a lifeline that is in the middle of being used keeps its icon (except that the
        /// players lose the Pass icon the moment the question is passed).
        /// </summary>
        private bool IconShown(Lifeline lifeline, bool host)
        {
            if (_phase != ShowPhase.LevelIntro && _phase != ShowPhase.Question)
            {
                return false;
            }

            if (_phase == ShowPhase.LevelIntro)
            {
                // A new lifeline is handed out step by step on the money tree screen of its level.
                if (_level == 2
                    && ((lifeline == Lifeline.AskAFriend && _step < 3)
                        || (lifeline == Lifeline.TrustTheComputer && _step < 4)
                        || (lifeline == Lifeline.DoubleDip && _step < 5)))
                {
                    return false;
                }

                if (_level == 3 && lifeline == Lifeline.AskTheAudience && _step < 3)
                {
                    return false;
                }
            }

            if (_phase == ShowPhase.Question && _moved)
            {
                // The page of the question just played is still up (or the screen is blank for the three
                // beeps) while the engine already stands on the first question of the next level. The
                // lifelines that level brings are handed out on its money tree page, not before.
                int next = _engine.QuestionNumber;
                if (next == GameEngine.TeamLifelinesFirstQuestion
                    && (lifeline == Lifeline.AskAFriend
                        || lifeline == Lifeline.TrustTheComputer
                        || lifeline == Lifeline.DoubleDip))
                {
                    return false;
                }

                if (next == GameEngine.AskTheAudienceFirstQuestion && lifeline == Lifeline.AskTheAudience)
                {
                    return false;
                }
            }

            QuestionStage stage = _engine.Stage;
            if (InProgress(lifeline, stage))
            {
                return host || lifeline != Lifeline.Pass;
            }

            if (stage == QuestionStage.Revealed)
            {
                if (_engine.QuestionNumber == GameEngine.QuestionCount)
                {
                    // No question follows the last one: what was put away while it was played stays away.
                    return _engine.IsUsableThisQuestion(lifeline);
                }

                // What the team still holds for the questions to come. Trust the Computer cannot be used on
                // the final question, so it is put away once Question 14 has been answered.
                if (lifeline == Lifeline.TrustTheComputer && _engine.QuestionNumber >= GameEngine.QuestionCount - 1)
                {
                    return false;
                }

                return _engine.IsHeld(lifeline) && (lifeline != Lifeline.Pass || _engine.PlayersRemaining >= 2);
            }

            return _engine.IsUsableThisQuestion(lifeline);
        }

        private static bool InProgress(Lifeline lifeline, QuestionStage stage)
        {
            switch (lifeline)
            {
                case Lifeline.Pass:
                    return stage == QuestionStage.PassHandover;
                case Lifeline.AskAFriend:
                    return stage == QuestionStage.AskAFriendPaused;
                case Lifeline.DoubleDip:
                    return stage == QuestionStage.DoubleDipFirstGuess
                           || stage == QuestionStage.DoubleDipFirstLocked
                           || stage == QuestionStage.DoubleDipSecondChance;
                case Lifeline.AskTheAudience:
                    return stage == QuestionStage.AudienceVoting || stage == QuestionStage.AudienceResults;
                default:
                    return false;
            }
        }

        private void FillQuestion(PlayerView view)
        {
            view.Choices = new ChoiceView[Question.ChoiceCount];
            for (int i = 0; i < view.Choices.Length; i++)
            {
                view.Choices[i] = new ChoiceView();
            }

            view.QuestionLines = new[] { string.Empty, string.Empty, string.Empty };

            if (_moved)
            {
                view.Topic = _heldTopic;
                view.QuestionValue = _heldValue;
                view.Clock = _heldClock;
                return;
            }

            Question question = _engine.CurrentQuestion;
            QuestionStage stage = _engine.Stage;
            view.Topic = question.Topic;
            view.QuestionValue = MoneyTree.Format(FinalQuestionMissed ? MoneyTree.SafeHavenPrize : _engine.QuestionValue);
            view.Clock = ClockText();
            view.ClockColor = CurrentClockColor();
            view.QuestionVisible = stage != QuestionStage.Hidden;
            view.QuestionLines = question.Lines.ToArray();

            bool choicesShown = stage != QuestionStage.Hidden
                                && stage != QuestionStage.QuestionShown
                                && stage != QuestionStage.PassHandover;
            for (int i = 0; i < view.Choices.Length; i++)
            {
                var choice = (AnswerChoice)i;
                view.Choices[i].Text = question.ChoiceLabel(choice);
                view.Choices[i].Visible = choicesShown && _engine.RemovedChoice != choice;
                view.Choices[i].State = ChoiceColor(choice, false);
            }

            if (_pollVisible && stage == QuestionStage.AudienceResults && _engine.AudiencePercentages != null)
            {
                view.PollVisible = true;
                view.PollPercentages = _engine.AudiencePercentages.ToArray();
            }
        }

        /// <summary>
        /// Colour of a choice. The players see the locked answer in orange and, once the answer is revealed,
        /// the right one in green. The host is shown the right answer in green as soon as a wrong answer is
        /// locked in, but never while the first Double Dip answer is still open.
        /// </summary>
        private ChoiceState ChoiceColor(AnswerChoice choice, bool host)
        {
            QuestionStage stage = _engine.Stage;
            AnswerChoice correct = _engine.CurrentQuestion.Correct;

            if (stage == QuestionStage.Revealed && choice == correct)
            {
                return ChoiceState.Correct;
            }

            if (_engine.SelectedAnswer == choice)
            {
                return ChoiceState.Locked;
            }

            if (host && choice == correct && stage == QuestionStage.AnswerLocked && _engine.SelectedAnswer != correct)
            {
                return ChoiceState.Correct;
            }

            return ChoiceState.Normal;
        }

        /// <summary>
        /// True from the moment a miss on the final question is revealed until the winnings page opens. As
        /// in the original game the value box then shows what the team leaves with (¥1,000) instead of the
        /// amount that was played for.
        /// </summary>
        private bool FinalQuestionMissed
        {
            get
            {
                return _phase == ShowPhase.Question
                       && !_moved
                       && _engine.QuestionNumber == GameEngine.QuestionCount
                       && _engine.Stage == QuestionStage.Revealed
                       && _engine.Outcome != QuestionOutcome.Correct;
            }
        }

        private string ClockText()
        {
            return _engine.Clock.DisplaySeconds.ToString(CultureInfo.InvariantCulture)
                   + "."
                   + _engine.Clock.DisplayTenths.ToString(CultureInfo.InvariantCulture);
        }

        private ClockColor CurrentClockColor()
        {
            int tenths = _engine.Clock.RemainingTenths;
            if (tenths >= 150)
            {
                return ClockColor.Normal;
            }

            if (tenths >= 100)
            {
                return ClockColor.Yellow;
            }

            return tenths >= 50 ? ClockColor.Orange : ClockColor.Red;
        }

        // ================================================================== what the host's screen shows

        private HostView BuildHost()
        {
            Step step = NextStep();
            var view = new HostView
            {
                Phase = _phase,
                StepCaption = step.Caption ?? string.Empty,
                StepEnabled = step.Enabled,
                Hint = step.Hint ?? string.Empty,
                NeedsAudienceVotes = step.NeedsAudienceVotes
            };

            switch (_phase)
            {
                case ShowPhase.Opening:
                    view.Title = _step == 0 ? "Opening Screen" : "Enter Host";
                    view.OpeningStep = _step;
                    break;

                case ShowPhase.LevelIntro:
                    view.Title = "Level " + _level + " Money Tree";
                    view.Level = _level;
                    view.Detail = GeneralRules;
                    view.DetailVisible = _level == 1 && _step >= 15;
                    view.LevelLabel = "Level " + _level + ":";
                    view.LevelRules = LevelRules[_level - 1];
                    view.RulesVisible = _step >= RulesStep(_level);
                    view.StepSlot = _step >= RulesStep(_level) ? 2 : (_step >= LifelinesStep(_level) ? 1 : 0);
                    view.SecondChanceVisible = CanTakeSecondChance;
                    view.SecondChanceCaption = "Second Chance";
                    if (view.SecondChanceVisible)
                    {
                        view.SecondChancePrize = MoneyTree.Format(_engine.SecondChanceValue);
                        view.SecondChanceNormalPrize = MoneyTree.Format(_engine.QuestionValue);
                    }

                    view.SecondChanceTaken = _engine.SecondChanceTaken;
                    break;

                case ShowPhase.Question:
                    FillHostQuestion(view);
                    break;

                default:
                    view.Title = "Winnings";
                    FillResult(view);
                    break;
            }

            FillPlayers(view);
            return view;
        }

        /// <summary>First step of a money tree screen on which the main button reads "Show Lifelines" (or, on
        /// Level 4, deals with the Second Chance); before it the button shows and hides the topics.</summary>
        private static int LifelinesStep(int level)
        {
            return level == 1 ? 5 : 2;
        }

        /// <summary>The step of a money tree screen on which the level's rules appear and the game can go on.</summary>
        private static int RulesStep(int level)
        {
            switch (level)
            {
                case 1:
                    return 16;
                case 2:
                    return 6;
                default:
                    return 4;
            }
        }

        private void FillHostQuestion(HostView view)
        {
            int shownQuestion = _moved ? _engine.QuestionNumber - 1 : _engine.QuestionNumber;
            QuestionStage stage = _engine.Stage;
            bool revealed = !_moved && stage == QuestionStage.Revealed;

            view.Title = "Question " + shownQuestion.ToString("00", CultureInfo.InvariantCulture);
            view.QuestionNumber = shownQuestion;
            view.TopPrize = MoneyTree.Format(_engine.TopPrize);
            view.AmountAtRisk = MoneyTree.Format(_engine.AmountAtRisk);
            view.QuestionsRemaining = (_engine.QuestionsRemaining - (revealed ? 1 : 0)).ToString(CultureInfo.InvariantCulture);
            view.SafeHavenRemaining = _engine.CorrectAnswersToSafeHaven.ToString(CultureInfo.InvariantCulture);
            view.SafeHavenVisible = !_engine.SafeHavenReached;
            view.PlayersRemaining = _engine.PlayersRemaining.ToString(CultureInfo.InvariantCulture);

            view.Choices = new HostChoiceView[Question.ChoiceCount];
            for (int i = 0; i < view.Choices.Length; i++)
            {
                view.Choices[i] = new HostChoiceView();
            }

            view.QuestionLines = new[] { string.Empty, string.Empty, string.Empty };
            view.Lifelines = LifelineOrder.Select(BuildHostLifeline).ToArray();

            if (_moved)
            {
                view.QuestionValue = _heldValue;
                view.Topic = _heldTopic;
                view.Clock = _heldClock;
                return;
            }

            Question question = _engine.CurrentQuestion;
            view.QuestionValue = MoneyTree.Format(FinalQuestionMissed ? MoneyTree.SafeHavenPrize : _engine.QuestionValue);
            view.QuestionValueWon = revealed && (_engine.Outcome == QuestionOutcome.Correct || FinalQuestionMissed);
            view.Topic = question.Topic;
            view.Clock = ClockText();
            view.ClockColor = CurrentClockColor();
            view.QuestionVisible = stage != QuestionStage.Hidden;
            view.QuestionLines = question.Lines.ToArray();

            bool choicesShown = stage != QuestionStage.Hidden && stage != QuestionStage.QuestionShown;
            bool open = _beat == Beat.Play && _dueAction == null;
            for (int i = 0; i < view.Choices.Length; i++)
            {
                var choice = (AnswerChoice)i;
                view.Choices[i].Text = question.ChoiceLabel(choice);
                view.Choices[i].Visible = choicesShown && _engine.RemovedChoice != choice;
                view.Choices[i].Enabled = open && _engine.CanLockAnswer(choice);
                view.Choices[i].State = ChoiceColor(choice, true);
            }

            switch (stage)
            {
                case QuestionStage.AnswerLocked:
                case QuestionStage.DoubleDipFirstLocked:
                    view.Mark = _engine.SelectedAnswer == question.Correct ? AnswerMark.Correct : AnswerMark.Incorrect;
                    break;
                case QuestionStage.TimeUp:
                case QuestionStage.DoubleDipSecondChance:
                    view.Mark = AnswerMark.Incorrect;
                    break;
                case QuestionStage.Revealed:
                    view.Mark = _engine.Outcome == QuestionOutcome.Correct ? AnswerMark.Correct : AnswerMark.Incorrect;
                    break;
            }

            if (_engine.AudienceVotes != null && _engine.AudiencePercentages != null)
            {
                view.PollEntered = true;
                view.PollVotes = _engine.AudienceVotes.ToArray();
                view.PollPercentages = _engine.AudiencePercentages.ToArray();
                view.PollVisible = _pollVisible && stage == QuestionStage.AudienceResults;
                view.PollCanBeCorrected = _beat == Beat.Play && stage == QuestionStage.AudienceResults;
            }
        }

        private HostLifelineView BuildHostLifeline(Lifeline lifeline)
        {
            var view = new HostLifelineView { Lifeline = lifeline };
            QuestionStage stage = _engine.Stage;
            bool open = _beat == Beat.Play && _dueAction == null;

            view.Visible = IconShown(lifeline, true);
            if (!view.Visible)
            {
                return view;
            }

            if (InProgress(lifeline, stage))
            {
                switch (stage)
                {
                    case QuestionStage.PassHandover:
                    case QuestionStage.AskAFriendPaused:
                    case QuestionStage.DoubleDipSecondChance:
                        view.Enabled = open;
                        view.Hint = "Click again to restart the clock.";
                        break;
                    case QuestionStage.DoubleDipFirstLocked:
                        view.Enabled = open;
                        view.Hint = BreakBeforeReveal != null
                            ? "Click again for the break that comes before the answer is revealed."
                            : "Click again to reveal the first answer.";
                        break;
                    case QuestionStage.DoubleDipFirstGuess:
                        view.Hint = "Waiting for the first answer.";
                        break;
                    default:
                        view.Hint = "In use.";
                        break;
                }

                return view;
            }

            view.Enabled = open && CanUseNow(lifeline);
            switch (lifeline)
            {
                case Lifeline.Pass:
                    view.Hint = stage == QuestionStage.TimeUpPassRequired
                        ? "Time is up: the Pass must be used."
                        : "Pass: the question goes to the next player in line, who must answer it.";
                    break;
                case Lifeline.AskAFriend:
                    view.Hint = "Ask a Friend: the companion helps. The clock restarts at the next 15 second mark.";
                    break;
                case Lifeline.TrustTheComputer:
                    view.Hint = "Trust the Computer: the computer locks in an answer the player must accept.";
                    break;
                case Lifeline.DoubleDip:
                    view.Hint = "Double Dip: two answers. The first must be given at once.";
                    break;
                default:
                    view.Hint = "Ask the Audience: a show of hands. The player must then answer.";
                    break;
            }

            return view;
        }

        private void FillPlayers(HostView view)
        {
            Contestant hotSeat = _engine.HotSeat;
            view.HotSeat = hotSeat != null && !hotSeat.IsEliminated ? hotSeat.Name : string.Empty;
            view.Waiting = string.Join(
                ", ",
                _engine.Line.Where(c => c != hotSeat && !c.IsEliminated).Select(c => c.Name));
            view.Out = string.Join(
                ", ",
                _engine.Contestants
                    .Where(c => c.IsEliminated)
                    .OrderBy(c => c.EliminatedOnQuestion)
                    .Select(c => c.Name + " (Question " + c.EliminatedOnQuestion + ")"));
        }

        private void FillResult(HostView view)
        {
            GameResult result = _engine.Result;
            if (result == null)
            {
                view.AmountWon = MoneyTree.Format(0);
                return;
            }

            string name = result.Player != null ? result.Player.Name : "The player";
            view.AmountWon = MoneyTree.Format(result.Prize);
            switch (result.Reason)
            {
                case GameEndReason.FinalQuestionCorrect:
                    view.Result = name + " answered Question 15 correctly and wins " + view.AmountWon + ".";
                    break;
                case GameEndReason.FinalQuestionMissed:
                    view.Result = name + " missed Question 15 and leaves with " + view.AmountWon + ".";
                    break;
                default:
                    view.Result = result.Prize > 0
                        ? name + " was the last player in the game and leaves with " + view.AmountWon + "."
                        : name + " was the last player in the game and went out before the ¥1,000 safe haven. No prize is won.";
                    break;
            }
        }
    }
}
