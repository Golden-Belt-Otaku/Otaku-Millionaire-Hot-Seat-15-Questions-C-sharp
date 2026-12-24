namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>One of the six contestants in the line.</summary>
    public sealed class Contestant
    {
        internal Contestant(int seat, string name)
        {
            Seat = seat;
            Name = CleanName(seat, name);
            HasPass = true;
        }

        /// <summary>A name as the game keeps it: trimmed, and "Player 1" to "Player 6" when none was given.</summary>
        internal static string CleanName(int seat, string name)
        {
            return string.IsNullOrWhiteSpace(name) ? "Player " + seat : name.Trim();
        }

        /// <summary>Starting position in the line, 1 to 6. The player in seat 1 takes the Hot Seat first.</summary>
        public int Seat { get; }

        /// <summary>Name shown to the host. It only changes when a saved game is put back.</summary>
        public string Name { get; internal set; }

        /// <summary>True until this contestant has used their one Pass.</summary>
        public bool HasPass { get; internal set; }

        /// <summary>True once this contestant has been knocked out of the game.</summary>
        public bool IsEliminated { get; internal set; }

        /// <summary>The question on which this contestant was knocked out, or 0 while still in the game.</summary>
        public int EliminatedOnQuestion { get; internal set; }

        public override string ToString()
        {
            return Name;
        }
    }

    /// <summary>The five lifelines of the game.</summary>
    public enum Lifeline
    {
        /// <summary>Each player's own lifeline (Questions 1 to 10): hand the question to the next player.</summary>
        Pass,

        /// <summary>Team lifeline (Questions 6 to 15): talk it over with the in-studio companion.</summary>
        AskAFriend,

        /// <summary>Team lifeline (Questions 6 to 14): the computer locks in an answer for the player.</summary>
        TrustTheComputer,

        /// <summary>Team lifeline (Questions 6 to 15): two attempts at the question.</summary>
        DoubleDip,

        /// <summary>Team lifeline (Questions 11 to 15): the audience votes by show of hands.</summary>
        AskTheAudience
    }

    /// <summary>Where the current question stands.</summary>
    public enum QuestionStage
    {
        /// <summary>The question is loaded but nothing has been shown to the players yet.</summary>
        Hidden,

        /// <summary>The question text is on screen; the choices are not.</summary>
        QuestionShown,

        /// <summary>The choices are on screen and the clock is counting down.</summary>
        ClockRunning,

        /// <summary>Pass was used: the next player is taking the Hot Seat and the clock has been reset.</summary>
        PassHandover,

        /// <summary>Ask a Friend was called: the clock is stopped until the host restarts it.</summary>
        AskAFriendPaused,

        /// <summary>Double Dip was called: the clock is stopped and the first final answer is awaited.</summary>
        DoubleDipFirstGuess,

        /// <summary>Double Dip: the first final answer is locked in and awaits its reveal.</summary>
        DoubleDipFirstLocked,

        /// <summary>Double Dip: the first answer was wrong and removed; the clock waits to be restarted.</summary>
        DoubleDipSecondChance,

        /// <summary>Ask the Audience was called: the clock is stopped while the audience votes.</summary>
        AudienceVoting,

        /// <summary>Ask the Audience: the result is on screen; the clock waits to be restarted.</summary>
        AudienceResults,

        /// <summary>A final answer is locked in and awaits its reveal.</summary>
        AnswerLocked,

        /// <summary>Time ran out while the player still held a usable Pass, which must now be used.</summary>
        TimeUpPassRequired,

        /// <summary>Time ran out and the player could not pass; the reveal will knock them out.</summary>
        TimeUp,

        /// <summary>The correct answer has been revealed and the result applied.</summary>
        Revealed,

        /// <summary>The game has ended.</summary>
        GameOver
    }

    /// <summary>How the current question was resolved.</summary>
    public enum QuestionOutcome
    {
        None,
        Correct,
        Incorrect,
        TimedOut
    }

    /// <summary>Why the game ended.</summary>
    public enum GameEndReason
    {
        None,

        /// <summary>Question 15 was answered correctly: the top prize in play was won.</summary>
        FinalQuestionCorrect,

        /// <summary>Question 15 was missed: the player leaves with ¥1,000.</summary>
        FinalQuestionMissed,

        /// <summary>The last remaining player was knocked out before Question 15.</summary>
        LastPlayerEliminated
    }

    /// <summary>The final result of a game.</summary>
    public sealed class GameResult
    {
        internal GameResult(GameEndReason reason, int prize, Contestant player)
        {
            Reason = reason;
            Prize = prize;
            Player = player;
        }

        /// <summary>Why the game ended.</summary>
        public GameEndReason Reason { get; }

        /// <summary>Total prize won, in yen.</summary>
        public int Prize { get; }

        /// <summary>The player who was in the Hot Seat when the game ended (the one the prize, if any, goes to).</summary>
        public Contestant Player { get; }
    }
}
