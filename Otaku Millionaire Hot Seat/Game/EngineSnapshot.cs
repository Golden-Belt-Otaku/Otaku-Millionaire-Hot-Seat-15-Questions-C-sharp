using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Otaku_Millionaire_Hot_Seat.Game
{
    /// <summary>
    /// Everything a <see cref="GameEngine"/> holds beyond the questions themselves, as plain values. Only the
    /// engine and <see cref="EngineSnapshot"/> use it; contestants are referred to by seat number (1 to 6).
    /// </summary>
    internal sealed class EngineState
    {
        public int QuestionCount;
        public int QuestionNumber;
        public QuestionStage Stage;
        public int CorrectAnswers;
        public int Eliminations;
        public int QuestionLevel;
        public bool NewPlayerThisQuestion;
        public QuestionOutcome Outcome;
        public AnswerChoice? SelectedAnswer;
        public AnswerChoice? RemovedChoice;
        public bool AnswerLockedByComputer;
        public bool ForcedToAnswer;

        /// <summary>Seat of the player who passed the current question, or 0.</summary>
        public int PassedBySeat;
        public bool LifelinesClosed;
        public bool AudienceUsedThisQuestion;
        public bool DoubleDipUsedThisQuestion;

        /// <summary>The team lifelines already spent, in the order of the <see cref="Lifeline"/> list.</summary>
        public Lifeline[] UsedTeamLifelines;

        /// <summary>Hands raised for A to D, or null before they are entered.</summary>
        public int[] AudienceVotes;
        public bool SecondChanceTaken;

        /// <summary>The amount settled when the Second Chance was taken, or 0.</summary>
        public int SecondChanceValue;
        public int ResumeSeconds;

        /// <summary>Time left on the clock, in ticks of 100 nanoseconds.</summary>
        public long ClockTicks;
        public bool ClockRunning;
        public QuestionOutcome[] Outcomes;
        public int[] LevelsPlayed;

        /// <summary>Seats of the players in the line, the Hot Seat first.</summary>
        public int[] LineSeats;
        public string[] Names;
        public bool[] HasPass;

        /// <summary>For each seat, the question that knocked the player out, or 0 while still in the game.</summary>
        public int[] EliminatedOn;
        public GameEndReason ResultReason;
        public int ResultPrize;

        /// <summary>Seat of the player the result belongs to, or 0 while the game is not over.</summary>
        public int ResultPlayerSeat;

        public EngineState Clone()
        {
            var copy = (EngineState)MemberwiseClone();
            copy.UsedTeamLifelines = (Lifeline[])UsedTeamLifelines.Clone();
            copy.AudienceVotes = AudienceVotes == null ? null : (int[])AudienceVotes.Clone();
            copy.Outcomes = (QuestionOutcome[])Outcomes.Clone();
            copy.LevelsPlayed = (int[])LevelsPlayed.Clone();
            copy.LineSeats = (int[])LineSeats.Clone();
            copy.Names = (string[])Names.Clone();
            copy.HasPass = (bool[])HasPass.Clone();
            copy.EliminatedOn = (int[])EliminatedOn.Clone();
            return copy;
        }
    }

    /// <summary>
    /// The complete state of a game at one moment, taken with <see cref="GameEngine.Capture"/> and put back
    /// with <see cref="GameEngine.Restore"/>. It never changes once made. It does not hold the questions,
    /// only how many there were.
    /// <para>
    /// <see cref="ToText"/> writes it as plain lines of "key=value" and <see cref="TryParse"/> reads them
    /// back. A text that is damaged, cut short or describes a game that cannot happen is refused; it never
    /// makes the program fail.
    /// </para>
    /// </summary>
    public sealed class EngineSnapshot : IEquatable<EngineSnapshot>
    {
        /// <summary>Version of the text written by <see cref="ToText"/>.</summary>
        public const int FormatVersion = 1;

        /// <summary>The first line of the text, without the version number.</summary>
        public const string HeaderName = "OMHS-GAME-STATE";

        private const string EndLine = "end";
        private const string Nothing = "-";
        private const string Yes = "yes";
        private const string No = "no";
        private const int MaximumTextLength = 200000;
        private const int MaximumNameLength = 1000;

        private readonly EngineState _state;
        private string _text;

        /// <summary>Keeps its own copy of the values, so later changes to the engine cannot reach it.</summary>
        internal EngineSnapshot(EngineState state)
        {
            _state = state.Clone();
        }

        /// <summary>The values held. For the engine to read; it must not change them.</summary>
        internal EngineState State
        {
            get { return _state; }
        }

        /// <summary>Number of questions in the game this was taken from.</summary>
        public int QuestionCount
        {
            get { return _state.QuestionCount; }
        }

        /// <summary>Number of the question that was current, 1 to 15.</summary>
        public int QuestionNumber
        {
            get { return _state.QuestionNumber; }
        }

        /// <summary>Where that question stood.</summary>
        public QuestionStage Stage
        {
            get { return _state.Stage; }
        }

        /// <summary>True when the game had already ended.</summary>
        public bool IsGameOver
        {
            get { return _state.Stage == QuestionStage.GameOver; }
        }

        /// <summary>The six contestant names in their starting order.</summary>
        public IReadOnlyList<string> ContestantNames
        {
            get { return new ReadOnlyCollection<string>((string[])_state.Names.Clone()); }
        }

        /// <summary>Time that was left on the clock.</summary>
        public TimeSpan ClockRemaining
        {
            get { return TimeSpan.FromTicks(_state.ClockTicks); }
        }

        /// <summary>True when the clock was counting down at that moment. A restored clock is always stopped.</summary>
        public bool ClockWasRunning
        {
            get { return _state.ClockRunning; }
        }

        /// <summary>True when both hold exactly the same game state.</summary>
        public bool Equals(EngineSnapshot other)
        {
            return other != null && string.Equals(ToText(), other.ToText(), StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as EngineSnapshot);
        }

        public override int GetHashCode()
        {
            return StringComparer.Ordinal.GetHashCode(ToText());
        }

        // ------------------------------------------------------------------ writing

        /// <summary>
        /// The state as plain text: a first line with the version, then one "key=value" line for each value,
        /// then a last line "end" that shows the text is complete. Numbers are written the same way on every
        /// computer. Names are written so that a line break, a '=' or a '\' in them cannot break a line.
        /// </summary>
        public string ToText()
        {
            if (_text != null)
            {
                return _text;
            }

            EngineState s = _state;
            var text = new StringBuilder();
            text.Append(HeaderName).Append(' ').Append(Number(FormatVersion)).Append("\r\n");
            Line(text, "questions", Number(s.QuestionCount));
            Line(text, "questionNumber", Number(s.QuestionNumber));
            Line(text, "stage", s.Stage.ToString());
            Line(text, "correctAnswers", Number(s.CorrectAnswers));
            Line(text, "eliminations", Number(s.Eliminations));
            Line(text, "questionLevel", Number(s.QuestionLevel));
            Line(text, "newPlayerThisQuestion", Flag(s.NewPlayerThisQuestion));
            Line(text, "outcome", s.Outcome.ToString());
            Line(text, "selectedAnswer", Choice(s.SelectedAnswer));
            Line(text, "removedChoice", Choice(s.RemovedChoice));
            Line(text, "answerLockedByComputer", Flag(s.AnswerLockedByComputer));
            Line(text, "forcedToAnswer", Flag(s.ForcedToAnswer));
            Line(text, "passedBy", Number(s.PassedBySeat));
            Line(text, "lifelinesClosed", Flag(s.LifelinesClosed));
            Line(text, "audienceUsedThisQuestion", Flag(s.AudienceUsedThisQuestion));
            Line(text, "doubleDipUsedThisQuestion", Flag(s.DoubleDipUsedThisQuestion));
            Line(text, "usedTeamLifelines", string.Join(",", s.UsedTeamLifelines.Select(l => l.ToString())));
            Line(text, "audienceVotes", s.AudienceVotes == null ? Nothing : string.Join(",", s.AudienceVotes.Select(Number)));
            Line(text, "secondChanceTaken", Flag(s.SecondChanceTaken));
            Line(text, "secondChanceValue", Number(s.SecondChanceValue));
            Line(text, "resumeSeconds", Number(s.ResumeSeconds));
            Line(text, "clockTicks", s.ClockTicks.ToString(CultureInfo.InvariantCulture));
            Line(text, "clockRunning", Flag(s.ClockRunning));
            Line(text, "outcomes", string.Join(",", s.Outcomes.Select(o => o.ToString())));
            Line(text, "levelsPlayed", string.Join(",", s.LevelsPlayed.Select(Number)));
            Line(text, "line", string.Join(",", s.LineSeats.Select(Number)));
            for (int i = 0; i < s.Names.Length; i++)
            {
                string player = "player" + Number(i + 1);
                Line(text, player + ".name", Escape(s.Names[i]));
                Line(text, player + ".hasPass", Flag(s.HasPass[i]));
                Line(text, player + ".outOnQuestion", Number(s.EliminatedOn[i]));
            }

            Line(text, "resultReason", s.ResultReason.ToString());
            Line(text, "resultPrize", Number(s.ResultPrize));
            Line(text, "resultPlayer", Number(s.ResultPlayerSeat));
            text.Append(EndLine).Append("\r\n");
            _text = text.ToString();
            return _text;
        }

        public override string ToString()
        {
            return ToText();
        }

        private static void Line(StringBuilder text, string key, string value)
        {
            text.Append(key).Append('=').Append(value).Append("\r\n");
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static string Flag(bool value)
        {
            return value ? Yes : No;
        }

        private static string Choice(AnswerChoice? choice)
        {
            return choice.HasValue ? choice.Value.ToString() : Nothing;
        }

        /// <summary>Free text on one line: '\' becomes "\\", and '=' and every character that could end or
        /// hide a line become "\u" and four hexadecimal digits.</summary>
        private static string Escape(string value)
        {
            var text = new StringBuilder();
            foreach (char c in value ?? string.Empty)
            {
                if (c == '\\')
                {
                    text.Append("\\\\");
                }
                else if (NeedsEscape(c))
                {
                    text.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
                }
                else
                {
                    text.Append(c);
                }
            }

            return text.ToString();
        }

        private static bool NeedsEscape(char c)
        {
            return c < ' ' || c == '=' || c == '\u007F' || c == '\u0085' || c == '\u2028' || c == '\u2029' || c == '\uFEFF';
        }

        private static bool TryUnescape(string value, out string result)
        {
            result = null;
            var text = new StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c != '\\')
                {
                    if (NeedsEscape(c))
                    {
                        return false;
                    }

                    text.Append(c);
                    continue;
                }

                if (i + 1 >= value.Length)
                {
                    return false;
                }

                char kind = value[i + 1];
                if (kind == '\\')
                {
                    text.Append('\\');
                    i++;
                }
                else if (kind == 'u' && i + 5 < value.Length)
                {
                    int code = 0;
                    for (int k = i + 2; k <= i + 5; k++)
                    {
                        int digit = HexDigit(value[k]);
                        if (digit < 0)
                        {
                            return false;
                        }

                        code = (code * 16) + digit;
                    }

                    text.Append((char)code);
                    i += 5;
                }
                else
                {
                    return false;
                }
            }

            result = text.ToString();
            return true;
        }

        private static int HexDigit(char c)
        {
            if (c >= '0' && c <= '9')
            {
                return c - '0';
            }

            if (c >= 'A' && c <= 'F')
            {
                return c - 'A' + 10;
            }

            return c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1;
        }

        // ------------------------------------------------------------------ reading

        /// <summary>
        /// Reads a text written by <see cref="ToText"/>. Returns false (and no snapshot) when the text is
        /// missing, damaged, cut short, of another version, or describes a state a game cannot be in. It
        /// never throws.
        /// </summary>
        public static bool TryParse(string text, out EngineSnapshot snapshot)
        {
            snapshot = null;
            try
            {
                EngineState state = Read(text);
                if (state == null || !IsPossible(state))
                {
                    return false;
                }

                snapshot = new EngineSnapshot(state);
                return true;
            }
            catch (Exception)
            {
                // Whatever is wrong with the text, it is refused; it must never stop the program.
                snapshot = null;
                return false;
            }
        }

        /// <summary>Turns the text into values, or returns null when it is not written the way
        /// <see cref="ToText"/> writes it. Whether the values make a possible game is checked afterwards.</summary>
        private static EngineState Read(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > MaximumTextLength)
            {
                return null;
            }

            if (text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }

            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].EndsWith("\r", StringComparison.Ordinal))
                {
                    lines[i] = lines[i].Substring(0, lines[i].Length - 1);
                }
            }

            int count = lines.Length;
            while (count > 0 && lines[count - 1].Length == 0)
            {
                count--;
            }

            if (count < 3
                || !string.Equals(lines[0], HeaderName + " " + Number(FormatVersion), StringComparison.Ordinal)
                || !string.Equals(lines[count - 1], EndLine, StringComparison.Ordinal))
            {
                return null;
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 1; i < count - 1; i++)
            {
                int split = lines[i].IndexOf('=');
                if (split <= 0)
                {
                    return null;
                }

                string key = lines[i].Substring(0, split);
                if (values.ContainsKey(key))
                {
                    return null;
                }

                values.Add(key, lines[i].Substring(split + 1));
            }

            var fields = new Fields(values);
            var s = new EngineState();
            s.QuestionCount = fields.Number("questions");
            s.QuestionNumber = fields.Number("questionNumber");
            s.Stage = fields.Named<QuestionStage>("stage");
            s.CorrectAnswers = fields.Number("correctAnswers");
            s.Eliminations = fields.Number("eliminations");
            s.QuestionLevel = fields.Number("questionLevel");
            s.NewPlayerThisQuestion = fields.Flag("newPlayerThisQuestion");
            s.Outcome = fields.Named<QuestionOutcome>("outcome");
            s.SelectedAnswer = fields.Choice("selectedAnswer");
            s.RemovedChoice = fields.Choice("removedChoice");
            s.AnswerLockedByComputer = fields.Flag("answerLockedByComputer");
            s.ForcedToAnswer = fields.Flag("forcedToAnswer");
            s.PassedBySeat = fields.Number("passedBy");
            s.LifelinesClosed = fields.Flag("lifelinesClosed");
            s.AudienceUsedThisQuestion = fields.Flag("audienceUsedThisQuestion");
            s.DoubleDipUsedThisQuestion = fields.Flag("doubleDipUsedThisQuestion");
            s.UsedTeamLifelines = fields.NamedList<Lifeline>("usedTeamLifelines");
            s.AudienceVotes = fields.OptionalNumbers("audienceVotes");
            s.SecondChanceTaken = fields.Flag("secondChanceTaken");
            s.SecondChanceValue = fields.Number("secondChanceValue");
            s.ResumeSeconds = fields.Number("resumeSeconds");
            s.ClockTicks = fields.LongNumber("clockTicks");
            s.ClockRunning = fields.Flag("clockRunning");
            s.Outcomes = fields.NamedList<QuestionOutcome>("outcomes");
            s.LevelsPlayed = fields.Numbers("levelsPlayed");
            s.LineSeats = fields.Numbers("line");

            int players = GameEngine.ContestantCount;
            s.Names = new string[players];
            s.HasPass = new bool[players];
            s.EliminatedOn = new int[players];
            for (int i = 0; i < players; i++)
            {
                string player = "player" + Number(i + 1);
                s.Names[i] = fields.FreeText(player + ".name");
                s.HasPass[i] = fields.Flag(player + ".hasPass");
                s.EliminatedOn[i] = fields.Number(player + ".outOnQuestion");
            }

            s.ResultReason = fields.Named<GameEndReason>("resultReason");
            s.ResultPrize = fields.Number("resultPrize");
            s.ResultPlayerSeat = fields.Number("resultPlayer");

            // Every value must be there, readable, and nothing else besides.
            return fields.Bad || fields.Used != values.Count ? null : s;
        }

        /// <summary>Reads single values out of the lines and remembers whether anything was missing or unreadable.</summary>
        private sealed class Fields
        {
            private readonly Dictionary<string, string> _values;

            public Fields(Dictionary<string, string> values)
            {
                _values = values;
            }

            public bool Bad { get; private set; }

            public int Used { get; private set; }

            private string Raw(string key)
            {
                string value;
                if (!_values.TryGetValue(key, out value))
                {
                    Bad = true;
                    return null;
                }

                Used++;
                return value;
            }

            public int Number(string key)
            {
                return ToNumber(Raw(key));
            }

            public long LongNumber(string key)
            {
                string raw = Raw(key);
                long value;
                if (raw != null && IsDigits(raw)
                    && long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                {
                    return value;
                }

                Bad = true;
                return 0;
            }

            public bool Flag(string key)
            {
                string raw = Raw(key);
                if (string.Equals(raw, Yes, StringComparison.Ordinal))
                {
                    return true;
                }

                if (!string.Equals(raw, No, StringComparison.Ordinal))
                {
                    Bad = true;
                }

                return false;
            }

            public T Named<T>(string key)
                where T : struct
            {
                return ToNamed<T>(Raw(key));
            }

            public AnswerChoice? Choice(string key)
            {
                string raw = Raw(key);
                if (string.Equals(raw, Nothing, StringComparison.Ordinal))
                {
                    return null;
                }

                return ToNamed<AnswerChoice>(raw);
            }

            public int[] Numbers(string key)
            {
                string raw = Raw(key);
                if (raw == null)
                {
                    return new int[0];
                }

                return raw.Length == 0 ? new int[0] : raw.Split(',').Select(ToNumber).ToArray();
            }

            public int[] OptionalNumbers(string key)
            {
                string raw = Raw(key);
                if (raw == null || string.Equals(raw, Nothing, StringComparison.Ordinal))
                {
                    return null;
                }

                return raw.Length == 0 ? new int[0] : raw.Split(',').Select(ToNumber).ToArray();
            }

            public T[] NamedList<T>(string key)
                where T : struct
            {
                string raw = Raw(key);
                if (raw == null || raw.Length == 0)
                {
                    return new T[0];
                }

                return raw.Split(',').Select(ToNamed<T>).ToArray();
            }

            public string FreeText(string key)
            {
                string raw = Raw(key);
                string value;
                if (raw != null && TryUnescape(raw, out value))
                {
                    return value;
                }

                Bad = true;
                return string.Empty;
            }

            private int ToNumber(string raw)
            {
                int value;
                if (raw != null && IsDigits(raw)
                    && int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value))
                {
                    return value;
                }

                Bad = true;
                return 0;
            }

            /// <summary>An enumeration value by its exact name; numbers and other spellings are refused.</summary>
            private T ToNamed<T>(string raw)
                where T : struct
            {
                if (raw != null)
                {
                    foreach (T value in Enum.GetValues(typeof(T)))
                    {
                        if (string.Equals(value.ToString(), raw, StringComparison.Ordinal))
                        {
                            return value;
                        }
                    }
                }

                Bad = true;
                return default(T);
            }

            /// <summary>Plain digits 0 to 9 only: no sign, no spaces, no digits of other scripts.</summary>
            private static bool IsDigits(string raw)
            {
                if (raw.Length == 0 || raw.Length > 19)
                {
                    return false;
                }

                foreach (char c in raw)
                {
                    if (c < '0' || c > '9')
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        // ------------------------------------------------------------------ checking

        private static bool IsMiss(QuestionOutcome outcome)
        {
            return outcome == QuestionOutcome.Incorrect || outcome == QuestionOutcome.TimedOut;
        }

        /// <summary>
        /// True when the values describe a state the rules can actually produce: every count, seat and
        /// question number is in range and the values agree with each other (the line with who is out, the
        /// levels with the answers given, the lifelines with the question, the result with how it ended).
        /// The prize itself is checked by the engine in <see cref="GameEngine.Restore"/>, which is the only
        /// place that works out prizes.
        /// </summary>
        private static bool IsPossible(EngineState s)
        {
            int questions = GameEngine.QuestionCount;
            int players = GameEngine.ContestantCount;

            if (s.QuestionCount != questions
                || s.QuestionNumber < 1 || s.QuestionNumber > questions
                || !Enum.IsDefined(typeof(QuestionStage), s.Stage)
                || !Enum.IsDefined(typeof(QuestionOutcome), s.Outcome)
                || !Enum.IsDefined(typeof(GameEndReason), s.ResultReason)
                || s.Outcomes == null || s.Outcomes.Length != questions
                || s.LevelsPlayed == null || s.LevelsPlayed.Length != questions
                || s.Names == null || s.Names.Length != players
                || s.HasPass == null || s.HasPass.Length != players
                || s.EliminatedOn == null || s.EliminatedOn.Length != players
                || s.LineSeats == null || s.LineSeats.Length > players
                || s.UsedTeamLifelines == null)
            {
                return false;
            }

            int number = s.QuestionNumber;
            bool over = s.Stage == QuestionStage.GameOver;
            bool decided = over || s.Stage == QuestionStage.Revealed;

            // The questions so far: each one before the current is settled, none after it is, and each was
            // played for the level one above the correct answers given before it.
            int correct = 0;
            int misses = 0;
            int missesBeforeLast = 0;
            for (int q = 1; q <= questions; q++)
            {
                QuestionOutcome outcome = s.Outcomes[q - 1];
                if (!Enum.IsDefined(typeof(QuestionOutcome), outcome))
                {
                    return false;
                }

                bool settled = outcome != QuestionOutcome.None;
                if ((q < number && !settled) || (q > number && settled) || (q == number && settled != decided))
                {
                    return false;
                }

                if (s.LevelsPlayed[q - 1] != (q <= number ? correct + 1 : 0))
                {
                    return false;
                }

                if (outcome == QuestionOutcome.Correct)
                {
                    correct++;
                }
                else if (settled)
                {
                    misses++;
                    if (q < questions)
                    {
                        missesBeforeLast++;
                    }
                }
            }

            if (s.CorrectAnswers != correct
                || s.Eliminations != misses
                || misses > players
                || s.QuestionLevel != s.LevelsPlayed[number - 1]
                || s.Outcome != s.Outcomes[number - 1]
                || s.NewPlayerThisQuestion != (number > 1 && IsMiss(s.Outcomes[number - 2])))
            {
                return false;
            }

            bool missedNow = decided && IsMiss(s.Outcome);

            // The players: each knockout belongs to exactly one missed question.
            var knockoutQuestions = new HashSet<int>();
            int playersOut = 0;
            for (int i = 0; i < players; i++)
            {
                string name = s.Names[i];
                if (string.IsNullOrWhiteSpace(name) || name.Length > MaximumNameLength
                    || !string.Equals(name, name.Trim(), StringComparison.Ordinal))
                {
                    return false;
                }

                int on = s.EliminatedOn[i];
                if (on == 0)
                {
                    continue;
                }

                if (on < 1 || on > number || !IsMiss(s.Outcomes[on - 1]) || !knockoutQuestions.Add(on))
                {
                    return false;
                }

                playersOut++;
            }

            if (playersOut != misses)
            {
                return false;
            }

            // The line: everybody still in the game, once each. While a miss is on show the player who
            // missed is still in the Hot Seat; moving on takes them out of the line.
            bool missOnShow = s.Stage == QuestionStage.Revealed && missedNow;
            if (s.LineSeats.Length != players - misses + (missOnShow ? 1 : 0))
            {
                return false;
            }

            var seatsInLine = new HashSet<int>();
            for (int position = 0; position < s.LineSeats.Length; position++)
            {
                int seat = s.LineSeats[position];
                if (seat < 1 || seat > players || !seatsInLine.Add(seat))
                {
                    return false;
                }

                int on = s.EliminatedOn[seat - 1];
                if (on != 0 && !(missOnShow && position == 0 && on == number))
                {
                    return false;
                }
            }

            if (!over && s.LineSeats.Length == 0)
            {
                return false;
            }

            // The result.
            if (over)
            {
                GameEndReason expected;
                if (number == questions)
                {
                    expected = s.Outcome == QuestionOutcome.Correct
                        ? GameEndReason.FinalQuestionCorrect
                        : GameEndReason.FinalQuestionMissed;
                }
                else
                {
                    if (!missedNow || s.LineSeats.Length != 0)
                    {
                        return false;
                    }

                    expected = GameEndReason.LastPlayerEliminated;
                }

                if (s.ResultReason != expected || s.ResultPrize < 0
                    || s.ResultPlayerSeat < 1 || s.ResultPlayerSeat > players)
                {
                    return false;
                }

                if (missedNow)
                {
                    if (s.EliminatedOn[s.ResultPlayerSeat - 1] != number)
                    {
                        return false;
                    }
                }
                else if (s.LineSeats.Length == 0 || s.LineSeats[0] != s.ResultPlayerSeat)
                {
                    return false;
                }
            }
            else if (s.ResultReason != GameEndReason.None || s.ResultPrize != 0 || s.ResultPlayerSeat != 0)
            {
                return false;
            }

            // The team lifelines.
            var used = new HashSet<Lifeline>();
            foreach (Lifeline lifeline in s.UsedTeamLifelines)
            {
                if (!Enum.IsDefined(typeof(Lifeline), lifeline) || lifeline == Lifeline.Pass || !used.Add(lifeline))
                {
                    return false;
                }
            }

            if ((used.Count > 0 && number < GameEngine.TeamLifelinesFirstQuestion)
                || (used.Contains(Lifeline.AskTheAudience) && number < GameEngine.AskTheAudienceFirstQuestion))
            {
                return false;
            }

            // The answer on the board.
            if ((s.SelectedAnswer.HasValue && !Enum.IsDefined(typeof(AnswerChoice), s.SelectedAnswer.Value))
                || (s.RemovedChoice.HasValue && !Enum.IsDefined(typeof(AnswerChoice), s.RemovedChoice.Value)))
            {
                return false;
            }

            bool answerExpected;
            switch (s.Stage)
            {
                case QuestionStage.AnswerLocked:
                case QuestionStage.DoubleDipFirstLocked:
                    answerExpected = true;
                    break;
                case QuestionStage.Revealed:
                case QuestionStage.GameOver:
                    answerExpected = s.Outcome != QuestionOutcome.TimedOut;
                    break;
                default:
                    answerExpected = false;
                    break;
            }

            if (s.SelectedAnswer.HasValue != answerExpected)
            {
                return false;
            }

            // What happened on this question.
            bool doubleDipStage = s.Stage == QuestionStage.DoubleDipFirstGuess
                                  || s.Stage == QuestionStage.DoubleDipFirstLocked
                                  || s.Stage == QuestionStage.DoubleDipSecondChance;
            if (s.RemovedChoice.HasValue
                && (!s.DoubleDipUsedThisQuestion || s.RemovedChoice == s.SelectedAnswer))
            {
                return false;
            }

            if ((doubleDipStage && !s.DoubleDipUsedThisQuestion)
                || (doubleDipStage && s.RemovedChoice.HasValue != (s.Stage == QuestionStage.DoubleDipSecondChance))
                || (s.DoubleDipUsedThisQuestion && !(used.Contains(Lifeline.DoubleDip) && s.LifelinesClosed))
                || (s.Stage == QuestionStage.AskAFriendPaused && !(used.Contains(Lifeline.AskAFriend) && s.LifelinesClosed))
                || (s.LifelinesClosed && !(used.Contains(Lifeline.AskAFriend) || used.Contains(Lifeline.DoubleDip)
                                           || used.Contains(Lifeline.TrustTheComputer))))
            {
                return false;
            }

            if (s.AnswerLockedByComputer
                && !(s.SelectedAnswer.HasValue
                     && used.Contains(Lifeline.TrustTheComputer)
                     && s.LifelinesClosed
                     && number <= GameEngine.TrustTheComputerLastQuestion
                     && (s.Stage == QuestionStage.AnswerLocked || decided)))
            {
                return false;
            }

            if (s.AudienceVotes != null)
            {
                if (s.AudienceVotes.Length != Question.ChoiceCount || s.AudienceVotes.Any(v => v < 0))
                {
                    return false;
                }
            }

            if ((s.AudienceUsedThisQuestion && !used.Contains(Lifeline.AskTheAudience))
                || (s.AudienceVotes != null && !s.AudienceUsedThisQuestion)
                || (s.Stage == QuestionStage.AudienceVoting && !(s.AudienceUsedThisQuestion && s.AudienceVotes == null))
                || (s.Stage == QuestionStage.AudienceResults && !(s.AudienceUsedThisQuestion && s.AudienceVotes != null)))
            {
                return false;
            }

            // The Pass.
            if (s.ForcedToAnswer != (s.PassedBySeat != 0))
            {
                return false;
            }

            if (s.ForcedToAnswer)
            {
                if (s.PassedBySeat < 1 || s.PassedBySeat > players
                    || number > GameEngine.PassLastQuestion
                    || s.HasPass[s.PassedBySeat - 1]
                    || s.EliminatedOn[s.PassedBySeat - 1] != 0
                    || Array.IndexOf(s.LineSeats, s.PassedBySeat) < 1)
                {
                    return false;
                }
            }

            if (s.Stage == QuestionStage.PassHandover && !s.ForcedToAnswer)
            {
                return false;
            }

            if (s.Stage == QuestionStage.TimeUpPassRequired
                && (number > GameEngine.PassLastQuestion
                    || s.ForcedToAnswer || s.LifelinesClosed || s.AudienceUsedThisQuestion
                    || s.LineSeats.Length < 2
                    || !s.HasPass[s.LineSeats[0] - 1]))
            {
                return false;
            }

            if ((s.Stage == QuestionStage.Hidden || s.Stage == QuestionStage.QuestionShown)
                && (s.ForcedToAnswer || s.LifelinesClosed || s.AudienceUsedThisQuestion || s.DoubleDipUsedThisQuestion
                    || s.RemovedChoice.HasValue || s.AnswerLockedByComputer || s.AudienceVotes != null))
            {
                return false;
            }

            // The Second Chance: only on the last question, only while the level that allows it was still on
            // the money tree, and for the amount that went with the tree as it stood.
            if (s.SecondChanceTaken)
            {
                int expectedValue = missesBeforeLast == 0
                    ? MoneyTree.SecondChanceDoubledPrize
                    : MoneyTree.SecondChancePrize;
                if (number != questions
                    || MoneyTree.LevelCount - missesBeforeLast < MoneyTree.SecondChanceMinimumTopLevel
                    || s.SecondChanceValue != expectedValue
                    || s.LifelinesClosed || s.AudienceUsedThisQuestion || s.DoubleDipUsedThisQuestion)
                {
                    return false;
                }
            }
            else if (s.SecondChanceValue != 0)
            {
                return false;
            }

            // The clock.
            int limit = GameEngine.TimeLimitForQuestion(number);
            if (s.ResumeSeconds < GameEngine.ClockMarkSeconds || s.ResumeSeconds > limit
                || s.ResumeSeconds % GameEngine.ClockMarkSeconds != 0
                || s.ClockTicks < 0 || s.ClockTicks > TimeSpan.FromSeconds(limit).Ticks
                || (s.ClockRunning && s.Stage != QuestionStage.ClockRunning)
                || ((s.Stage == QuestionStage.TimeUp || s.Stage == QuestionStage.TimeUpPassRequired) && s.ClockTicks != 0))
            {
                return false;
            }

            return true;
        }
    }
}
