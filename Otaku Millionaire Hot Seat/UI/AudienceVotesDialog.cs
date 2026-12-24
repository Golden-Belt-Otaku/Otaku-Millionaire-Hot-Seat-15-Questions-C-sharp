using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// Asks the host for the hands counted for A, B, C and D when the players Ask the Audience. The original
    /// game asked with four input boxes, one after the other ("How many voted for Choice A?"); here the four
    /// numbers are on one small window, with their total, and can be corrected before they are confirmed.
    /// </summary>
    /// <remarks>
    /// Show it with <see cref="Form.ShowDialog(IWin32Window)"/>: it returns <see cref="DialogResult.OK"/> when
    /// the host confirmed the numbers, which are then in <see cref="Votes"/>. OK is refused while a field
    /// holds something other than a whole number from 0 to 9999. With no vote at all, OK asks once whether
    /// that is meant: nobody may have raised a hand, and the show must be able to go on, so a second OK
    /// takes the four zeros. The window shows nothing of the question.
    /// </remarks>
    public sealed class AudienceVotesDialog : Form
    {
        private const int ChoiceCount = 4;
        private const int MostVotes = 9999;
        private const int MostDigits = 4;
        private const string NoVotesMessage = "No votes. Click OK again if nobody voted.";
        private const string NotANumberMessage = "Enter whole numbers only.";
        private const string TooManyMessage = "Enter no more than 9999 for a choice.";

        private readonly NumericUpDown[] _fields = new NumericUpDown[ChoiceCount];
        private readonly TextBox[] _boxes = new TextBox[ChoiceCount];
        private readonly int[] _votes = new int[ChoiceCount];
        private readonly Label _total;
        private readonly Label _message;
        private readonly Button _ok;
        private readonly Button _cancel;
        private readonly Font _textFont;
        private readonly Font _fieldFont;
        private bool _filling;

        // The first field that holds something other than a number of votes (text can be pasted), or -1,
        // and whether what it holds is a number that is too large.
        private int _unclear = -1;
        private bool _unclearIsTooMany;

        // When OK said that no votes were entered. A second OK takes the zeros - but not the second click
        // of a double click.
        private readonly Stopwatch _sinceAsked = new Stopwatch();
        private int _askedAt;

        /// <summary>Creates the window with all four numbers at 0.</summary>
        public AudienceVotesDialog()
        {
            _textFont = new Font(DesignSurface.FontName, 9.75f, FontStyle.Regular, GraphicsUnit.Point);
            _fieldFont = new Font(DesignSurface.FontName, 12f, FontStyle.Regular, GraphicsUnit.Point);

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = _textFont;
            Text = "Ask the Audience";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(300, 276);

            int tabIndex = 0;
            Controls.Add(new Label
            {
                AutoSize = true,
                Location = new Point(16, 16),
                Text = "How many voted for each choice?",
                UseMnemonic = false,
                TabIndex = tabIndex++
            });

            for (int i = 0; i < ChoiceCount; i++)
            {
                int top = 48 + i * 36;
                string letter = ((char)('A' + i)).ToString();

                // The letter is the field's access key: Alt+A to Alt+D jump to a field.
                Controls.Add(new Label
                {
                    AutoSize = true,
                    Font = _fieldFont,
                    Location = new Point(30, top + 3),
                    Text = "&" + letter,
                    TabIndex = tabIndex++
                });

                var field = new VotesField
                {
                    Name = "Votes" + letter,
                    AccessibleName = "Votes for " + letter,
                    Font = _fieldFont,
                    Location = new Point(66, top),
                    Size = new Size(96, 26),
                    Minimum = 0,
                    Maximum = MostVotes,
                    TextAlign = HorizontalAlignment.Right,
                    TabIndex = tabIndex++
                };
                foreach (Control part in field.Controls)
                {
                    var box = part as TextBox;
                    if (box != null)
                    {
                        // No limit on the length of the text here. A limit of four characters would cut
                        // a pasted "12345" to 1234 without a word, and Windows sounds its warning tone
                        // for a key over the limit. Typing stops at four digits (OnFieldKeyPress); a
                        // longer text that was pasted stays, and OK points at it.
                        _boxes[i] = box;

                        // Numbers only: a keyboard set to Japanese would otherwise open its conversion
                        // window for every digit.
                        box.ImeMode = ImeMode.Disable;
                    }
                }

                field.TextChanged += OnFieldChanged;
                field.ValueChanged += OnFieldChanged;
                field.Enter += OnFieldEnter;
                field.KeyPress += OnFieldKeyPress;
                _fields[i] = field;
                Controls.Add(field);
            }

            _total = new Label
            {
                Name = "Total",
                AutoSize = true,
                Location = new Point(16, 196),
                UseMnemonic = false,
                TabIndex = tabIndex++
            };
            Controls.Add(_total);

            _message = new Label
            {
                Name = "Message",
                AutoSize = true,
                ForeColor = Color.Firebrick,
                Location = new Point(16, 218),
                Text = NoVotesMessage,
                UseMnemonic = false,
                Visible = false,
                TabIndex = tabIndex++
            };
            Controls.Add(_message);

            _ok = new Button
            {
                Name = "OK",
                Location = new Point(116, 238),
                Size = new Size(80, 26),
                Text = "OK",
                UseVisualStyleBackColor = true,
                TabIndex = tabIndex++
            };
            _ok.Click += OnOkClick;
            Controls.Add(_ok);

            _cancel = new Button
            {
                Name = "Cancel",
                DialogResult = DialogResult.Cancel,
                Location = new Point(204, 238),
                Size = new Size(80, 26),
                Text = "Cancel",
                UseVisualStyleBackColor = true,
                TabIndex = tabIndex
            };
            _cancel.Click += OnCancelClick;
            Controls.Add(_cancel);

            AcceptButton = _ok;
            CancelButton = _cancel;
            ActiveControl = _fields[0];
            ResumeLayout(false);
            PerformLayout();
            Recount();
        }

        /// <summary>
        /// The four numbers, in the order A, B, C, D. Set it before showing the window to correct numbers
        /// entered earlier; read it after the window was closed with OK. Numbers outside 0 to 9999 are
        /// brought into that range, and anything but four numbers counts as four zeros.
        /// </summary>
        public int[] Votes
        {
            get
            {
                return (int[])_votes.Clone();
            }

            set
            {
                _filling = true;
                try
                {
                    for (int i = 0; i < ChoiceCount; i++)
                    {
                        int votes = value != null && value.Length == ChoiceCount ? value[i] : 0;
                        Fill(_fields[i], Math.Max(0, Math.Min(MostVotes, votes)));
                    }
                }
                finally
                {
                    _filling = false;
                }

                Recount();
            }
        }

        /// <summary>Selects the first number, so that the host can type straight away.</summary>
        /// <summary>Alt with a letter that no menu knows is answered without the Windows warning tone.</summary>
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            UnknownMenuKeys.Answer(ref m);
        }

        /// <summary>
        /// A click on this window while a message of the program is open in front of it is answered
        /// without the Windows warning tone (see <see cref="BlockedClicks"/>).
        /// </summary>
        protected override void DefWndProc(ref Message m)
        {
            if (!BlockedClicks.Handle(ref m))
            {
                base.DefWndProc(ref m);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            SelectAll(ActiveControl as NumericUpDown);
        }

        /// <summary>Releases the fonts along with the controls.</summary>
        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                _textFont.Dispose();
                _fieldFont.Dispose();
            }
        }

        /// <summary>What a text in a field is.</summary>
        private enum Kind
        {
            /// <summary>A number of votes from 0 to 9999 (an empty field counts as 0).</summary>
            Votes,

            /// <summary>Something other than a whole number.</summary>
            NotANumber,

            /// <summary>A whole number above 9999.</summary>
            TooMany
        }

        /// <summary>
        /// A text as a number of votes. Empty counts as 0. Digits of any script or width count as the
        /// digits they are (a Japanese keyboard set to full width types "１２" for 12). The number
        /// is 0 for anything but a whole number from 0 to 9999: a larger one is not cut down to 9999,
        /// since the host would then confirm a number that was never counted.
        /// </summary>
        private static Kind Read(string text, out int votes)
        {
            votes = 0;
            text = (text ?? string.Empty).Trim();
            long value = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int digit = CharUnicodeInfo.GetDecimalDigitValue(text[i]);
                if (digit < 0)
                {
                    return Kind.NotANumber;
                }

                if (value <= MostVotes)
                {
                    // Once past the limit the number stays there, however many digits follow.
                    value = value * 10 + digit;
                }
            }

            if (value > MostVotes)
            {
                return Kind.TooMany;
            }

            votes = (int)value;
            return Kind.Votes;
        }

        private static void Fill(NumericUpDown field, int votes)
        {
            field.Value = votes;
            string text = votes.ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(field.Text, text, StringComparison.Ordinal))
            {
                field.Text = text;
            }
        }

        private static void SelectAll(NumericUpDown field)
        {
            if (field != null && !field.IsDisposed)
            {
                field.Select(0, field.Text.Length);
            }
        }

        /// <summary>Takes the numbers from the fields and shows their total.</summary>
        private int Recount()
        {
            int total = 0;
            _unclear = -1;
            _unclearIsTooMany = false;
            for (int i = 0; i < ChoiceCount; i++)
            {
                int votes;
                Kind kind = Read(_fields[i].Text, out votes);
                if (kind != Kind.Votes && _unclear < 0)
                {
                    _unclear = i;
                    _unclearIsTooMany = kind == Kind.TooMany;
                }

                _votes[i] = votes;
                total += votes;
            }

            string text = "Total: " + total.ToString(CultureInfo.InvariantCulture);
            if (!string.Equals(_total.Text, text, StringComparison.Ordinal))
            {
                _total.Text = text;
            }

            // The message goes once what it complained about has been put right.
            if (total > 0 && _unclear < 0 && _message.Visible)
            {
                _message.Visible = false;
            }

            return total;
        }

        private void OnFieldChanged(object sender, EventArgs e)
        {
            if (!_filling)
            {
                Recount();
            }
        }

        private void OnFieldEnter(object sender, EventArgs e)
        {
            // Typing replaces the old number instead of adding digits to it. A click puts the caret where it
            // lands after this event, so the number is selected once more when the click has been dealt with.
            var field = sender as NumericUpDown;
            SelectAll(field);
            if (field != null && IsHandleCreated)
            {
                BeginInvoke(new Action<NumericUpDown>(SelectAll), field);
            }
        }

        private void OnFieldKeyPress(object sender, KeyPressEventArgs e)
        {
            // Hands are counted in whole numbers: a point, a comma or a minus sign has no place in a field.
            // Backspace and the Ctrl combinations arrive as control characters and pass. A digit of another
            // script or width is taken as the digit it is.
            if (char.IsControl(e.KeyChar))
            {
                return;
            }

            int digit = CharUnicodeInfo.GetDecimalDigitValue(e.KeyChar);
            if (digit < 0)
            {
                e.Handled = true;
                return;
            }

            e.KeyChar = (char)('0' + digit);

            // Four digits are the most. A fifth is not taken - here and without a sound, where a length
            // limit on the field would sound the Windows warning tone through the show's loudspeakers.
            int index = Array.IndexOf(_fields, sender as NumericUpDown);
            TextBox box = index >= 0 ? _boxes[index] : null;
            if (box != null && box.TextLength - box.SelectionLength >= MostDigits)
            {
                e.Handled = true;
            }
        }

        /// <summary>Keeps the window open, says why and puts the host into the field to change.</summary>
        private void Refuse(string message, NumericUpDown field)
        {
            if (!string.Equals(_message.Text, message, StringComparison.Ordinal))
            {
                _message.Text = message;
            }

            _message.Visible = true;
            field.Focus();
            SelectAll(field);
        }

        private void OnOkClick(object sender, EventArgs e)
        {
            int total = Recount();
            if (_unclear >= 0)
            {
                Refuse(_unclearIsTooMany ? TooManyMessage : NotANumberMessage, _fields[_unclear]);
                return;
            }

            // Tidy what was typed ("007", or a field left empty) so that the window shows what it counted.
            _filling = true;
            try
            {
                for (int i = 0; i < ChoiceCount; i++)
                {
                    Fill(_fields[i], _votes[i]);
                }
            }
            finally
            {
                _filling = false;
            }

            if (total <= 0)
            {
                // Four zeros are most likely a slip, so OK asks once. But nobody may have raised a hand,
                // and the show cannot go on without numbers: a second OK takes them. The second click of
                // a double click is not that second OK.
                bool asked = _message.Visible && string.Equals(_message.Text, NoVotesMessage, StringComparison.Ordinal)
                             && _sinceAsked.IsRunning;
                bool meant = asked
                             && (_sinceAsked.ElapsedMilliseconds >= Presses.LongestWaitMilliseconds
                                 || Presses.Between(_askedAt, Presses.MadeAt()) >= HostPage.SecondPressGuardMilliseconds);
                if (!meant)
                {
                    if (!asked)
                    {
                        _askedAt = Environment.TickCount;
                        _sinceAsked.Restart();
                    }

                    Refuse(NoVotesMessage, _fields[0]);
                    return;
                }
            }

            DialogResult = DialogResult.OK;
            if (!Modal)
            {
                Close();
            }
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            if (!Modal)
            {
                Close();
            }
        }

        /// <summary>
        /// A field for one number of votes. The ordinary number field puts its previous number back, without
        /// a word, when it cannot read what was pasted into it - at the moment it loses the keyboard, which
        /// is also the moment the host clicks OK: a mistyped paste would be counted as some other number.
        /// This one leaves such a text where it is, so that OK can point at it. It also keeps quiet: the
        /// ordinary field sounds the Windows warning tone for a key it does not take, and that tone would
        /// come out of the show's loudspeakers.
        /// </summary>
        private sealed class VotesField : NumericUpDown
        {
            /// <summary>Takes the text over as the number, when it is one.</summary>
            protected override void ValidateEditText()
            {
                UpdateEditText();
            }

            /// <summary>
            /// Writes the number into the field in plain digits. A text the host has put there that is no
            /// number stays as it is (the ordinary field would write its previous number over it).
            /// </summary>
            protected override void UpdateEditText()
            {
                if (UserEdit)
                {
                    int votes;
                    if (Read(Text, out votes) != Kind.Votes)
                    {
                        return;
                    }

                    UserEdit = false;
                    Value = votes;
                }

                base.UpdateEditText();
            }

            /// <summary>One more: counts from the number in the field, however it was written.</summary>
            public override void UpButton()
            {
                ValidateEditText();
                base.UpButton();
            }

            /// <summary>One less: counts from the number in the field, however it was written.</summary>
            public override void DownButton()
            {
                ValidateEditText();
                base.DownButton();
            }

            /// <summary>Which keys are taken is decided by the window (its KeyPress handler), without a sound.</summary>
            protected override void OnTextBoxKeyPress(object source, KeyPressEventArgs e)
            {
                OnKeyPress(e);
            }
        }
    }
}
