using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using Otaku_Millionaire_Hot_Seat.Show;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The opening of the show (the "Opening Screen" and "Enter Host" windows of the original, which look
    /// the same): the show's logo and one big button that carries out the next step - Enter Host, Introduce
    /// Contestants, First Player In, Show Level 1 Money Tree.
    /// </summary>
    public sealed class OpeningPage : HostPage
    {
        private readonly Button _step;

        /// <summary>Creates the page with the logo and the button where the original has them.</summary>
        public OpeningPage()
        {
            Surface.Place(new LogoPicture(), 45, 50, 872, 619);
            _step = AddButton("Enter Host", 962, 50, 266, 619, 27.75f, OnStepClick);
        }

        /// <summary>The keyboard belongs on the button of the next step.</summary>
        public override Control KeyboardHome
        {
            get { return _step; }
        }

        /// <summary>Shows the caption of the next step on the button and whether it can be clicked now.</summary>
        public override void Render(HostView host, PlayerView player)
        {
            if (host == null)
            {
                return;
            }

            SetText(_step, host.StepCaption);
            SetEnabled(_step, host.StepEnabled);
        }

        private void OnStepClick(object sender, EventArgs e)
        {
            Advance();
        }

        /// <summary>
        /// The show's logo, stretched to its box as the picture boxes of the original stretch it, but scaled
        /// smoothly: the logo is stored 3840 pixels wide and a plain picture box would show it jagged.
        /// </summary>
        /// <remarks>
        /// The picture at the size of the box is prepared once and kept. Preparing it takes a moment, so
        /// while the window is being dragged to a new size the kept picture is stretched instead and the
        /// sharp one is made when the size has settled.
        /// </remarks>
        internal sealed class LogoPicture : Control
        {
            /// <summary>The sharp picture is made this long after the last change of size in a series.</summary>
            private const int SettleMilliseconds = 150;

            /// <summary>Changes of size that follow each other faster than this count as one series (a drag).</summary>
            private const int SeriesMilliseconds = 400;

            // The logo as stored in the program. Loaded once and shared by every logo picture; given back
            // when the last one is disposed. Only ever touched on the user interface thread.
            private static Bitmap _source;
            private static bool _sourceMissing;
            private static int _users;

            private readonly Timer _settle;
            private Bitmap _scaled;
            private Size _failedSize;
            private bool _sizedBefore;
            private bool _inSeries;
            private int _lastSized;
            private bool _released;

            /// <summary>Creates an empty box; the logo appears when the box is first painted.</summary>
            public LogoPicture()
            {
                SetStyle(
                    ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,
                    true);
                SetStyle(ControlStyles.Selectable, false);
                TabStop = false;
                BackColor = Palette.Surface;
                _settle = new Timer { Interval = SettleMilliseconds };
                _settle.Tick += OnSettled;
                _users++;
            }

            protected override void OnSizeChanged(EventArgs e)
            {
                int now = Environment.TickCount;
                _inSeries = _sizedBefore && unchecked(now - _lastSized) < SeriesMilliseconds;
                _lastSized = now;
                _sizedBefore = true;
                base.OnSizeChanged(e);
            }

            protected override void OnBackColorChanged(EventArgs e)
            {
                base.OnBackColorChanged(e);
                DropScaled();
                _failedSize = Size.Empty;
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Size size = ClientSize;
                if (size.Width <= 0 || size.Height <= 0)
                {
                    return;
                }

                if ((_scaled == null || _scaled.Size != size) && size != _failedSize)
                {
                    if (_scaled == null || !_inSeries)
                    {
                        _settle.Stop();
                        Rebuild(size);
                    }
                    else
                    {
                        // In the middle of a drag: make do with the picture we have and sharpen it later.
                        _settle.Stop();
                        _settle.Start();
                    }
                }

                if (_scaled == null)
                {
                    return;
                }

                try
                {
                    var box = new Rectangle(Point.Empty, size);
                    e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    if (_scaled.Size == size)
                    {
                        // Pixel for pixel, whatever resolution Windows has written into the picture.
                        e.Graphics.CompositingMode = CompositingMode.SourceCopy;
                        e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    }
                    else
                    {
                        e.Graphics.InterpolationMode = InterpolationMode.Bilinear;
                    }

                    e.Graphics.DrawImage(_scaled, box, 0, 0, _scaled.Width, _scaled.Height, GraphicsUnit.Pixel);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException
                                           || ex is System.Runtime.InteropServices.ExternalException)
                {
                    // A picture that cannot be drawn leaves its box empty; the show goes on.
                }
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && !_released)
                {
                    _released = true;
                    _settle.Stop();
                    _settle.Tick -= OnSettled;
                    _settle.Dispose();
                    DropScaled();
                    _users--;
                    if (_users <= 0)
                    {
                        _users = 0;
                        if (_source != null)
                        {
                            _source.Dispose();
                            _source = null;
                        }
                    }
                }

                base.Dispose(disposing);
            }

            private static Bitmap Source
            {
                get
                {
                    if (_source == null && !_sourceMissing)
                    {
                        try
                        {
                            _source = Properties.Resources.Logo;
                        }
                        catch (Exception)
                        {
                            // Without its logo the program is still usable: the box stays empty.
                            _source = null;
                        }

                        _sourceMissing = _source == null;
                    }

                    return _source;
                }
            }

            private void OnSettled(object sender, EventArgs e)
            {
                _settle.Stop();
                if (_released || IsDisposed)
                {
                    return;
                }

                _inSeries = false;
                Size size = ClientSize;
                if (size.Width > 0 && size.Height > 0 && size != _failedSize
                    && (_scaled == null || _scaled.Size != size))
                {
                    Rebuild(size);
                    Invalidate();
                }
            }

            /// <summary>Makes the logo at exactly the size of the box, as smooth as Windows can scale it.</summary>
            private void Rebuild(Size size)
            {
                Bitmap fresh = null;
                Bitmap source = Source;
                if (source != null)
                {
                    try
                    {
                        fresh = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                        using (Graphics graphics = Graphics.FromImage(fresh))
                        using (var attributes = new ImageAttributes())
                        {
                            graphics.Clear(BackColor);
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.CompositingQuality = CompositingQuality.HighQuality;

                            // Without this the outermost pixels are mixed with nothing and come out pale.
                            attributes.SetWrapMode(WrapMode.TileFlipXY);
                            graphics.DrawImage(
                                source,
                                new Rectangle(0, 0, size.Width, size.Height),
                                0,
                                0,
                                source.Width,
                                source.Height,
                                GraphicsUnit.Pixel,
                                attributes);
                        }
                    }
                    catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException
                                               || ex is OutOfMemoryException
                                               || ex is System.Runtime.InteropServices.ExternalException)
                    {
                        if (fresh != null)
                        {
                            fresh.Dispose();
                            fresh = null;
                        }
                    }
                }

                if (fresh == null)
                {
                    // Keep what there is (it is stretched meanwhile) and do not try this size again.
                    _failedSize = size;
                    return;
                }

                _failedSize = Size.Empty;
                DropScaled();
                _scaled = fresh;
            }

            private void DropScaled()
            {
                if (_scaled != null)
                {
                    _scaled.Dispose();
                    _scaled = null;
                }
            }
        }
    }
}
