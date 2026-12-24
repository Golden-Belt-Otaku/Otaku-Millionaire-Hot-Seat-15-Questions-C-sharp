using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Show
{
    /// <summary>The part of the show the host is in.</summary>
    public enum ShowPhase
    {
        /// <summary>Opening theme and contestant introductions; the Player Screen shows the logo.</summary>
        Opening,

        /// <summary>The money tree screen shown before each level.</summary>
        LevelIntro,

        /// <summary>A question is being played.</summary>
        Question,

        /// <summary>The game is over and the prize is shown.</summary>
        Winnings
    }

    /// <summary>The host-only marker that tells whether the locked answer is right.</summary>
    public enum AnswerMark
    {
        /// <summary>No marker.</summary>
        None,

        /// <summary>"C": the locked answer is correct.</summary>
        Correct,

        /// <summary>"I": the locked answer is wrong, or time ran out.</summary>
        Incorrect
    }

    /// <summary>One of the four choices on the host's screen.</summary>
    public sealed class HostChoiceView
    {
        /// <summary>The choice text.</summary>
        public string Text = string.Empty;

        /// <summary>False while the choice is hidden.</summary>
        public bool Visible;

        /// <summary>True when clicking the choice locks it in as the final answer.</summary>
        public bool Enabled;

        /// <summary>How the choice is coloured. Green can appear here before the players see it: the host
        /// is shown the right answer as soon as a wrong one is locked in.</summary>
        public ChoiceState State;
    }

    /// <summary>One lifeline icon on the host's screen.</summary>
    public sealed class HostLifelineView
    {
        /// <summary>Which lifeline this is.</summary>
        public Lifeline Lifeline;

        /// <summary>False when the lifeline is spent, not yet given out, or ruled out on this question.</summary>
        public bool Visible;

        /// <summary>True when clicking the icon does something right now.</summary>
        public bool Enabled;

        /// <summary>What a click will do, or an empty string.</summary>
        public string Hint = string.Empty;
    }

    /// <summary>
    /// Everything the host's screen shows at one moment, apart from the money tree and the lifeline icons of
    /// the money tree screen, which are the same as on the Player Screen (<see cref="PlayerView"/>).
    /// </summary>
    public sealed class HostView
    {
        /// <summary>The part of the show, which decides the page to display.</summary>
        public ShowPhase Phase;

        /// <summary>Window title, for example "Question 07" or "Level 2 Money Tree".</summary>
        public string Title = string.Empty;

        // ------------------------------------------------------------ the main button

        /// <summary>Caption of the main button, for example "Show Question".</summary>
        public string StepCaption = string.Empty;

        /// <summary>False while the main button cannot be used.</summary>
        public bool StepEnabled;

        /// <summary>One or two sentences telling the host what happens next or what the game waits for.</summary>
        public string Hint = string.Empty;

        /// <summary>True when the main button asks for the audience vote instead of advancing the show: the
        /// screen then opens the vote entry and passes the numbers to
        /// <see cref="ShowController.SubmitAudienceVotes"/>.</summary>
        public bool NeedsAudienceVotes;

        /// <summary>
        /// Money tree screens only: which of the three button places of the original screens the main button
        /// takes. 0 = the first button (show the money tree and the topics), 1 = the middle button (lifelines,
        /// Second Chance), 2 = the last button (start the game or the level).
        /// </summary>
        public int StepSlot;

        // ------------------------------------------------------------ opening (Phase == Opening)

        /// <summary>0 before the opening theme, 1 while it plays, 2 during the contestant introductions,
        /// 3 after the first player is called in.</summary>
        public int OpeningStep;

        // ------------------------------------------------------------ money tree screen (Phase == LevelIntro)

        /// <summary>Level about to be played, 1 to 4.</summary>
        public int Level;

        /// <summary>True when the general rules text of Level 1 is shown.</summary>
        public bool DetailVisible;

        /// <summary>The general rules text of Level 1.</summary>
        public string Detail = string.Empty;

        /// <summary>True when the level's own rules are shown.</summary>
        public bool RulesVisible;

        /// <summary>"Level 1:" to "Level 4:".</summary>
        public string LevelLabel = string.Empty;

        /// <summary>The level's rules, three lines.</summary>
        public string LevelRules = string.Empty;

        /// <summary>True when the Second Chance button is offered (Level 4 only).</summary>
        public bool SecondChanceVisible;

        /// <summary>Caption of the Second Chance button.</summary>
        public string SecondChanceCaption = string.Empty;

        /// <summary>What Question 15 is played for if the Second Chance is taken. Empty unless it is offered.</summary>
        public string SecondChancePrize = string.Empty;

        /// <summary>What Question 15 is played for without the Second Chance. Empty unless it is offered.</summary>
        public string SecondChanceNormalPrize = string.Empty;

        /// <summary>True once the Second Chance has been taken.</summary>
        public bool SecondChanceTaken;

        // ------------------------------------------------------------ question (Phase == Question)

        /// <summary>Number of the question, 1 to 15.</summary>
        public int QuestionNumber;

        /// <summary>What the question is worth.</summary>
        public string QuestionValue = string.Empty;

        /// <summary>True once the value has been won (drawn green).</summary>
        public bool QuestionValueWon;

        /// <summary>The most that can still be won.</summary>
        public string TopPrize = string.Empty;

        /// <summary>What is lost if the Hot Seat player misses.</summary>
        public string AmountAtRisk = string.Empty;

        /// <summary>Questions left, counting the current one until its answer is revealed.</summary>
        public string QuestionsRemaining = string.Empty;

        /// <summary>Correct answers still needed for the ¥1,000 safe haven.</summary>
        public string SafeHavenRemaining = string.Empty;

        /// <summary>False once the safe haven has been reached.</summary>
        public bool SafeHavenVisible;

        /// <summary>Players still in the game.</summary>
        public string PlayersRemaining = string.Empty;

        /// <summary>Name of the player in the Hot Seat.</summary>
        public string HotSeat = string.Empty;

        /// <summary>The players waiting in line, in order, for example "Player 2, Player 3".</summary>
        public string Waiting = string.Empty;

        /// <summary>The players who are out, for example "Player 1 (Question 2)".</summary>
        public string Out = string.Empty;

        /// <summary>The host-only marker for the locked answer.</summary>
        public AnswerMark Mark;

        /// <summary>Topic of the question.</summary>
        public string Topic = string.Empty;

        /// <summary>False until the question text is shown.</summary>
        public bool QuestionVisible;

        /// <summary>The three lines of the question.</summary>
        public string[] QuestionLines = new string[0];

        /// <summary>The four choices, A to D.</summary>
        public HostChoiceView[] Choices = new HostChoiceView[0];

        /// <summary>The clock as text, for example "14.9".</summary>
        public string Clock = string.Empty;

        /// <summary>Colour of the clock.</summary>
        public ClockColor ClockColor;

        /// <summary>The five lifelines in the order Pass, Ask a Friend, Trust the Computer, Double Dip,
        /// Ask the Audience.</summary>
        public HostLifelineView[] Lifelines = new HostLifelineView[0];

        /// <summary>True once the audience vote has been entered.</summary>
        public bool PollEntered;

        /// <summary>True while the audience result is on the Player Screen.</summary>
        public bool PollVisible;

        /// <summary>Hands counted for A to D.</summary>
        public int[] PollVotes = new int[0];

        /// <summary>True while the entered votes can still be corrected with
        /// <see cref="ShowController.SubmitAudienceVotes"/> (until the clock is restarted).</summary>
        public bool PollCanBeCorrected;

        /// <summary>Audience result for A to D in percent.</summary>
        public int[] PollPercentages = new int[0];

        // ------------------------------------------------------------ end of the game (Phase == Winnings)

        /// <summary>The amount won, for example "¥1,000".</summary>
        public string AmountWon = string.Empty;

        /// <summary>Who won it and why the game ended, in one sentence.</summary>
        public string Result = string.Empty;
    }
}
