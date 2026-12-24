using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography;

namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>
    /// The rules of Otaku Millionaire Hot Seat as a state machine, with no user interface and no sound.
    /// <para>
    /// Six contestants take turns in the Hot Seat over fifteen questions. Every question is used up whether
    /// it is answered correctly or not; a correct answer moves the team one level up the money tree, while a
    /// wrong answer (or running out of time without being able to pass) knocks the Hot Seat player out and
    /// removes the highest amount from the tree. Whoever answers Question 15 correctly wins the amount at
    /// the top of what is left of the tree.
    /// </para>
    /// <para>
    /// Every action method returns false and changes nothing when the action is not allowed at that moment,
    /// so a stray click can never corrupt a game in progress.
    /// </para>
    /// </summary>
    public sealed class GameEngine
    {
        /// <summary>Questions in a game.</summary>
        public const int QuestionCount = 15;

        /// <summary>Contestants in a game.</summary>
        public const int ContestantCount = 6;

        /// <summary>The Pass lifeline can be used on Questions 1 to 10.</summary>
        public const int PassLastQuestion = 10;

        /// <summary>The team lifelines arrive at the start of Level 2.</summary>
        public const int TeamLifelinesFirstQuestion = 6;

        /// <summary>Trust the Computer cannot be used on the final question.</summary>
        public const int TrustTheComputerLastQuestion = 14;

        /// <summary>Ask the Audience arrives at the start of Level 3.</summary>
        public const int AskTheAudienceFirstQuestion = 11;

        /// <summary>After a team lifeline the clock resumes at the next highest multiple of this many seconds.</summary>
        public const int ClockMarkSeconds = 15;

        private readonly Question[] _questions;
        private readonly Contestant[] _contestants;
        private readonly List<Contestant> _line = new List<Contestant>();
        private readonly HashSet<Lifeline> _usedTeamLifelines = new HashSet<Lifeline>();
        private readonly Func<int, int> _randomIndex;
        private int _resumeSeconds;
        private int[] _audienceVotes;
        private int[] _audiencePercentages;
        private readonly QuestionOutcome[] _outcomes = new QuestionOutcome[QuestionCount];
        private readonly int[] _levelsPlayed = new int[QuestionCount];

        /// <param name="questions">The fifteen questions, in the order they will be asked.</param>
        /// <param name="contestantNames">Up to six names in line order; missing or blank names become
        /// "Player 1" to "Player 6".</param>
        /// <param name="timeSource">Time source for the clock; null uses the system timer.</param>
        /// <param name="randomIndex">Given a count, returns a random index below it (used by Trust the
        /// Computer); null uses a cryptographic random number generator.</param>
        public GameEngine(
            IList<Question> questions,
            IList<string> contestantNames = null,
            Func<TimeSpan> timeSource = null,
            Func<int, int> randomIndex = null)
        {
            if (questions == null)
            {
                throw new ArgumentNullException(nameof(questions));
            }

            if (questions.Count != QuestionCount || questions.Any(q => q == null))
            {
                throw new ArgumentException("A game needs exactly fifteen questions.", nameof(questions));
            }

            _questions = questions.ToArray();
            _contestants = new Contestant[ContestantCount];
            for (int i = 0; i < ContestantCount; i++)
            {
                string name = contestantNames != null && i < contestantNames.Count ? contestantNames[i] : null;
                _contestants[i] = new Contestant(i + 1, name);
                _line.Add(_contestants[i]);
            }

            _randomIndex = randomIndex ?? CryptographicIndex;
            Clock = new GameClock(timeSource);
            Questions = new ReadOnlyCollection<Question>(_questions);
            Contestants = new ReadOnlyCollection<Contestant>(_contestants);
            Line = _line.AsReadOnly();

            QuestionNumber = 1;
            BeginQuestion();
        }

        // ------------------------------------------------------------------ the game as a whole

        /// <summary>The fifteen questions.</summary>
        public IReadOnlyList<Question> Questions { get; }

        /// <summary>All six contestants in their starting order.</summary>
        public IReadOnlyList<Contestant> Contestants { get; }

        /// <summary>The players still in the game in line order; the first one is in the Hot Seat.</summary>
        public IReadOnlyList<Contestant> Line { get; }

        /// <summary>The player in the Hot Seat, or null once the last player has left the game.</summary>
        public Contestant HotSeat
        {
            get { return _line.Count > 0 ? _line[0] : null; }
        }

        /// <summary>The question countdown clock.</summary>
        public GameClock Clock { get; }

        /// <summary>Number of the current question, 1 to 15.</summary>
        public int QuestionNumber { get; private set; }

        /// <summary>The current question.</summary>
        public Question CurrentQuestion
        {
            get { return _questions[QuestionNumber - 1]; }
        }

        /// <summary>Level of the current question, 1 to 4.</summary>
        public int Level
        {
            get { return LevelOfQuestion(QuestionNumber); }
        }

        /// <summary>Full time allowed for the current question, in seconds.</summary>
        public int TimeLimitSeconds
        {
            get { return TimeLimitForQuestion(QuestionNumber); }
        }

        /// <summary>Where the current question stands.</summary>
        public QuestionStage Stage { get; private set; }

        /// <summary>Questions answered correctly so far, which is also the money tree level reached.</summary>
        public int CorrectAnswers { get; private set; }

        /// <summary>Players knocked out so far.</summary>
        public int Eliminations { get; private set; }

        /// <summary>Players still in the game. Drops the moment a wrong answer is revealed.</summary>
        public int PlayersRemaining
        {
            get { return ContestantCount - Eliminations; }
        }

        /// <summary>The highest level still on the money tree. Each knockout removes the top level.</summary>
        public int TopLevel
        {
            get { return MoneyTree.LevelCount - Eliminations; }
        }

        /// <summary>
        /// The top prize of the game as it stands, in yen. A knockout takes the top level off the money tree
        /// for the questions that follow. The knockout that ends the game (the last player's, or a miss on the
        /// final question) has no question to follow, so the amount the last question was played under stays.
        /// </summary>
        public int TopPrize
        {
            get
            {
                if (SecondChanceTaken)
                {
                    return SecondChanceValue;
                }

                int knockouts = EndedByKnockout ? Eliminations - 1 : Eliminations;
                return MoneyTree.ValueOf(MoneyTree.LevelCount - knockouts);
            }
        }

        /// <summary>True once a knockout has decided the game: nobody is left, or the final question was missed.</summary>
        private bool EndedByKnockout
        {
            get
            {
                bool decided = Stage == QuestionStage.Revealed || Stage == QuestionStage.GameOver;
                bool missed = Outcome == QuestionOutcome.Incorrect || Outcome == QuestionOutcome.TimedOut;
                return decided && missed && Eliminations > 0
                       && (QuestionNumber == QuestionCount || PlayersRemaining == 0);
            }
        }

        /// <summary>The money tree level the current question is played for.</summary>
        public int QuestionLevel { get; private set; }

        /// <summary>What the current question is worth, in yen.</summary>
        public int QuestionValue
        {
            get
            {
                if (QuestionNumber == QuestionCount && SecondChanceTaken)
                {
                    return SecondChanceValue;
                }

                return MoneyTree.ValueOf(QuestionLevel);
            }
        }

        /// <summary>True once the ¥1,000 level has been won, which guarantees ¥1,000 to the last player out.</summary>
        public bool SafeHavenReached
        {
            get { return CorrectAnswers >= MoneyTree.SafeHavenLevel; }
        }

        /// <summary>Correct answers still needed to secure the ¥1,000 safe haven.</summary>
        public int CorrectAnswersToSafeHaven
        {
            get { return Math.Max(0, MoneyTree.SafeHavenLevel - CorrectAnswers); }
        }

        /// <summary>Questions left to play, counting the current one.</summary>
        public int QuestionsRemaining
        {
            get { return QuestionCount - QuestionNumber + 1; }
        }

        /// <summary>True when the Hot Seat changed hands because the previous question knocked a player out.</summary>
        public bool NewPlayerThisQuestion { get; private set; }

        /// <summary>The final result, available once <see cref="Stage"/> is <see cref="QuestionStage.GameOver"/>.</summary>
        public GameResult Result { get; private set; }

        /// <summary>
        /// What is lost if the Hot Seat player misses the current question. While other players remain it is
        /// the drop of the top prize (¥1,000,000 to ¥250,000 is ¥750,000). For the last player, and on
        /// Question 15, it is the amount played for less whatever the miss still pays (¥1,000 on Question 15
        /// or once the safe haven is reached).
        /// </summary>
        public int AmountAtRisk
        {
            get
            {
                if (Stage == QuestionStage.GameOver || PlayersRemaining <= 0)
                {
                    return 0;
                }

                if (QuestionNumber == QuestionCount)
                {
                    return Math.Max(0, QuestionValue - MoneyTree.SafeHavenPrize);
                }

                if (PlayersRemaining >= 2)
                {
                    return MoneyTree.ValueOf(TopLevel) - MoneyTree.ValueOf(TopLevel - 1);
                }

                return Math.Max(0, TopPrize - (SafeHavenReached ? MoneyTree.SafeHavenPrize : 0));
            }
        }

        /// <summary>How a question ended: <see cref="QuestionOutcome.None"/> until its answer is revealed.</summary>
        public QuestionOutcome OutcomeOf(int questionNumber)
        {
            if (questionNumber < 1 || questionNumber > QuestionCount)
            {
                throw new ArgumentOutOfRangeException(nameof(questionNumber));
            }

            return _outcomes[questionNumber - 1];
        }

        /// <summary>The money tree level a question was played for, or 0 when it has not been reached yet.</summary>
        public int LevelPlayedFor(int questionNumber)
        {
            if (questionNumber < 1 || questionNumber > QuestionCount)
            {
                throw new ArgumentOutOfRangeException(nameof(questionNumber));
            }

            return _levelsPlayed[questionNumber - 1];
        }

        // ------------------------------------------------------------------ the current question

        /// <summary>The answer currently locked in, if any.</summary>
        public AnswerChoice? SelectedAnswer { get; private set; }

        /// <summary>The choice taken off the board by a wrong first Double Dip answer, if any.</summary>
        public AnswerChoice? RemovedChoice { get; private set; }

        /// <summary>True when Trust the Computer locked in the answer, which then cannot be changed.</summary>
        public bool AnswerLockedByComputer { get; private set; }

        /// <summary>True when this question was passed to the Hot Seat player, who must therefore answer it.</summary>
        public bool ForcedToAnswer { get; private set; }

        /// <summary>The player who passed this question, if it was passed.</summary>
        public Contestant PassedBy { get; private set; }

        /// <summary>True once Ask a Friend, Double Dip or Trust the Computer has been used on this question:
        /// no other lifeline may follow.</summary>
        public bool LifelinesClosed { get; private set; }

        /// <summary>True once Ask the Audience has been used on this question: the player must answer, and
        /// Trust the Computer may not follow.</summary>
        public bool AudienceUsedThisQuestion { get; private set; }

        /// <summary>True once Double Dip has been used on this question.</summary>
        public bool DoubleDipUsedThisQuestion { get; private set; }

        /// <summary>How the question was resolved; set when the answer is revealed.</summary>
        public QuestionOutcome Outcome { get; private set; }

        /// <summary>What the clock will read when it is next restarted, in seconds.</summary>
        public int PendingClockSeconds
        {
            get { return _resumeSeconds; }
        }

        /// <summary>Audience votes for A to D as entered by the host, or null before they are entered.</summary>
        public IReadOnlyList<int> AudienceVotes
        {
            get { return _audienceVotes == null ? null : Array.AsReadOnly(_audienceVotes); }
        }

        /// <summary>Audience result for A to D as whole percentages adding up to 100, or null before the
        /// votes are entered.</summary>
        public IReadOnlyList<int> AudiencePercentages
        {
            get { return _audiencePercentages == null ? null : Array.AsReadOnly(_audiencePercentages); }
        }

        // ------------------------------------------------------------------ second chance

        /// <summary>True once the Second Chance has been taken for Question 15.</summary>
        public bool SecondChanceTaken { get; private set; }

        /// <summary>
        /// True when the Second Chance may be offered: Question 15 has not been shown yet and ¥20,000 (the
        /// first amount of Level 3) is still on the money tree.
        /// </summary>
        public bool SecondChanceAvailable
        {
            get
            {
                return QuestionNumber == QuestionCount
                       && Stage == QuestionStage.Hidden
                       && !SecondChanceTaken
                       && TopLevel >= MoneyTree.SecondChanceMinimumTopLevel;
            }
        }

        /// <summary>What Question 15 is worth under the Second Chance: ¥2,000,000 when ¥1,000,000 was still in
        /// play, otherwise ¥1,000,000. The amount is settled the moment the Second Chance is taken and does
        /// not change afterwards, whatever happens on the question.</summary>
        public int SecondChanceValue
        {
            get
            {
                if (SecondChanceTaken)
                {
                    return _secondChanceValue;
                }

                return TopLevel >= MoneyTree.LevelCount
                    ? MoneyTree.SecondChanceDoubledPrize
                    : MoneyTree.SecondChancePrize;
            }
        }

        private int _secondChanceValue;

        /// <summary>
        /// Takes the Second Chance: Question 15 is played for ¥1,000,000 (or ¥2,000,000 when ¥1,000,000 was
        /// still in play) and every lifeline is given up.
        /// </summary>
        public bool TakeSecondChance()
        {
            if (!SecondChanceAvailable)
            {
                return false;
            }

            _secondChanceValue = SecondChanceValue;
            SecondChanceTaken = true;
            return true;
        }

        // ------------------------------------------------------------------ asking the question

        /// <summary>True when the question text can be shown to the players.</summary>
        public bool CanShowQuestion
        {
            get { return Stage == QuestionStage.Hidden; }
        }

        /// <summary>Shows the question text to the players.</summary>
        public bool ShowQuestion()
        {
            if (!CanShowQuestion)
            {
                return false;
            }

            Stage = QuestionStage.QuestionShown;
            return true;
        }

        /// <summary>True when the choices can be shown, which starts the clock.</summary>
        public bool CanShowChoices
        {
            get { return Stage == QuestionStage.QuestionShown; }
        }

        /// <summary>Shows the four choices and starts the clock at the question's full time.</summary>
        public bool ShowChoices()
        {
            if (!CanShowChoices)
            {
                return false;
            }

            _resumeSeconds = TimeLimitSeconds;
            Clock.Set(TimeLimitSeconds);
            Clock.Start();
            Stage = QuestionStage.ClockRunning;
            return true;
        }

        /// <summary>
        /// Checks the clock. Call this regularly while a question is in play. Returns true at the moment time
        /// runs out, after which the stage is <see cref="QuestionStage.TimeUpPassRequired"/> (the player still
        /// holds a usable Pass, which must be used) or <see cref="QuestionStage.TimeUp"/>.
        /// </summary>
        public bool Tick()
        {
            if (Stage != QuestionStage.ClockRunning || !Clock.IsExpired)
            {
                return false;
            }

            Clock.Set(0);
            Stage = IsUsableThisQuestion(Lifeline.Pass)
                ? QuestionStage.TimeUpPassRequired
                : QuestionStage.TimeUp;
            return true;
        }

        // ------------------------------------------------------------------ answering

        /// <summary>
        /// True when the given choice can be locked in as the player's final answer. A locked answer may be
        /// corrected until it is revealed, except when the computer chose it.
        /// <para>
        /// An answer can still be entered when the clock has run out, until the time-out is acted on
        /// (the Pass, or the reveal). The player's word stops the clock; the host's click only tells the
        /// program, and comes a moment later. An answer given in the last half second would otherwise
        /// count as none, with the player out. The host, who heard it, decides whether it came in
        /// time - as in the original program, whose choices stay live when the clock has stopped at 0.
        /// </para>
        /// </summary>
        public bool CanLockAnswer(AnswerChoice choice)
        {
            if (RemovedChoice.HasValue && RemovedChoice.Value == choice)
            {
                return false;
            }

            switch (Stage)
            {
                case QuestionStage.ClockRunning:
                case QuestionStage.TimeUp:
                case QuestionStage.TimeUpPassRequired:
                    return true;
                case QuestionStage.DoubleDipFirstGuess:
                    return true;
                case QuestionStage.AnswerLocked:
                case QuestionStage.DoubleDipFirstLocked:
                    return !AnswerLockedByComputer;
                default:
                    return false;
            }
        }

        /// <summary>Locks in the player's final answer and stops the clock.</summary>
        public bool LockAnswer(AnswerChoice choice)
        {
            Tick();
            if (!CanLockAnswer(choice))
            {
                return false;
            }

            if (Stage == QuestionStage.ClockRunning)
            {
                Clock.Stop();
                Stage = QuestionStage.AnswerLocked;
            }
            else if (Stage == QuestionStage.TimeUp || Stage == QuestionStage.TimeUpPassRequired)
            {
                // Entered after the clock ran out, for an answer that was given before it did. The
                // clock stays at 0 and a Pass the player holds is not used.
                Stage = QuestionStage.AnswerLocked;
            }
            else if (Stage == QuestionStage.DoubleDipFirstGuess)
            {
                Stage = QuestionStage.DoubleDipFirstLocked;
            }

            SelectedAnswer = choice;
            return true;
        }

        /// <summary>True when the answer can be revealed.</summary>
        public bool CanReveal
        {
            get
            {
                return Stage == QuestionStage.AnswerLocked
                       || Stage == QuestionStage.DoubleDipFirstLocked
                       || Stage == QuestionStage.TimeUp;
            }
        }

        /// <summary>
        /// Reveals whether the locked answer is right and applies the result. A correct answer moves the team
        /// up one level; a wrong answer or a time-out knocks the Hot Seat player out and removes the top level
        /// of the money tree. A wrong first Double Dip answer instead removes that choice and leaves the
        /// question open (<see cref="QuestionStage.DoubleDipSecondChance"/>).
        /// </summary>
        public bool Reveal()
        {
            if (!CanReveal)
            {
                return false;
            }

            AnswerChoice correct = CurrentQuestion.Correct;

            if (Stage == QuestionStage.DoubleDipFirstLocked)
            {
                if (SelectedAnswer == correct)
                {
                    Finish(QuestionOutcome.Correct);
                }
                else
                {
                    RemovedChoice = SelectedAnswer;
                    SelectedAnswer = null;
                    Stage = QuestionStage.DoubleDipSecondChance;
                }

                return true;
            }

            if (Stage == QuestionStage.TimeUp)
            {
                Finish(QuestionOutcome.TimedOut);
            }
            else
            {
                Finish(SelectedAnswer == correct ? QuestionOutcome.Correct : QuestionOutcome.Incorrect);
            }

            return true;
        }

        /// <summary>True when the game can move on from a revealed question.</summary>
        public bool CanContinue
        {
            get { return Stage == QuestionStage.Revealed; }
        }

        /// <summary>
        /// Moves on from a revealed question: to the next question (bringing the next player into the Hot Seat
        /// after a knockout) or to the end of the game.
        /// </summary>
        public bool Continue()
        {
            if (!CanContinue)
            {
                return false;
            }

            Contestant player = HotSeat;
            bool correct = Outcome == QuestionOutcome.Correct;

            if (!correct)
            {
                _line.RemoveAt(0);
            }

            if (QuestionNumber == QuestionCount)
            {
                GameEndReason reason = correct ? GameEndReason.FinalQuestionCorrect : GameEndReason.FinalQuestionMissed;
                End(reason, PrizeFor(reason), player);
                return true;
            }

            if (_line.Count == 0)
            {
                End(GameEndReason.LastPlayerEliminated, PrizeFor(GameEndReason.LastPlayerEliminated), player);
                return true;
            }

            QuestionNumber++;
            BeginQuestion();
            NewPlayerThisQuestion = !correct;
            return true;
        }

        // ------------------------------------------------------------------ lifelines

        /// <summary>True once a team lifeline has been spent. Each team lifeline can be used once per game.</summary>
        public bool IsTeamLifelineUsed(Lifeline lifeline)
        {
            return _usedTeamLifelines.Contains(lifeline);
        }

        /// <summary>
        /// True when the lifeline is in the Hot Seat player's hands for the current question: it has not been
        /// spent and the question is inside the lifeline's range.
        /// </summary>
        public bool IsHeld(Lifeline lifeline)
        {
            if (Stage == QuestionStage.GameOver || HotSeat == null)
            {
                return false;
            }

            switch (lifeline)
            {
                case Lifeline.Pass:
                    return QuestionNumber <= PassLastQuestion && HotSeat.HasPass && !HotSeat.IsEliminated;
                case Lifeline.AskAFriend:
                case Lifeline.DoubleDip:
                    return QuestionNumber >= TeamLifelinesFirstQuestion
                           && !_usedTeamLifelines.Contains(lifeline)
                           && !SecondChanceTaken;
                case Lifeline.TrustTheComputer:
                    return QuestionNumber >= TeamLifelinesFirstQuestion
                           && QuestionNumber <= TrustTheComputerLastQuestion
                           && !_usedTeamLifelines.Contains(lifeline);
                case Lifeline.AskTheAudience:
                    return QuestionNumber >= AskTheAudienceFirstQuestion
                           && !_usedTeamLifelines.Contains(lifeline)
                           && !SecondChanceTaken;
                default:
                    return false;
            }
        }

        /// <summary>
        /// True when the lifeline is held and nothing that already happened on this question rules it out:
        /// no lifeline may follow Ask a Friend, Double Dip or Trust the Computer; Trust the Computer and Pass
        /// may not follow Ask the Audience; a player who was passed the question must answer it, so they can
        /// neither pass nor take two shots with Double Dip (Ask a Friend and Trust the Computer stay open to
        /// them, as in the original game); and the last player left has nobody to pass to.
        /// </summary>
        public bool IsUsableThisQuestion(Lifeline lifeline)
        {
            if (!IsHeld(lifeline) || LifelinesClosed)
            {
                return false;
            }

            switch (lifeline)
            {
                case Lifeline.Pass:
                    return !ForcedToAnswer && !AudienceUsedThisQuestion && PlayersRemaining >= 2;
                case Lifeline.TrustTheComputer:
                    return !AudienceUsedThisQuestion;
                case Lifeline.DoubleDip:
                    return !ForcedToAnswer;
                default:
                    return true;
            }
        }

        /// <summary>
        /// True when the lifeline can be used right now. Lifelines are used while the clock is running; Pass
        /// can (and must) also be used when time runs out on a player who still holds a usable Pass.
        /// <para>
        /// The other four can still be entered when the clock has run out, until the time-out is acted
        /// on (the Pass, or the reveal) - for the reason an answer can (see <see cref="CanLockAnswer"/>):
        /// the player's word stops the clock, and the host's click only tells the program. The host,
        /// who heard it, decides whether it came in time. The clock then restarts at 15 seconds, the
        /// next mark above 0, as in the original program.
        /// </para>
        /// </summary>
        public bool CanUse(Lifeline lifeline)
        {
            if (!IsUsableThisQuestion(lifeline))
            {
                return false;
            }

            if (Stage == QuestionStage.TimeUpPassRequired)
            {
                return true;
            }

            if (Stage == QuestionStage.TimeUp)
            {
                // Nobody to pass to, or the question was passed to this player.
                return lifeline != Lifeline.Pass;
            }

            return Stage == QuestionStage.ClockRunning && !Clock.IsExpired;
        }

        /// <summary>
        /// Pass: the Hot Seat player gives up their Pass and goes to the back of the line; the next player
        /// takes the Hot Seat and must answer this question with a fresh clock.
        /// </summary>
        public bool UsePass()
        {
            Tick();
            if (!CanUse(Lifeline.Pass))
            {
                return false;
            }

            Clock.Stop();
            Contestant passer = HotSeat;
            passer.HasPass = false;
            _line.RemoveAt(0);
            _line.Add(passer);

            PassedBy = passer;
            ForcedToAnswer = true;
            SelectedAnswer = null;
            _resumeSeconds = TimeLimitSeconds;
            Clock.Set(_resumeSeconds);
            Stage = QuestionStage.PassHandover;
            return true;
        }

        /// <summary>
        /// Ask a Friend: stops the clock; when restarted it resumes at the next highest 15 second mark. No
        /// other lifeline may be used on this question afterwards.
        /// </summary>
        public bool UseAskAFriend()
        {
            Tick();
            if (!CanUse(Lifeline.AskAFriend))
            {
                return false;
            }

            PauseForTeamLifeline(Lifeline.AskAFriend);
            LifelinesClosed = true;
            Stage = QuestionStage.AskAFriendPaused;
            return true;
        }

        /// <summary>
        /// Double Dip: stops the clock and waits for the first final answer. If that answer is wrong the choice
        /// is removed and the clock resumes at the next highest 15 second mark for a second answer. No other
        /// lifeline may be used on this question afterwards.
        /// </summary>
        public bool UseDoubleDip()
        {
            Tick();
            if (!CanUse(Lifeline.DoubleDip))
            {
                return false;
            }

            PauseForTeamLifeline(Lifeline.DoubleDip);
            LifelinesClosed = true;
            DoubleDipUsedThisQuestion = true;
            Stage = QuestionStage.DoubleDipFirstGuess;
            return true;
        }

        /// <summary>
        /// Trust the Computer: the computer picks one of the choices at random and locks it in as the player's
        /// final answer. The player must accept it.
        /// </summary>
        public bool UseTrustTheComputer()
        {
            Tick();
            if (!CanUse(Lifeline.TrustTheComputer))
            {
                return false;
            }

            Clock.Stop();
            _usedTeamLifelines.Add(Lifeline.TrustTheComputer);

            List<AnswerChoice> options = Enum.GetValues(typeof(AnswerChoice))
                .Cast<AnswerChoice>()
                .Where(c => !RemovedChoice.HasValue || RemovedChoice.Value != c)
                .ToList();
            int index = _randomIndex(options.Count);
            if (index < 0 || index >= options.Count)
            {
                index = 0;
            }

            SelectedAnswer = options[index];
            AnswerLockedByComputer = true;
            LifelinesClosed = true;
            Stage = QuestionStage.AnswerLocked;
            return true;
        }

        /// <summary>
        /// Ask the Audience: stops the clock while the audience votes by show of hands. Afterwards the player
        /// must answer; Double Dip and Ask a Friend may still be used, Trust the Computer may not.
        /// </summary>
        public bool UseAskTheAudience()
        {
            Tick();
            if (!CanUse(Lifeline.AskTheAudience))
            {
                return false;
            }

            PauseForTeamLifeline(Lifeline.AskTheAudience);
            AudienceUsedThisQuestion = true;
            Stage = QuestionStage.AudienceVoting;
            return true;
        }

        /// <summary>True when the audience vote can be entered or corrected.</summary>
        public bool CanSetAudienceVotes
        {
            get { return Stage == QuestionStage.AudienceVoting || Stage == QuestionStage.AudienceResults; }
        }

        /// <summary>Records the number of hands raised for A, B, C and D and works out the percentages.</summary>
        public bool SetAudienceVotes(int votesA, int votesB, int votesC, int votesD)
        {
            if (!CanSetAudienceVotes || votesA < 0 || votesB < 0 || votesC < 0 || votesD < 0)
            {
                return false;
            }

            _audienceVotes = new[] { votesA, votesB, votesC, votesD };
            _audiencePercentages = ToPercentages(_audienceVotes);
            Stage = QuestionStage.AudienceResults;
            return true;
        }

        /// <summary>
        /// True when a question is in play with its clock held still. This only happens after
        /// <see cref="Restore"/> put back a moment at which the clock was counting down: the clock then
        /// waits at the time it showed, until <see cref="ResumeClock"/> lets it run on. Answers and
        /// lifelines can be entered meanwhile, as with a running clock.
        /// </summary>
        public bool ClockHeld
        {
            get { return Stage == QuestionStage.ClockRunning && !Clock.IsRunning; }
        }

        /// <summary>True when the clock is stopped for a lifeline, or held after a restore
        /// (<see cref="ClockHeld"/>) with time left on it, and can be restarted.</summary>
        public bool CanResumeClock
        {
            get
            {
                return Stage == QuestionStage.PassHandover
                       || Stage == QuestionStage.AskAFriendPaused
                       || Stage == QuestionStage.DoubleDipSecondChance
                       || Stage == QuestionStage.AudienceResults
                       || (ClockHeld && !Clock.IsExpired);
            }
        }

        /// <summary>Restarts the clock after a lifeline, from <see cref="PendingClockSeconds"/>. A clock held
        /// after a restore (<see cref="ClockHeld"/>) runs on from the exact time it shows instead.</summary>
        public bool ResumeClock()
        {
            if (!CanResumeClock)
            {
                return false;
            }

            if (!ClockHeld)
            {
                Clock.Set(_resumeSeconds);
            }

            Clock.Start();
            Stage = QuestionStage.ClockRunning;
            return true;
        }

        // ------------------------------------------------------------------ capture and restore

        /// <summary>
        /// Takes down the complete state of the game at this moment: everything the engine holds beyond the
        /// questions themselves. Nothing in the game changes. The snapshot can be kept in memory (to step
        /// back to it) or written out as text (to carry on after the program was closed).
        /// </summary>
        public EngineSnapshot Capture()
        {
            return new EngineSnapshot(CaptureState());
        }

        /// <summary>
        /// Puts the game back to exactly the state of the snapshot, names included. The clock is left
        /// stopped at the time it showed; when it was counting down at that moment it is held
        /// (<see cref="ClockHeld"/>) and only runs again through <see cref="ResumeClock"/>. Nothing the
        /// computer chose before is chosen again: an answer locked in by Trust the Computer comes back as it
        /// was.
        /// <para>
        /// Returns false and changes nothing when there is no snapshot, when it was made for another number
        /// of questions or players, or when its final prize is not the prize this engine works out for that
        /// ending.
        /// </para>
        /// </summary>
        public bool Restore(EngineSnapshot snapshot)
        {
            if (snapshot == null || !Fits(snapshot.State))
            {
                return false;
            }

            EngineState before = CaptureState();
            Apply(snapshot.State);
            if (Result != null && Result.Prize != PrizeFor(Result.Reason))
            {
                // Refused: the game goes back to where it was, with its clock running on if it was running.
                Apply(before);
                if (before.ClockRunning)
                {
                    Clock.Start();
                }

                return false;
            }

            return true;
        }

        private EngineState CaptureState()
        {
            var state = new EngineState();
            state.QuestionCount = QuestionCount;
            state.QuestionNumber = QuestionNumber;
            state.Stage = Stage;
            state.CorrectAnswers = CorrectAnswers;
            state.Eliminations = Eliminations;
            state.QuestionLevel = QuestionLevel;
            state.NewPlayerThisQuestion = NewPlayerThisQuestion;
            state.Outcome = Outcome;
            state.SelectedAnswer = SelectedAnswer;
            state.RemovedChoice = RemovedChoice;
            state.AnswerLockedByComputer = AnswerLockedByComputer;
            state.ForcedToAnswer = ForcedToAnswer;
            state.PassedBySeat = PassedBy != null ? PassedBy.Seat : 0;
            state.LifelinesClosed = LifelinesClosed;
            state.AudienceUsedThisQuestion = AudienceUsedThisQuestion;
            state.DoubleDipUsedThisQuestion = DoubleDipUsedThisQuestion;
            state.UsedTeamLifelines = _usedTeamLifelines.OrderBy(l => (int)l).ToArray();
            state.AudienceVotes = _audienceVotes == null ? null : (int[])_audienceVotes.Clone();
            state.SecondChanceTaken = SecondChanceTaken;
            state.SecondChanceValue = _secondChanceValue;
            state.ResumeSeconds = _resumeSeconds;
            state.ClockTicks = Clock.Remaining.Ticks;
            state.ClockRunning = Clock.IsRunning;
            state.Outcomes = (QuestionOutcome[])_outcomes.Clone();
            state.LevelsPlayed = (int[])_levelsPlayed.Clone();
            state.LineSeats = _line.Select(c => c.Seat).ToArray();
            state.Names = _contestants.Select(c => c.Name).ToArray();
            state.HasPass = _contestants.Select(c => c.HasPass).ToArray();
            state.EliminatedOn = _contestants.Select(c => c.IsEliminated ? c.EliminatedOnQuestion : 0).ToArray();
            state.ResultReason = Result != null ? Result.Reason : GameEndReason.None;
            state.ResultPrize = Result != null ? Result.Prize : 0;
            state.ResultPlayerSeat = Result != null && Result.Player != null ? Result.Player.Seat : 0;
            return state;
        }

        /// <summary>True when the values can be put into this engine without anything being out of range.</summary>
        private static bool Fits(EngineState state)
        {
            if (state == null
                || state.QuestionCount != QuestionCount
                || state.QuestionNumber < 1 || state.QuestionNumber > QuestionCount
                || state.QuestionLevel < 1 || state.QuestionLevel > MoneyTree.LevelCount
                || state.Eliminations < 0 || state.Eliminations > ContestantCount
                || state.ResumeSeconds < 0 || state.ClockTicks < 0
                || state.Outcomes == null || state.Outcomes.Length != QuestionCount
                || state.LevelsPlayed == null || state.LevelsPlayed.Length != QuestionCount
                || state.Names == null || state.Names.Length != ContestantCount
                || state.HasPass == null || state.HasPass.Length != ContestantCount
                || state.EliminatedOn == null || state.EliminatedOn.Length != ContestantCount
                || state.UsedTeamLifelines == null
                || state.LineSeats == null || state.LineSeats.Length > ContestantCount
                || state.LineSeats.Any(seat => seat < 1 || seat > ContestantCount)
                || state.PassedBySeat < 0 || state.PassedBySeat > ContestantCount
                || state.ResultPlayerSeat < 0 || state.ResultPlayerSeat > ContestantCount
                || (state.AudienceVotes != null
                    && (state.AudienceVotes.Length != Question.ChoiceCount || state.AudienceVotes.Any(v => v < 0))))
            {
                return false;
            }

            // A game that is over names its ending and the player it ended on; a game in play has a
            // player in the Hot Seat.
            bool over = state.Stage == QuestionStage.GameOver;
            return over
                ? state.ResultReason != GameEndReason.None && state.ResultPlayerSeat != 0
                : state.ResultReason == GameEndReason.None && state.LineSeats.Length > 0;
        }

        private void Apply(EngineState state)
        {
            for (int i = 0; i < ContestantCount; i++)
            {
                Contestant contestant = _contestants[i];
                contestant.Name = Contestant.CleanName(contestant.Seat, state.Names[i]);
                contestant.HasPass = state.HasPass[i];
                contestant.IsEliminated = state.EliminatedOn[i] != 0;
                contestant.EliminatedOnQuestion = state.EliminatedOn[i];
            }

            _line.Clear();
            foreach (int seat in state.LineSeats)
            {
                _line.Add(_contestants[seat - 1]);
            }

            _usedTeamLifelines.Clear();
            foreach (Lifeline lifeline in state.UsedTeamLifelines)
            {
                _usedTeamLifelines.Add(lifeline);
            }

            Array.Copy(state.Outcomes, _outcomes, QuestionCount);
            Array.Copy(state.LevelsPlayed, _levelsPlayed, QuestionCount);

            QuestionNumber = state.QuestionNumber;
            Stage = state.Stage;
            CorrectAnswers = state.CorrectAnswers;
            Eliminations = state.Eliminations;
            QuestionLevel = state.QuestionLevel;
            NewPlayerThisQuestion = state.NewPlayerThisQuestion;
            Outcome = state.Outcome;
            SelectedAnswer = state.SelectedAnswer;
            RemovedChoice = state.RemovedChoice;
            AnswerLockedByComputer = state.AnswerLockedByComputer;
            ForcedToAnswer = state.ForcedToAnswer;
            PassedBy = state.PassedBySeat != 0 ? _contestants[state.PassedBySeat - 1] : null;
            LifelinesClosed = state.LifelinesClosed;
            AudienceUsedThisQuestion = state.AudienceUsedThisQuestion;
            DoubleDipUsedThisQuestion = state.DoubleDipUsedThisQuestion;
            _audienceVotes = state.AudienceVotes == null ? null : (int[])state.AudienceVotes.Clone();
            _audiencePercentages = _audienceVotes == null ? null : ToPercentages(_audienceVotes);
            SecondChanceTaken = state.SecondChanceTaken;
            _secondChanceValue = state.SecondChanceValue;
            _resumeSeconds = state.ResumeSeconds;
            Result = state.Stage == QuestionStage.GameOver
                ? new GameResult(state.ResultReason, state.ResultPrize, _contestants[state.ResultPlayerSeat - 1])
                : null;

            // The clock always comes back stopped, whatever it was doing when the snapshot was taken.
            Clock.Restore(TimeSpan.FromTicks(state.ClockTicks));
        }

        // ------------------------------------------------------------------ fixed facts

        /// <summary>Level of a question: Questions 1-5 are Level 1, 6-10 Level 2, 11-14 Level 3, 15 Level 4.</summary>
        public static int LevelOfQuestion(int questionNumber)
        {
            if (questionNumber < 1 || questionNumber > QuestionCount)
            {
                throw new ArgumentOutOfRangeException(nameof(questionNumber));
            }

            if (questionNumber <= 5)
            {
                return 1;
            }

            if (questionNumber <= 10)
            {
                return 2;
            }

            return questionNumber <= 14 ? 3 : 4;
        }

        /// <summary>Time limit of a question in seconds: 15 for Questions 1-5, 30 for 6-10, 45 for 11-15.
        /// The limit follows the question's difficulty, never its value.</summary>
        public static int TimeLimitForQuestion(int questionNumber)
        {
            switch (LevelOfQuestion(questionNumber))
            {
                case 1:
                    return 15;
                case 2:
                    return 30;
                default:
                    return 45;
            }
        }

        /// <summary>
        /// Where the clock resumes after a team lifeline: the next highest 15 second mark (34 becomes 45,
        /// 24 becomes 30), never more than the question's full time and never less than 15 seconds.
        /// </summary>
        public static int RoundUpToClockMark(TimeSpan remaining, int timeLimitSeconds)
        {
            double seconds = Math.Max(0.0, remaining.TotalSeconds);
            int mark = ((int)Math.Floor(seconds / ClockMarkSeconds) + 1) * ClockMarkSeconds;
            mark = Math.Min(mark, timeLimitSeconds);
            return Math.Max(mark, ClockMarkSeconds);
        }

        /// <summary>
        /// Where a clock that waits after a restore (<see cref="ClockHeld"/>) restarts: the 15 second mark
        /// at or above the time it shows (17.5 becomes 30, 14.9 becomes 15), never more than the question's
        /// full time and never less than 15 seconds. A clock that stands exactly on a mark restarts at
        /// that mark: it was set there by the question or by a lifeline and has not yet run, so 15.0
        /// restarts at 15 and not, as after a lifeline, at 30.
        /// </summary>
        /// <param name="shownTenths">What the clock shows, in tenths of a second.</param>
        /// <param name="timeLimitSeconds">The question's full time.</param>
        public static int ClockMarkAtOrAbove(int shownTenths, int timeLimitSeconds)
        {
            int markTenths = ClockMarkSeconds * 10;
            int tenths = Math.Max(0, shownTenths);
            int mark = ((tenths + markTenths - 1) / markTenths) * ClockMarkSeconds;
            mark = Math.Min(mark, timeLimitSeconds);
            return Math.Max(mark, ClockMarkSeconds);
        }

        /// <summary>
        /// Turns four vote counts into whole percentages that add up to exactly 100 (largest remainder
        /// method). With no votes at all every choice shows 0.
        /// </summary>
        public static int[] ToPercentages(IList<int> votes)
        {
            if (votes == null)
            {
                throw new ArgumentNullException(nameof(votes));
            }

            int count = votes.Count;
            var result = new int[count];
            long total = 0;
            for (int i = 0; i < count; i++)
            {
                if (votes[i] < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(votes), "Vote counts cannot be negative.");
                }

                total += votes[i];
            }

            if (total == 0)
            {
                return result;
            }

            var remainders = new long[count];
            int assigned = 0;
            for (int i = 0; i < count; i++)
            {
                long scaled = votes[i] * 100L;
                result[i] = (int)(scaled / total);
                remainders[i] = scaled % total;
                assigned += result[i];
            }

            for (int left = 100 - assigned; left > 0; left--)
            {
                int best = 0;
                for (int i = 1; i < count; i++)
                {
                    if (remainders[i] > remainders[best])
                    {
                        best = i;
                    }
                }

                result[best]++;
                remainders[best] = -1;
            }

            return result;
        }

        // ------------------------------------------------------------------ internals

        private void BeginQuestion()
        {
            Stage = QuestionStage.Hidden;
            QuestionLevel = CorrectAnswers + 1;
            _levelsPlayed[QuestionNumber - 1] = QuestionLevel;
            SelectedAnswer = null;
            RemovedChoice = null;
            AnswerLockedByComputer = false;
            ForcedToAnswer = false;
            PassedBy = null;
            LifelinesClosed = false;
            AudienceUsedThisQuestion = false;
            DoubleDipUsedThisQuestion = false;
            Outcome = QuestionOutcome.None;
            NewPlayerThisQuestion = false;
            _audienceVotes = null;
            _audiencePercentages = null;
            _resumeSeconds = TimeLimitSeconds;
            Clock.Set(TimeLimitSeconds);
        }

        private void PauseForTeamLifeline(Lifeline lifeline)
        {
            // The mark is taken from the time the screens show (tenths of a second, rounded up), not from
            // the raw time: a clock that reads 30.0 restarts at 45 just as one that reads 30.1 does.
            Clock.Stop();
            TimeSpan shown = TimeSpan.FromMilliseconds(Clock.RemainingTenths * 100.0);
            _usedTeamLifelines.Add(lifeline);
            _resumeSeconds = RoundUpToClockMark(shown, TimeLimitSeconds);
            Clock.Set(_resumeSeconds);
        }

        private void Finish(QuestionOutcome outcome)
        {
            Clock.Stop();
            Outcome = outcome;
            _outcomes[QuestionNumber - 1] = outcome;
            if (outcome == QuestionOutcome.Correct)
            {
                CorrectAnswers++;
            }
            else
            {
                Contestant player = HotSeat;
                player.IsEliminated = true;
                player.EliminatedOnQuestion = QuestionNumber;
                Eliminations++;
            }

            Stage = QuestionStage.Revealed;
        }

        /// <summary>
        /// The prize a game pays when it ends this way on the current question: the amount Question 15 was
        /// played for when it is answered correctly, ¥1,000 when it is missed, and for the last player out
        /// ¥1,000 once the safe haven was reached, otherwise nothing.
        /// </summary>
        private int PrizeFor(GameEndReason reason)
        {
            switch (reason)
            {
                case GameEndReason.FinalQuestionCorrect:
                    return QuestionValue;
                case GameEndReason.FinalQuestionMissed:
                    return MoneyTree.SafeHavenPrize;
                default:
                    return SafeHavenReached ? MoneyTree.SafeHavenPrize : 0;
            }
        }

        private void End(GameEndReason reason, int prize, Contestant player)
        {
            Clock.Stop();
            Result = new GameResult(reason, prize, player);
            Stage = QuestionStage.GameOver;
        }

        private static int CryptographicIndex(int count)
        {
            if (count <= 1)
            {
                return 0;
            }

            // Rejection sampling keeps every index exactly equally likely.
            uint range = (uint)count;
            uint limit = uint.MaxValue - (uint.MaxValue % range);
            var buffer = new byte[4];
            using (RandomNumberGenerator generator = RandomNumberGenerator.Create())
            {
                uint value;
                do
                {
                    generator.GetBytes(buffer);
                    value = BitConverter.ToUInt32(buffer, 0);
                }
                while (value >= limit);

                return (int)(value % range);
            }
        }
    }
}
