using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The window the contestants and the audience see, normally full screen on a projector or a TV. It
    /// holds one <see cref="PlayerCanvas"/> and nothing else.
    /// </summary>
    /// <remarks>
    /// The host works on another window with the mouse, so this window never takes the keyboard away from
    /// it: it opens, changes its picture, goes full screen and moves to another display without becoming
    /// the active window. F11 or a double click switches full screen on and off, Esc leaves it. Closing the
    /// window only hides it, unless <see cref="ClosingAllowed"/> is set.
    /// <para>
    /// While a show runs and the window is full screen on a display of its own (see
    /// <see cref="HoldsDisplay"/>), it is what the audience sees and is not to be disturbed by a slip of
    /// the hand: it stays in front of the host's window on its display, a click on it does nothing and
    /// does not take the keyboard away from the host's window, and neither a double click nor Esc takes
    /// it out of full screen. F11 and the menu of the host's window still do.
    /// </para>
    /// </remarks>
    public sealed class PlayerScreenForm : Form
    {
        private const int DisplayChangeMessage = 0x007E;
        private const int CloseMessage = 0x0010;
        private const int MouseActivateMessage = 0x0021;

        /// <summary>Answer to <see cref="MouseActivateMessage"/>: the click does not make the window active and is dropped.</summary>
        private const int NotActiveAndNoClick = 4;
        private const int ShowNoActivate = 4;
        private const uint KeepPlaceAndFocus = 0x0001 | 0x0002 | 0x0010 | 0x0200;   // no size, no move, no activate, no owner z-order
        private const long KeyRepeat = 0x40000000L;
        private const int WatchInterval = 500;

        /// <summary>A window of this program is on the same display when this much of it is there.</summary>
        private const int SharedPixels = 32;

        private static readonly IntPtr InFrontOfAll = new IntPtr(-1);
        private static readonly IntPtr NotInFrontOfAll = new IntPtr(-2);
        private static readonly Size SmallestSize = new Size(320, 180);

        private readonly PlayerCanvas _canvas;
        private readonly Timer _watch;
        private bool _fullScreen;
        private bool _closingAllowed;
        private bool _closeRequest;         // a request to close this window is being dealt with
        private bool _inFront;              // the window is kept above every other window
        private bool _placing;              // this class is moving the window itself
        private bool _refitWaiting;
        private bool _watchGone;            // the timer was disposed
        private bool _wasMaximized;         // before full screen
        private Rectangle _windowBounds;    // where the window was before full screen
        private Form _coveredBy;            // see CoveredBy

        /// <summary>Creates the window. It shows the logo until <see cref="Render"/> is called.</summary>
        public PlayerScreenForm()
        {
            Text = "Player Screen";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = SmallestSize;

            _canvas = new PlayerCanvas { Dock = DockStyle.Fill };
            _canvas.MouseDoubleClick += OnCanvasDoubleClick;
            Controls.Add(_canvas);

            _watch = new Timer { Interval = WatchInterval };
            _watch.Tick += OnWatchTick;

            PlaceAtStart();
        }

        /// <summary>Raised when the window entered or left full screen.</summary>
        public event EventHandler FullScreenChanged;

        /// <summary>Raised when <see cref="CoveredBy"/> has changed.</summary>
        internal event EventHandler CoveredByChanged;

        /// <summary>The host's window. While the show holds this window's display, it does not give way to that one.</summary>
        internal Form HostWindow { get; set; }

        /// <summary>
        /// Asked whenever it matters: true while a show is running and this window is on a display
        /// other than the one the host's window belongs on. Null (the default) and false leave the
        /// window as it is outside a show.
        /// </summary>
        internal Func<bool> HoldsDisplay { get; set; }

        /// <summary>
        /// While the show holds this window's display: another window of the program (the help,
        /// About) that lies on that display, so that this window has gone behind it. Null otherwise.
        /// </summary>
        internal Form CoveredBy
        {
            get { return _coveredBy; }
        }

        /// <summary>
        /// True when two rectangles overlap by more than a sliver: a window with these bounds counts
        /// as being on a display with those bounds.
        /// </summary>
        internal static bool SharesDisplay(Rectangle window, Rectangle display)
        {
            Rectangle shared = Rectangle.Intersect(window, display);
            return shared.Width > SharedPixels && shared.Height > SharedPixels;
        }

        /// <summary>
        /// True while the window covers the whole display it is on, without a border and in front of the
        /// taskbar. Setting it does not make the window the active one.
        /// </summary>
        public bool FullScreen
        {
            get
            {
                return _fullScreen;
            }

            set
            {
                if (_fullScreen == value || IsDisposed)
                {
                    return;
                }

                if (value)
                {
                    EnterFullScreen();
                }
                else
                {
                    LeaveFullScreen();
                }

                EventHandler handler = FullScreenChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
        }

        /// <summary>
        /// False (the default): the close box and Alt+F4 only hide the window, so that the players' screen
        /// cannot be lost in the middle of a show. True: the window really closes.
        /// </summary>
        public bool ClosingAllowed
        {
            get { return _closingAllowed; }
            set { _closingAllowed = value; }
        }

        /// <summary>
        /// Shows a new state of the Player Screen. Only what changed is painted again, the window is never
        /// made the active one, and calling this many times a second is fine.
        /// </summary>
        /// <param name="view">What to show; null shows the logo.</param>
        public void Render(PlayerView view)
        {
            if (IsDisposed || _canvas.IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<PlayerView>(Render), view);
                }
                catch (InvalidOperationException)
                {
                    // The window was closed in the meantime.
                }

                return;
            }

            _canvas.View = view;
        }

        /// <summary>
        /// Moves the window to the next display. A full-screen window fills that display; a normal window
        /// takes the same place on it, scaled to its size. Does nothing when there is only one display.
        /// </summary>
        public void MoveToNextDisplay()
        {
            if (IsDisposed)
            {
                return;
            }

            Screen[] displays = Screen.AllScreens;
            if (displays.Length < 2)
            {
                return;
            }

            Screen here = CurrentDisplay();
            Screen next = displays[(Array.IndexOf(displays, here) + 1) % displays.Length];
            if (next.Equals(here))
            {
                return;
            }

            if (!IsHandleCreated)
            {
                StartPosition = FormStartPosition.Manual;
            }

            _placing = true;
            try
            {
                if (_fullScreen)
                {
                    Bounds = next.Bounds;
                }
                else
                {
                    FormWindowState state = WindowState;
                    Rectangle window = state == FormWindowState.Normal ? Bounds : RestoreBounds;
                    if (state == FormWindowState.Maximized)
                    {
                        ShowNormalSize();
                    }

                    Bounds = MapBounds(window, here.WorkingArea, next.WorkingArea, MinimumSize);
                    if (state == FormWindowState.Maximized && CanTakeFocus)
                    {
                        WindowState = FormWindowState.Maximized;
                    }
                }
            }
            finally
            {
                _placing = false;
            }

            if (_fullScreen)
            {
                Refit();
            }
        }

        /// <summary>
        /// Where a window goes when it moves from one display to another: the same place and the same share
        /// of the display, with its proportions kept, and completely on the new display.
        /// </summary>
        /// <param name="window">The window's bounds now.</param>
        /// <param name="from">The usable area of the display it is on.</param>
        /// <param name="to">The usable area of the display it moves to.</param>
        /// <param name="smallest">The smallest size the window may have.</param>
        internal static Rectangle MapBounds(Rectangle window, Rectangle from, Rectangle to, Size smallest)
        {
            if (from.Width <= 0 || from.Height <= 0 || to.Width <= 0 || to.Height <= 0 || window.Width <= 0 || window.Height <= 0)
            {
                return window;
            }

            // The same share of the display's area, so that moving on and back again gives the old size;
            // smaller only when the window would not fit.
            double scale = Math.Sqrt(((double)to.Width * to.Height) / ((double)from.Width * from.Height));
            scale = Math.Min(scale, Math.Min(to.Width / (double)window.Width, to.Height / (double)window.Height));
            int width = Math.Min(to.Width, Math.Max(smallest.Width, (int)Math.Round(window.Width * scale)));
            int height = Math.Min(to.Height, Math.Max(smallest.Height, (int)Math.Round(window.Height * scale)));
            double centreX = (window.Left + window.Width / 2.0 - from.Left) / from.Width;
            double centreY = (window.Top + window.Height / 2.0 - from.Top) / from.Height;
            int left = (int)Math.Round(to.Left + centreX * to.Width - width / 2.0);
            int top = (int)Math.Round(to.Top + centreY * to.Height - height / 2.0);
            return new Rectangle(
                Math.Max(to.Left, Math.Min(left, to.Right - width)),
                Math.Max(to.Top, Math.Min(top, to.Bottom - height)),
                width,
                height);
        }

        /// <summary>
        /// The bounds of a window, moved onto a display when so little of it would be there that it could
        /// not be found or taken hold of.
        /// </summary>
        /// <param name="window">The bounds the window should get.</param>
        /// <param name="area">The usable area of the display it belongs to.</param>
        internal static Rectangle KeepInReach(Rectangle window, Rectangle area)
        {
            Rectangle seen = Rectangle.Intersect(window, area);
            if (seen.Width >= Math.Min(window.Width, 120) && seen.Height >= Math.Min(window.Height, 60) && window.Top >= area.Top - 16)
            {
                return window;
            }

            int width = Math.Min(window.Width, area.Width);
            int height = Math.Min(window.Height, area.Height);
            return new Rectangle(
                Math.Max(area.Left, Math.Min(window.Left, area.Right - width)),
                Math.Max(area.Top, Math.Min(window.Top, area.Bottom - height)),
                width,
                height);
        }

        /// <inheritdoc />
        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        /// <inheritdoc />
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool repeated = (msg.LParam.ToInt64() & KeyRepeat) != 0;
            if (keyData == Keys.F11)
            {
                if (!repeated)
                {
                    FullScreen = !FullScreen;
                }

                return true;
            }

            if (keyData == Keys.Escape && _fullScreen)
            {
                // Not in the middle of a show: F11 is the key for that.
                if (!repeated && !HeldForShow)
                {
                    FullScreen = false;
                }

                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <inheritdoc />
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);

            // What is asked of this window alone is turned into hiding: its close box, Alt+F4, and a
            // request to close that another program sends to it (Windows Forms calls that "Task
            // Manager", or names no reason). Closed for good, the window could not be opened again
            // until the program is restarted - in the middle of a show. The program ending, Windows
            // shutting down and the owner of this window closing go ahead.
            // The same goes for "Windows is shutting down" when it comes with a request to close:
            // Windows itself does not ask that way when it shuts down, but once a shutdown was begun
            // and called off, Windows Forms goes on giving that reason for every later request.
            bool askedOfThisWindow = e.CloseReason == CloseReason.UserClosing
                                     || e.CloseReason == CloseReason.TaskManagerClosing
                                     || e.CloseReason == CloseReason.None
                                     || (e.CloseReason == CloseReason.WindowsShutDown && _closeRequest);
            if (!_closingAllowed && askedOfThisWindow)
            {
                e.Cancel = true;
                Hide();
            }
        }

        /// <inheritdoc />
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateWatch();
            if (!Visible)
            {
                // Nobody is dragging the border of a window that is not there.
                _canvas.Hurried = false;
            }
            else if (_fullScreen)
            {
                RefitSoon();
            }
        }

        /// <inheritdoc />
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _inFront = false;
        }

        /// <inheritdoc />
        protected override void OnResizeBegin(EventArgs e)
        {
            base.OnResizeBegin(e);

            // The border is being dragged: the picture has to keep up with the mouse.
            _canvas.Hurried = true;
        }

        /// <inheritdoc />
        protected override void OnResizeEnd(EventArgs e)
        {
            base.OnResizeEnd(e);
            _canvas.Hurried = false;
        }

        /// <inheritdoc />
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            // Windows offers a new size when the window comes onto a display with another scale. A window
            // that fills its display, or that this class is placing right now, must not take it.
            if (_fullScreen || _placing)
            {
                e.Cancel = true;
            }

            base.OnDpiChanged(e);
            if (_fullScreen)
            {
                RefitSoon();
            }
        }

        /// <inheritdoc />
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == CloseMessage)
            {
                // A request to close this window (see OnFormClosing).
                bool before = _closeRequest;
                _closeRequest = true;
                try
                {
                    base.WndProc(ref m);
                }
                finally
                {
                    _closeRequest = before;
                }

                return;
            }

            if (m.Msg == MouseActivateMessage && HeldForShow)
            {
                // A click on the audience's screen in the middle of a show: the keyboard stays with
                // the host's window, and the click does nothing here.
                m.Result = new IntPtr(NotActiveAndNoClick);
                return;
            }

            base.WndProc(ref m);
            UnknownMenuKeys.Answer(ref m);
            if (m.Msg == DisplayChangeMessage && _fullScreen)
            {
                // A display was added, removed or changed its size.
                RefitSoon();
            }
        }

        /// <summary>
        /// A click on this window while the vote entry or a question is open in front of it is answered
        /// without the Windows warning tone (see <see cref="BlockedClicks"/>).
        /// </summary>
        protected override void DefWndProc(ref Message m)
        {
            if (!BlockedClicks.Handle(ref m))
            {
                base.DefWndProc(ref m);
            }
        }

        /// <inheritdoc />
        protected override void Dispose(bool disposing)
        {
            if (disposing && _watch != null && !_watchGone)
            {
                _watchGone = true;
                _watch.Stop();
                _watch.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// True when making this window the active one takes nothing away from another window: it is
        /// active already, or it is not on screen.
        /// </summary>
        private bool CanTakeFocus
        {
            get { return !Visible || ActiveForm == this; }
        }

        /// <summary>About half the display wide, in the proportions of the picture, in the top right corner.</summary>
        private void PlaceAtStart()
        {
            Screen display = Screen.PrimaryScreen;
            Rectangle area = display != null ? display.WorkingArea : SystemInformation.WorkingArea;
            int width = Math.Max(SmallestSize.Width, area.Width / 2);
            int height = (int)Math.Round(width * (DesignSurface.DesignHeight / (double)DesignSurface.DesignWidth));
            int tallest = area.Height * 3 / 4;
            if (height > tallest && tallest >= SmallestSize.Height)
            {
                height = tallest;
                width = (int)Math.Round(height * (DesignSurface.DesignWidth / (double)DesignSurface.DesignHeight));
            }

            ClientSize = new Size(width, height);
            int margin = Math.Max(8, area.Width / 100);
            Location = new Point(
                Math.Max(area.Left, area.Right - Width - margin),
                Math.Min(area.Top + margin, Math.Max(area.Top, area.Bottom - Height)));
        }

        /// <summary>The display the window is on; for a minimized window, the display it comes back to.</summary>
        private Screen CurrentDisplay()
        {
            if (!IsHandleCreated)
            {
                return Screen.FromRectangle(Bounds);
            }

            return WindowState == FormWindowState.Minimized
                ? Screen.FromRectangle(RestoreBounds)
                : Screen.FromHandle(Handle);
        }

        private void EnterFullScreen()
        {
            FormWindowState state = WindowState;
            _wasMaximized = state == FormWindowState.Maximized;
            _windowBounds = state == FormWindowState.Normal ? Bounds : RestoreBounds;
            _fullScreen = true;

            // What the audience sees is never drawn in a hurry, whatever was going on before.
            _canvas.Hurried = false;

            if (!IsHandleCreated)
            {
                // Or the window would open where Windows likes instead of on the display chosen here.
                StartPosition = FormStartPosition.Manual;
            }

            _placing = true;
            try
            {
                ShowNormalSize();
            }
            finally
            {
                _placing = false;
            }

            Refit();
            _canvas.PointerHidden = true;
            UpdateWatch();
        }

        private void LeaveFullScreen()
        {
            _fullScreen = false;

            // Back to where the window was, but on the display it is on now.
            Screen here = CurrentDisplay();
            Screen before = Screen.FromRectangle(_windowBounds);
            Rectangle bounds = before.Equals(here)
                ? _windowBounds
                : MapBounds(_windowBounds, before.WorkingArea, here.WorkingArea, MinimumSize);
            bounds = KeepInReach(bounds, here.WorkingArea);

            _placing = true;
            try
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                Bounds = bounds;
                if (_wasMaximized && CanTakeFocus)
                {
                    WindowState = FormWindowState.Maximized;
                }
            }
            finally
            {
                _placing = false;
            }

            _canvas.PointerHidden = false;
            UpdateFront();
            UpdateWatch();
        }

        /// <summary>
        /// Puts a full-screen window exactly over the display it is on, again if need be: after it was
        /// shown, after a display was added or removed, after Windows moved it.
        /// </summary>
        private void Refit()
        {
            if (!_fullScreen || _placing || IsDisposed)
            {
                return;
            }

            if (WindowState == FormWindowState.Minimized)
            {
                return;     // put aside on purpose: it stays there
            }

            _placing = true;
            try
            {
                ShowNormalSize();
                if (FormBorderStyle != FormBorderStyle.None)
                {
                    FormBorderStyle = FormBorderStyle.None;
                }

                Rectangle display = CurrentDisplay().Bounds;
                if (Bounds != display)
                {
                    Bounds = display;
                }
            }
            finally
            {
                _placing = false;
            }

            UpdateFront();
        }

        private void RefitSoon()
        {
            if (_refitWaiting || !IsHandleCreated)
            {
                return;
            }

            _refitWaiting = true;
            try
            {
                BeginInvoke(new MethodInvoker(RefitNow));
            }
            catch (InvalidOperationException)
            {
                _refitWaiting = false;
            }
        }

        private void RefitNow()
        {
            _refitWaiting = false;
            Refit();
        }

        /// <summary>
        /// Takes the window out of the maximized or minimized state, without making it the active window
        /// when it is on screen.
        /// </summary>
        private void ShowNormalSize()
        {
            if (WindowState == FormWindowState.Normal)
            {
                return;
            }

            if (IsHandleCreated && Visible)
            {
                ShowWindow(Handle, ShowNoActivate);
            }

            if (WindowState != FormWindowState.Normal)
            {
                WindowState = FormWindowState.Normal;
            }
        }

        /// <summary>
        /// True while a show is running and this window is full screen on a display of its own: one of
        /// two or more, and not the one the host's window belongs on (<see cref="HoldsDisplay"/>).
        /// </summary>
        private bool HeldForShow
        {
            get
            {
                Func<bool> holds = HoldsDisplay;
                if (!_fullScreen || holds == null || IsDisposed || !IsHandleCreated || Screen.AllScreens.Length < 2)
                {
                    return false;
                }

                try
                {
                    return holds();
                }
                catch (Exception)
                {
                    // Whatever is wrong with the question, the window is as it is outside a show.
                    return false;
                }
            }
        }

        /// <summary>
        /// Keeps a full-screen window in front of everything, the taskbar included, as long as it has a
        /// display to itself. With a single display, or while another window of this program is on the
        /// same display, it behaves like any other window, so that the host can always get back to the
        /// host's screen.
        /// <para>
        /// While the show holds the display (<see cref="HeldForShow"/>) the host's window is no such
        /// neighbour: this window stays in front of it, and the host's window, which belongs on
        /// another display, is put back there by itself. The other windows of the program are given
        /// way to as ever, and <see cref="CoveredBy"/> names the one that is.
        /// </para>
        /// </summary>
        private void UpdateFront()
        {
            if (!IsHandleCreated)
            {
                _inFront = false;
                return;
            }

            Form neighbour = null;
            Form notCounted = null;
            bool held = false;
            bool front = _fullScreen
                         && Visible
                         && WindowState != FormWindowState.Minimized
                         && Screen.AllScreens.Length > 1;
            if (front)
            {
                held = HeldForShow;
                notCounted = held ? HostWindow : null;
                neighbour = NeighbourOnDisplay(notCounted);
                front = neighbour == null;
            }

            NoteCoveredBy(held ? neighbour : null);

            if (front)
            {
                // Said again on every check: it puts the window back in front of a taskbar that came forward.
                SetWindowPos(Handle, InFrontOfAll, 0, 0, 0, 0, KeepPlaceAndFocus);
                _inFront = true;
            }
            else if (_inFront)
            {
                _inFront = false;
                SetWindowPos(Handle, NotInFrontOfAll, 0, 0, 0, 0, KeepPlaceAndFocus);

                // A window of this program that shares the display now (it was moved here, or the other
                // display was taken away) was behind until now: let it come forward.
                if (neighbour == null && Visible)
                {
                    neighbour = NeighbourOnDisplay(notCounted);
                }

                if (neighbour != null && neighbour.IsHandleCreated)
                {
                    SetWindowPos(Handle, neighbour.Handle, 0, 0, 0, 0, KeepPlaceAndFocus);
                }
            }
        }

        /// <summary>Another window of this program that is on the same display, or null.</summary>
        /// <param name="notCounted">A window that is not looked at, or null.</param>
        private Form NeighbourOnDisplay(Form notCounted)
        {
            Rectangle display = CurrentDisplay().Bounds;
            foreach (Form form in Application.OpenForms)
            {
                if (form == this || form == notCounted || form.IsDisposed || !form.Visible || form.WindowState == FormWindowState.Minimized)
                {
                    continue;
                }

                if (SharesDisplay(form.Bounds, display))
                {
                    return form;
                }
            }

            return null;
        }

        private void NoteCoveredBy(Form window)
        {
            if (ReferenceEquals(window, _coveredBy))
            {
                return;
            }

            _coveredBy = window;
            EventHandler handler = CoveredByChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void UpdateWatch()
        {
            // A timer that is switched on after it was disposed would start again.
            if (_watch != null && !_watchGone)
            {
                _watch.Enabled = _fullScreen && Visible;
            }
        }

        private void OnWatchTick(object sender, EventArgs e)
        {
            Refit();
        }

        private void OnCanvasDoubleClick(object sender, MouseEventArgs e)
        {
            // Not in the middle of a show (the window can be the active one all the same, chosen from
            // the taskbar or with Alt+Tab, and then takes its clicks).
            if (e.Button == MouseButtons.Left && !HeldForShow)
            {
                FullScreen = !FullScreen;
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindow(IntPtr window, int command);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
    }
}
