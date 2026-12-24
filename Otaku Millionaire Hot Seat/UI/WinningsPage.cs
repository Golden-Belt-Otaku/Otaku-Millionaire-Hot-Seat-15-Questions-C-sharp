using System;
using System.Drawing;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The end of the game (the "Winnings" window of the original): the logo, "Total Prize Won", the amount
    /// and the End Game button, plus one small line that says who won it and why the game ended.
    /// </summary>
    public sealed class WinningsPage : HostPage
    {
        // The sentence with the result runs across the page in the space above the logo, centred on it.
        // (Between the logo and "Total Prize Won" the original leaves only 22 pixels, too little for a
        // line of its own.) It is one line; a sentence too long for that at a readable size takes two.
        private const int ResultLeft = 19;
        private const int ResultTop = 3;
        private const int ResultWidth = 1200;
        private const int ResultHeight = 41;
        private const float ResultPoints = 12f;
        private const float SmallestResultPoints = 9f;
        private const float WrapResultBelowPoints = 10f;

        private readonly Label _result;
        private readonly Label _caption;
        private readonly Label _amount;
        private readonly Button _endGame;
        private readonly KeyboardRest _rest;
        private string _shownResult = string.Empty;

        /// <summary>Creates the page with everything where the original has it.</summary>
        public WinningsPage()
        {
            Surface.Place(new OpeningPage.LogoPicture(), 225, 46, 788, 418);
            _result = AddBox(
                string.Empty,
                ResultLeft,
                ResultTop,
                ResultWidth,
                ResultHeight,
                ResultPoints,
                ContentAlignment.MiddleCenter);
            _result.AutoEllipsis = true;
            _caption = AddLabel(ShowController.PrizeCaption, 518, 486, 30f);
            _amount = AddLabel("\u00A50", 518, 552, 30f);

            // Before the button, so that the Tab key goes from the resting place to End Game.
            _rest = Surface.Place(new KeyboardRest(), 0, 0, 1, 1);
            _endGame = AddButton("End Game", 526, 616, 297, 53, 8.25f, OnEndGameClick);
        }

        /// <summary>
        /// The keyboard does not start on End Game. That button closes the program, and a host who runs
        /// the show with the Enter key has just pressed it for "Show Winnings" and may press it once
        /// more: the winnings would vanish from the Player Screen in front of the audience. End Game
        /// takes a click, or the Tab key and then Enter.
        /// </summary>
        public override Control KeyboardHome
        {
            get { return _rest; }
        }

        /// <summary>Raised when the host clicks End Game: the program is to be closed.</summary>
        public event EventHandler EndGameRequested;

        /// <summary>Shows the amount that was won and the sentence that explains it.</summary>
        public override void Render(HostView host, PlayerView player)
        {
            if (host == null)
            {
                return;
            }

            // The caption is the one the Player Screen shows, so that both screens say the same.
            string caption = player != null && !string.IsNullOrEmpty(player.PrizeCaption)
                ? player.PrizeCaption
                : ShowController.PrizeCaption;
            SetText(_caption, caption);
            SetText(_amount, host.AmountWon);

            // The sentence is fitted again only when it is another one. With no sentence the line is empty.
            string result = host.Result ?? string.Empty;
            if (!string.Equals(result, _shownResult, StringComparison.Ordinal))
            {
                _shownResult = result;
                FittedText fitted = TextFit.Layout(
                    result,
                    ResultPoints,
                    SmallestResultPoints,
                    ResultWidth,
                    ResultHeight,
                    2,
                    WrapResultBelowPoints);
                Surface.SetFont(_result, fitted.Points);
                SetText(_result, fitted.Text);
            }

            if (host.Phase == ShowPhase.Winnings && !string.IsNullOrEmpty(host.StepCaption))
            {
                SetText(_endGame, host.StepCaption);
            }
        }

        private void OnEndGameClick(object sender, EventArgs e)
        {
            EventHandler handler = EndGameRequested;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        /// <summary>A place for the keyboard where no key does anything (see <see cref="KeyboardHome"/>).</summary>
        private sealed class KeyboardRest : Control
        {
            public KeyboardRest()
            {
                SetStyle(ControlStyles.Selectable, true);
                TabStop = true;
                AccessibleName = ShowController.PrizeCaption;
                AccessibleRole = AccessibleRole.StaticText;
            }
        }
    }
}
