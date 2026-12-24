using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Otaku_Millionaire_Hot_Seat.Game;

namespace Otaku_Millionaire_Hot_Seat.Show
{
    /// <summary>What a line of the show's history tells.</summary>
    public enum ShowEventKind
    {
        /// <summary>A lifeline was used. <see cref="ShowEvent.Value"/> is the <see cref="Lifeline"/>; for a
        /// Pass <see cref="ShowEvent.OtherSeat"/> is the player the question went to.</summary>
        Lifeline,

        /// <summary>The answer was revealed. <see cref="ShowEvent.Value"/> is the <see cref="QuestionOutcome"/>.</summary>
        Answer,

        /// <summary>Question 15 was opened. <see cref="ShowEvent.Value"/> is 0 when the Second Chance was
        /// not offered, 1 when it was offered and not taken, 2 when it was taken.</summary>
        SecondChance
    }

    /// <summary>
    /// One thing that happened in the show, kept for the record of results: who did what on which
    /// question. It holds no question text and no answer.
    /// </summary>
    public sealed class ShowEvent : IEquatable<ShowEvent>
    {
        public ShowEvent(int question, ShowEventKind kind, int seat, int value, int otherSeat)
        {
            Question = question;
            Kind = kind;
            Seat = seat;
            Value = value;
            OtherSeat = otherSeat;
        }

        /// <summary>The number of the question, 1 to 15.</summary>
        public int Question { get; }

        public ShowEventKind Kind { get; }

        /// <summary>Seat (1 to 6) of the player in the Hot Seat at that moment; 0 when no player is meant.</summary>
        public int Seat { get; }

        /// <summary>What happened; its meaning depends on <see cref="Kind"/>.</summary>
        public int Value { get; }

        /// <summary>Seat of a second player (the one a question was passed to), or 0.</summary>
        public int OtherSeat { get; }

        public bool Equals(ShowEvent other)
        {
            return other != null && Question == other.Question && Kind == other.Kind && Seat == other.Seat
                   && Value == other.Value && OtherSeat == other.OtherSeat;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ShowEvent);
        }

        public override int GetHashCode()
        {
            return (((Question * 31 + (int)Kind) * 31 + Seat) * 31 + Value) * 31 + OtherSeat;
        }
    }

    /// <summary>
    /// What the <see cref="ShowController"/> itself holds beyond the game: where the host stands in the
    /// show. Plain values, so that they can be kept for "Undo Last Step" and written into a saved show.
    /// </summary>
    internal sealed class ControllerState
    {
        public ShowPhase Phase;
        public int Step;
        public int Level;
        public ShowController.Beat Beat;
        public bool Moved;
        public int BreakStage;
        public bool PollVisible;
        public bool SafeHavenJustWon;
        public bool Blank;
        public ShowController.AfterStep[] After = new ShowController.AfterStep[0];
        public string HeldTopic = string.Empty;
        public string HeldValue = string.Empty;
        public string HeldClock = string.Empty;

        /// <summary>The timed step that was under way (a piece of music that had to end first).</summary>
        public ShowController.WaitKind Wait;

        /// <summary>The question on which the computer last chose an answer (0: none), and that answer.</summary>
        public int PickQuestion;
        public int Pick;

        public ShowEvent[] History = new ShowEvent[0];
    }

    /// <summary>
    /// A show as it is written to the computer after every step, so that it can be carried on when the
    /// program was closed in the middle of it (a crash, a power cut): the fifteen questions as they were
    /// imported, the six names, the state of the game and where the host stood. It has no windows.
    /// <para>
    /// The text is plain "key=value" lines in a fixed order, with a first line that names the version
    /// and a check line near the end. A text that is cut short, changed by hand, of another version or
    /// that describes a show that cannot be is not read: <see cref="TryParse"/> returns false.
    /// </para>
    /// </summary>
    public sealed class SavedShow
    {
        /// <summary>The version of the text. A text of another version is not read.</summary>
        public const int FormatVersion = 1;

        /// <summary>The word the first line begins with.</summary>
        public const string HeaderName = "OMHS-SHOW-IN-PROGRESS";

        private const string GameBegins = "begin game";
        private const string GameEnds = "end game";
        private const string EndLine = "end";
        private const string Nothing = "-";
        private const string SavedFormat = "yyyy-MM-dd'T'HH:mm:ss";

        /// <summary>No more lines of history than this are read: a real show has far fewer.</summary>
        private const int MostEvents = 500;

        private readonly Question[] _questions;
        private string _body;

        internal SavedShow(IList<Question> questions, EngineSnapshot game, ControllerState state, DateTime savedAt)
        {
            _questions = questions.ToArray();
            Game = game;
            State = state;
            SavedAt = savedAt;
        }

        /// <summary>The fifteen questions, in the order they are asked.</summary>
        public IReadOnlyList<Question> Questions
        {
            get { return _questions; }
        }

        /// <summary>The state of the game, names included.</summary>
        public EngineSnapshot Game { get; }

        internal ControllerState State { get; }

        /// <summary>When the show was written down (the computer's own time).</summary>
        public DateTime SavedAt { get; internal set; }

        /// <summary>The six names, in seat order.</summary>
        public IReadOnlyList<string> ContestantNames
        {
            get { return Game.ContestantNames; }
        }

        /// <summary>The question the show stood on, or was about to open.</summary>
        public int QuestionNumber
        {
            get
            {
                return State.Phase == ShowPhase.Question && State.Moved ? Game.QuestionNumber - 1 : Game.QuestionNumber;
            }
        }

        /// <summary>Where the show stood, as it is said to the host: "at Question 7", "before Question 6".</summary>
        public string Where
        {
            get
            {
                return State.Phase == ShowPhase.Question
                    ? "at Question " + QuestionNumber.ToString(CultureInfo.InvariantCulture)
                    : "before Question " + QuestionNumber.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// Everything but the time of writing and the check line. Two saved shows with the same body are
        /// the same show at the same step.
        /// </summary>
        public string Body
        {
            get { return _body ?? (_body = BuildBody()); }
        }

        /// <summary>The show as text (see the remarks on the class).</summary>
        public string ToText()
        {
            var text = new StringBuilder();
            text.Append(HeaderName).Append(' ').Append(Number(FormatVersion)).Append("\r\n");
            Line(text, "saved", SavedAt.ToString(SavedFormat, CultureInfo.InvariantCulture));
            text.Append(Body);
            string before = text.ToString();
            Line(text, "check", CheckOf(before));
            text.Append(EndLine).Append("\r\n");
            return text.ToString();
        }

        public override string ToString()
        {
            return ToText();
        }

        private string BuildBody()
        {
            var text = new StringBuilder();
            for (int i = 0; i < _questions.Length; i++)
            {
                Question question = _questions[i];
                string name = "question" + Number(i + 1);
                Line(text, name + ".topic", Escape(question.Topic));
                for (int line = 0; line < Question.LineCount; line++)
                {
                    Line(text, name + ".line" + Number(line + 1), Escape(question.Lines[line]));
                }

                for (int choice = 0; choice < Question.ChoiceCount; choice++)
                {
                    Line(text, name + ".choice" + (char)('A' + choice), Escape(question.Choices[choice]));
                }

                Line(text, name + ".answer", question.Correct.ToString());
                Line(text, name + ".file", Escape(question.SourcePath));
            }

            IReadOnlyList<string> names = Game.ContestantNames;
            for (int i = 0; i < names.Count; i++)
            {
                Line(text, "player" + Number(i + 1), Escape(names[i]));
            }

            ControllerState s = State;
            Line(text, "phase", s.Phase.ToString());
            Line(text, "step", Number(s.Step));
            Line(text, "level", Number(s.Level));
            Line(text, "beat", s.Beat.ToString());
            Line(text, "moved", Flag(s.Moved));
            Line(text, "breakStage", Number(s.BreakStage));
            Line(text, "pollVisible", Flag(s.PollVisible));
            Line(text, "safeHavenJustWon", Flag(s.SafeHavenJustWon));
            Line(text, "blank", Flag(s.Blank));
            Line(text, "after", s.After.Length == 0 ? Nothing : string.Join(",", s.After.Select(a => a.ToString())));
            Line(text, "heldTopic", Escape(s.HeldTopic));
            Line(text, "heldValue", Escape(s.HeldValue));
            Line(text, "heldClock", Escape(s.HeldClock));
            Line(text, "wait", s.Wait.ToString());
            Line(text, "computerPickQuestion", Number(s.PickQuestion));
            Line(text, "computerPick", Number(s.Pick));
            Line(text, "events", Number(s.History.Length));
            for (int i = 0; i < s.History.Length; i++)
            {
                ShowEvent e = s.History[i];
                Line(
                    text,
                    "event" + Number(i + 1),
                    Number(e.Question) + "," + e.Kind + "," + Number(e.Seat) + "," + Number(e.Value) + "," + Number(e.OtherSeat));
            }

            text.Append(GameBegins).Append("\r\n");
            text.Append(Game.ToText());
            text.Append(GameEnds).Append("\r\n");
            return text.ToString();
        }

        // ------------------------------------------------------------------ reading

        /// <summary>
        /// Reads a show from its text. Returns false, and no show, when the text is not complete, was
        /// changed, is of another version, or describes a show that cannot be carried on. It never throws.
        /// </summary>
        public static bool TryParse(string text, out SavedShow show)
        {
            show = null;
            try
            {
                SavedShow read = Parse(text);

                // The last word is the show's own: it must be able to carry on from this.
                if (read == null || ShowController.Resume(read) == null)
                {
                    return false;
                }

                show = read;
                return true;
            }
            catch (Exception)
            {
                // Whatever is wrong with the text, it is a text that cannot be read.
                return false;
            }
        }

        private static SavedShow Parse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            if (text[0] == '\uFEFF')
            {
                text = text.Substring(1);
            }

            var lines = new List<string>(text.Replace("\r\n", "\n").Split('\n'));
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }

            // First line, at least one line of content, the check line and the last line.
            if (lines.Count < 4
                || lines[0] != HeaderName + " " + Number(FormatVersion)
                || lines[lines.Count - 1] != EndLine)
            {
                return null;
            }

            string checkLine = lines[lines.Count - 2];
            var before = new StringBuilder();
            for (int i = 0; i < lines.Count - 2; i++)
            {
                before.Append(lines[i]).Append("\r\n");
            }

            if (checkLine != "check=" + CheckOf(before.ToString()))
            {
                return null;
            }

            var reader = new Reader(lines, 1, lines.Count - 2);
            DateTime savedAt;
            if (!DateTime.TryParseExact(
                reader.Take("saved"),
                SavedFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out savedAt))
            {
                return null;
            }

            var questions = new Question[GameEngine.QuestionCount];
            for (int i = 0; i < questions.Length; i++)
            {
                string name = "question" + Number(i + 1);
                string topic = Unescape(reader.Take(name + ".topic"));
                var questionLines = new string[Question.LineCount];
                for (int line = 0; line < questionLines.Length; line++)
                {
                    questionLines[line] = Unescape(reader.Take(name + ".line" + Number(line + 1)));
                }

                var choices = new string[Question.ChoiceCount];
                for (int choice = 0; choice < choices.Length; choice++)
                {
                    choices[choice] = Unescape(reader.Take(name + ".choice" + (char)('A' + choice)));
                }

                AnswerChoice correct;
                bool known = Named(reader.Take(name + ".answer"), out correct);
                string file = Unescape(reader.Take(name + ".file"));
                if (reader.Bad || !known || topic == null || file == null
                    || questionLines.Any(l => l == null) || choices.Any(c => c == null))
                {
                    return null;
                }

                questions[i] = new Question(topic, questionLines, choices, correct, file);
            }

            var names = new string[GameEngine.ContestantCount];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = Unescape(reader.Take("player" + Number(i + 1)));
            }

            var state = new ControllerState();
            bool good = Named(reader.Take("phase"), out state.Phase);
            state.Step = reader.Number("step");
            state.Level = reader.Number("level");
            good &= Named(reader.Take("beat"), out state.Beat);
            state.Moved = reader.Flag("moved");
            state.BreakStage = reader.Number("breakStage");
            state.PollVisible = reader.Flag("pollVisible");
            state.SafeHavenJustWon = reader.Flag("safeHavenJustWon");
            state.Blank = reader.Flag("blank");

            string after = reader.Take("after");
            if (after == null)
            {
                return null;
            }

            if (after != Nothing)
            {
                string[] parts = after.Split(',');
                state.After = new ShowController.AfterStep[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    good &= Named(parts[i], out state.After[i]);
                }
            }

            state.HeldTopic = Unescape(reader.Take("heldTopic"));
            state.HeldValue = Unescape(reader.Take("heldValue"));
            state.HeldClock = Unescape(reader.Take("heldClock"));
            good &= Named(reader.Take("wait"), out state.Wait);
            state.PickQuestion = reader.Number("computerPickQuestion");
            state.Pick = reader.Number("computerPick");

            int events = reader.Number("events");
            if (reader.Bad || !good || events > MostEvents
                || state.HeldTopic == null || state.HeldValue == null || state.HeldClock == null
                || names.Any(n => n == null))
            {
                return null;
            }

            state.History = new ShowEvent[events];
            for (int i = 0; i < events; i++)
            {
                string line = reader.Take("event" + Number(i + 1));
                string[] parts = line == null ? new string[0] : line.Split(',');
                ShowEventKind kind;
                int question;
                int seat;
                int value;
                int otherSeat;
                if (parts.Length != 5
                    || !Whole(parts[0], out question)
                    || !Named(parts[1], out kind)
                    || !Whole(parts[2], out seat)
                    || !Whole(parts[3], out value)
                    || !Whole(parts[4], out otherSeat))
                {
                    return null;
                }

                state.History[i] = new ShowEvent(question, kind, seat, value, otherSeat);
            }

            // The state of the game stands between its own two lines, in its own format.
            if (reader.Bad || reader.Next() != GameBegins)
            {
                return null;
            }

            var game = new StringBuilder();
            bool closed = false;
            while (!reader.AtEnd)
            {
                string line = reader.Next();
                if (line == GameEnds)
                {
                    closed = true;
                    break;
                }

                game.Append(line).Append("\r\n");
            }

            EngineSnapshot snapshot;
            if (!closed || !reader.AtEnd || !EngineSnapshot.TryParse(game.ToString(), out snapshot)
                || snapshot.QuestionCount != GameEngine.QuestionCount)
            {
                return null;
            }

            // The names are written twice, to be read by a person at the top; they must agree.
            IReadOnlyList<string> kept = snapshot.ContestantNames;
            if (kept.Count != names.Length)
            {
                return null;
            }

            for (int i = 0; i < names.Length; i++)
            {
                if (!string.Equals(kept[i], names[i], StringComparison.Ordinal))
                {
                    return null;
                }
            }

            return new SavedShow(questions, snapshot, state, savedAt);
        }

        /// <summary>Hands out the lines one after the other; each must carry the key that is asked for.</summary>
        private sealed class Reader
        {
            private readonly List<string> _lines;
            private readonly int _end;
            private int _at;

            public Reader(List<string> lines, int start, int end)
            {
                _lines = lines;
                _at = start;
                _end = end;
            }

            /// <summary>True once a line was missing or was not the line that was asked for.</summary>
            public bool Bad { get; private set; }

            public bool AtEnd
            {
                get { return _at >= _end; }
            }

            public string Next()
            {
                if (AtEnd)
                {
                    Bad = true;
                    return null;
                }

                return _lines[_at++];
            }

            public string Take(string key)
            {
                string line = Next();
                if (line == null || line.Length <= key.Length || line[key.Length] != '='
                    || !line.StartsWith(key, StringComparison.Ordinal))
                {
                    Bad = true;
                    return null;
                }

                return line.Substring(key.Length + 1);
            }

            public int Number(string key)
            {
                int value;
                if (!Whole(Take(key), out value))
                {
                    Bad = true;
                }

                return value;
            }

            public bool Flag(string key)
            {
                string value = Take(key);
                if (value != "yes" && value != "no")
                {
                    Bad = true;
                }

                return value == "yes";
            }
        }

        // ------------------------------------------------------------------ how values are written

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
            return value ? "yes" : "no";
        }

        /// <summary>A whole number of digits only, not below zero.</summary>
        private static bool Whole(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrEmpty(text) || text.Length > 9)
            {
                return false;
            }

            foreach (char c in text)
            {
                if (c < '0' || c > '9')
                {
                    return false;
                }
            }

            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>A value by its exact name, as it was written; a number is not a name.</summary>
        private static bool Named<T>(string text, out T value)
            where T : struct
        {
            value = default(T);
            return !string.IsNullOrEmpty(text)
                   && char.IsLetter(text[0])
                   && Enum.TryParse(text, false, out value)
                   && Enum.IsDefined(typeof(T), value)
                   && value.ToString() == text;
        }

        /// <summary>Writes a text so that it stays on one line: '\' and everything that breaks a line.</summary>
        private static string Escape(string value)
        {
            var text = new StringBuilder();
            foreach (char c in value ?? string.Empty)
            {
                if (c == '\\')
                {
                    text.Append("\\\\");
                }
                else if (c < ' ' || c == '\u007F' || c == '\u0085' || c == '\u2028' || c == '\u2029' || c == '\uFEFF')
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

        /// <summary>The text that <see cref="Escape"/> wrote, or null when it is not such a text.</summary>
        private static string Unescape(string value)
        {
            if (value == null)
            {
                return null;
            }

            var text = new StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c != '\\')
                {
                    text.Append(c);
                    continue;
                }

                if (i + 1 < value.Length && value[i + 1] == '\\')
                {
                    text.Append('\\');
                    i++;
                    continue;
                }

                int code;
                if (i + 5 < value.Length && value[i + 1] == 'u'
                    && int.TryParse(
                        value.Substring(i + 2, 4),
                        NumberStyles.AllowHexSpecifier,
                        CultureInfo.InvariantCulture,
                        out code))
                {
                    text.Append((char)code);
                    i += 5;
                    continue;
                }

                return null;
            }

            return text.ToString();
        }

        /// <summary>The check over the lines before the check line: it shows that none of them was changed or lost.</summary>
        private static string CheckOf(string text)
        {
            using (var hash = new SHA256CryptoServiceProvider())
            {
                byte[] sum = hash.ComputeHash(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")));
                var hex = new StringBuilder(sum.Length * 2);
                foreach (byte b in sum)
                {
                    hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                }

                return hex.ToString();
            }
        }
    }

    /// <summary>What <see cref="ShowStore.Read"/> found.</summary>
    public enum SavedShowFound
    {
        /// <summary>No show was interrupted.</summary>
        None,

        /// <summary>A show was interrupted and can be carried on.</summary>
        Readable,

        /// <summary>A show was interrupted, but its file cannot be read. The file was set aside.</summary>
        Unreadable
    }

    /// <summary>
    /// Keeps the show that is running, and the record of the shows that were finished, as files in one
    /// folder. It has no windows. Nothing it does can stop a show: a file that cannot be written is
    /// handed to <see cref="ProblemFound"/> once and the show goes on.
    /// </summary>
    public sealed class ShowStore
    {
        /// <summary>The file a running show is written to after every step.</summary>
        public const string ShowFileName = "Show in progress.txt";

        /// <summary>The name a file that cannot be read is set aside under.</summary>
        public const string UnreadableFileName = "Show in progress (unreadable).txt";

        /// <summary>The file the results of finished shows are added to.</summary>
        public const string ResultsFileName = "Results.txt";

        private const string TemporaryFileName = "Show in progress.tmp";

        /// <summary>
        /// Told about a file that could not be written or read: once for each kind of trouble. The
        /// program sets it to its problem log. The show goes on whatever happens here.
        /// </summary>
        internal static Action<Exception> ProblemFound = null;

        private readonly string _folder;
        private readonly HashSet<string> _told = new HashSet<string>(StringComparer.Ordinal);
        private string _lastBody;

        /// <param name="folder">The folder the files are kept in. It is made when the first file is written.</param>
        public ShowStore(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                throw new ArgumentException("A folder is needed.", nameof(folder));
            }

            _folder = folder;
        }

        /// <summary>Full path of the file of the show in progress.</summary>
        public string ShowPath
        {
            get { return Path.Combine(_folder, ShowFileName); }
        }

        /// <summary>Full path a file that cannot be read is set aside under.</summary>
        public string UnreadablePath
        {
            get { return Path.Combine(_folder, UnreadableFileName); }
        }

        /// <summary>Full path of the record of results.</summary>
        public string ResultsPath
        {
            get { return Path.Combine(_folder, ResultsFileName); }
        }

        /// <summary>True while the file of a show in progress exists.</summary>
        public bool HasShow
        {
            get
            {
                try
                {
                    return File.Exists(ShowPath);
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Writes the show down. The text goes to a second file first, which then takes the place of the
        /// old one, so that a power cut leaves either the old file or the new one and never half a file.
        /// A show that is the same as the one written last is not written again. Returns false when the
        /// file could not be written.
        /// </summary>
        public bool Save(SavedShow show)
        {
            if (show == null)
            {
                return false;
            }

            try
            {
                string body = show.Body;
                if (_lastBody != null && string.Equals(body, _lastBody, StringComparison.Ordinal))
                {
                    return true;
                }

                show.SavedAt = DateTime.Now;
                byte[] bytes = new UTF8Encoding(false).GetBytes(show.ToText());
                string path = ShowPath;
                string temporary = Path.Combine(_folder, TemporaryFileName);
                Directory.CreateDirectory(_folder);
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(temporary, path, null);
                    }
                    catch (Exception ex) when (ex is IOException || ex is PlatformNotSupportedException)
                    {
                        // A drive that cannot swap two files: the old one goes, the new one takes its name.
                        File.Delete(path);
                        File.Move(temporary, path);
                    }
                }
                else
                {
                    File.Move(temporary, path);
                }

                _lastBody = body;
                return true;
            }
            catch (Exception problem)
            {
                Tell("save", problem);
                return false;
            }
        }

        /// <summary>
        /// Looks for an interrupted show. A file that is there and cannot be read is set aside under
        /// <see cref="UnreadableFileName"/> (in place of an older one of that name), so that it is spoken
        /// of once and not at every start. <see cref="Delete"/> removes it.
        /// </summary>
        public SavedShowFound Read(out SavedShow show)
        {
            show = null;
            string text;
            try
            {
                string path = ShowPath;
                if (!File.Exists(path))
                {
                    return SavedShowFound.None;
                }

                text = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception problem)
            {
                // The file is there and cannot be opened now. It is left as it is.
                Tell("read", problem);
                return SavedShowFound.None;
            }

            if (SavedShow.TryParse(text, out show))
            {
                return SavedShowFound.Readable;
            }

            try
            {
                string aside = UnreadablePath;
                File.Delete(aside);
                File.Move(ShowPath, aside);
            }
            catch (Exception problem)
            {
                Tell("set aside", problem);
            }

            _lastBody = null;
            return SavedShowFound.Unreadable;
        }

        /// <summary>
        /// Takes the file of the show in progress away: the show is over or was ended by the host. A
        /// file that was set aside as unreadable goes with it: it holds the questions with their
        /// answers as well, and nothing else would ever remove it.
        /// </summary>
        public void Delete()
        {
            _lastBody = null;
            foreach (string path in new[] { ShowPath, Path.Combine(_folder, TemporaryFileName), UnreadablePath })
            {
                // Each on its own: a file that cannot be taken away does not keep the others.
                try
                {
                    // Asked first: where the folder itself is not there yet, there is nothing to take away.
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
                catch (Exception problem)
                {
                    Tell("delete", problem);
                }
            }
        }

        /// <summary>
        /// Adds the record of a finished show to the end of the results file, with an empty line after
        /// it. Returns false when it could not be written.
        /// </summary>
        public bool AppendResults(string record)
        {
            if (string.IsNullOrEmpty(record))
            {
                return false;
            }

            try
            {
                Directory.CreateDirectory(_folder);
                File.AppendAllText(ResultsPath, record.TrimEnd('\r', '\n') + "\r\n\r\n", new UTF8Encoding(true));
                return true;
            }
            catch (Exception problem)
            {
                Tell("results", problem);
                return false;
            }
        }

        /// <summary>Hands a problem on, the first time one of its kind comes.</summary>
        private void Tell(string kind, Exception problem)
        {
            if (!_told.Add(kind))
            {
                return;
            }

            Report(problem);
        }

        /// <summary>Hands a problem with the saved show to <see cref="ProblemFound"/>. It never throws.</summary>
        internal static void Report(Exception problem)
        {
            try
            {
                Action<Exception> found = ProblemFound;
                if (found != null)
                {
                    found(problem);
                }
            }
            catch (Exception)
            {
                // The show goes on.
            }
        }
    }
}
