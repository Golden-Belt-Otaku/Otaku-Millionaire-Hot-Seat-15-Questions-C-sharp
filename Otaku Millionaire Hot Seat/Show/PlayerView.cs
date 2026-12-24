namespace Otaku_Millionaire_Hot_Seat.Show
{
    /// <summary>What the Player Screen shows as a whole.</summary>
    public enum PlayerScene
    {
        /// <summary>The large show logo.</summary>
        Logo,

        /// <summary>The money tree or the topic list, with the lifeline icons.</summary>
        MoneyTree,

        /// <summary>A question: value, topic, clock, question text, choices and lifeline icons.</summary>
        Question,

        /// <summary>The end of the game: logo, "Total Prize Won" and the amount.</summary>
        Winnings
    }

    /// <summary>How an amount on the money tree is coloured.</summary>
    public enum RungColor
    {
        /// <summary>Default colours.</summary>
        Plain,

        /// <summary>Green with white text: an amount that has been won (also used by the tree animation).</summary>
        Won,

        /// <summary>Yellow with black text: amounts where the Level 2 lifelines can be used.</summary>
        Yellow,

        /// <summary>Orange with black text: amounts where Ask the Audience can be used; also the flash of the
        /// tree animation.</summary>
        Orange,

        /// <summary>Gold with black text: the top of the tree in the lifeline presentation.</summary>
        Gold,

        /// <summary>Gold with white text: the top prize that is left after players were knocked out.</summary>
        TopPrize
    }

    /// <summary>How a topic in the topic list is coloured.</summary>
    public enum TopicColor
    {
        /// <summary>Default colours: the question has not been played.</summary>
        Plain,

        /// <summary>Green with white text: the question was answered correctly.</summary>
        Correct,

        /// <summary>Red with white text: the question was missed.</summary>
        Wrong
    }

    /// <summary>The colour of the clock.</summary>
    public enum ClockColor
    {
        /// <summary>Default colours: 15 seconds or more.</summary>
        Normal,

        /// <summary>Yellow background: under 15 seconds.</summary>
        Yellow,

        /// <summary>Orange background: under 10 seconds.</summary>
        Orange,

        /// <summary>Red background with white text: under 5 seconds.</summary>
        Red
    }

    /// <summary>How one of the four choices is drawn.</summary>
    public enum ChoiceState
    {
        /// <summary>Default colours.</summary>
        Normal,

        /// <summary>Orange background: locked in as the final answer.</summary>
        Locked,

        /// <summary>Green background with white text: the correct answer.</summary>
        Correct
    }

    /// <summary>One row of the money tree. The same row shows the topic of the question with that number
    /// when the topic list is displayed instead of the amounts.</summary>
    public sealed class RungView
    {
        /// <summary>Row number, 1 (bottom) to 15 (top).</summary>
        public int Level;

        /// <summary>The amount, for example "¥1,000,000".</summary>
        public string Amount = string.Empty;

        /// <summary>False when the amount has been removed from the tree.</summary>
        public bool AmountVisible = true;

        /// <summary>True for the amounts drawn in bold (¥1,000 and the top amount).</summary>
        public bool Bold;

        /// <summary>Colour of the amount.</summary>
        public RungColor Color;

        /// <summary>Topic of the question with this number.</summary>
        public string Topic = string.Empty;

        /// <summary>Colour of the topic.</summary>
        public TopicColor TopicColor;
    }

    /// <summary>One of the four choices as the players see it.</summary>
    public sealed class ChoiceView
    {
        /// <summary>The choice text.</summary>
        public string Text = string.Empty;

        /// <summary>False while the choice is hidden.</summary>
        public bool Visible;

        /// <summary>How the choice is coloured.</summary>
        public ChoiceState State;
    }

    /// <summary>
    /// Everything the Player Screen shows at one moment. It is a plain snapshot: the screen draws exactly
    /// this and decides nothing itself.
    /// </summary>
    public sealed class PlayerView
    {
        /// <summary>Which picture the screen shows.</summary>
        public PlayerScene Scene;

        // ------------------------------------------------------------ money tree (Scene == MoneyTree)

        /// <summary>False while neither the amounts nor the topics are on screen.</summary>
        public bool TreeVisible;

        /// <summary>True when the topic list is shown in place of the amounts.</summary>
        public bool TopicsVisible;

        /// <summary>The fifteen rows; index 0 is row 1 (¥100, topic of Question 1).</summary>
        public RungView[] Rungs = new RungView[0];

        // ------------------------------------------------------------ lifeline icons (MoneyTree and Question)

        /// <summary>Pass icon. It shares its place with the Ask the Audience icon.</summary>
        public bool PassIcon;

        /// <summary>Ask the Audience icon.</summary>
        public bool AskTheAudienceIcon;

        /// <summary>Ask a Friend icon.</summary>
        public bool AskAFriendIcon;

        /// <summary>Trust the Computer icon.</summary>
        public bool TrustTheComputerIcon;

        /// <summary>Double Dip icon.</summary>
        public bool DoubleDipIcon;

        // ------------------------------------------------------------ question (Scene == Question)

        /// <summary>What the question is worth, for example "¥500".</summary>
        public string QuestionValue = string.Empty;

        /// <summary>Topic of the question.</summary>
        public string Topic = string.Empty;

        /// <summary>The clock as text, for example "14.9".</summary>
        public string Clock = string.Empty;

        /// <summary>Colour of the clock.</summary>
        public ClockColor ClockColor;

        /// <summary>False until the question text is shown.</summary>
        public bool QuestionVisible;

        /// <summary>The three lines of the question.</summary>
        public string[] QuestionLines = new string[0];

        /// <summary>The four choices, A to D.</summary>
        public ChoiceView[] Choices = new ChoiceView[0];

        /// <summary>True while the Ask the Audience result is on screen.</summary>
        public bool PollVisible;

        /// <summary>Audience result for A to D in percent.</summary>
        public int[] PollPercentages = new int[0];

        // ------------------------------------------------------------ end of the game (Scene == Winnings)

        /// <summary>Caption above the amount: "Total Prize Won".</summary>
        public string PrizeCaption = string.Empty;

        /// <summary>The amount won, for example "¥1,000".</summary>
        public string AmountWon = string.Empty;
    }
}
