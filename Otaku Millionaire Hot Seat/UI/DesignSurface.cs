using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// A panel whose controls are laid out on the 1264 x 681 surface of the original game's windows and are
    /// scaled, text included, to whatever size the panel has. The proportions never change: when the panel is
    /// wider or taller than the surface the content is centred.
    /// </summary>
    /// <remarks>
    /// Add a control with <see cref="Place{T}"/>, giving its position on the 1264 x 681 surface and its font
    /// size in points as in the original Designer files. Never set Location, Size or Font of such a control
    /// directly: the next resize would put the surface's values back. Use <see cref="Place{T}"/> again,
    /// <see cref="MoveTo"/> or <see cref="SetFont"/> instead.
    /// </remarks>
    public class DesignSurface : Panel
    {
        /// <summary>Width of the design surface (the client width of the original windows).</summary>
        public const int DesignWidth = 1264;

        /// <summary>Height of the design surface (the client height of the original windows).</summary>
        public const int DesignHeight = 681;

        /// <summary>The font of the original game.</summary>
        public const string FontName = "Microsoft Sans Serif";

        /// <summary>Pixels per point on the design surface (96 dots per inch).</summary>
        public const float PixelsPerPoint = 96f / 72f;

        private const float MinimumFactor = 0.2f;

        private sealed class Slot
        {
            public Rectangle Bounds;
            public bool AutoSized;
            public float Points;
            public FontStyle Style;
        }

        private readonly Dictionary<Control, Slot> _slots = new Dictionary<Control, Slot>();
        private Dictionary<long, Font> _fonts = new Dictionary<long, Font>();
        private float _factor = 1f;
        private Point _origin;
        private bool _arranging;

        /// <summary>Creates an empty surface.</summary>
        public DesignSurface()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw,
                true);
            Margin = Padding.Empty;
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
        }

        /// <summary>Raised after the scale changed, when every placed control already has its new size.</summary>
        public event EventHandler FactorChanged;

        /// <summary>Current scale: device pixels per design pixel.</summary>
        public float Factor
        {
            get { return _factor; }
        }

        /// <summary>Where the top left corner of the design surface is inside the panel, in device pixels.</summary>
        public Point Origin
        {
            get { return _origin; }
        }

        /// <summary>
        /// Adds the control to the surface (if it is not on it yet) at a position given in design pixels.
        /// Pass a width or a height of 0 for a control that sizes itself (an AutoSize label): only its
        /// position is then managed. With <paramref name="points"/> above 0 the control's font is managed
        /// too, in the game's font at that size. Call it again to move or resize a control.
        /// </summary>
        public T Place<T>(T control, int x, int y, int width, int height, float points = 0f, FontStyle style = FontStyle.Regular)
            where T : Control
        {
            if (control == null)
            {
                throw new ArgumentNullException("control");
            }

            Slot slot;
            if (!_slots.TryGetValue(control, out slot))
            {
                slot = new Slot();
                _slots.Add(control, slot);
            }

            slot.Bounds = new Rectangle(x, y, Math.Max(0, width), Math.Max(0, height));
            slot.AutoSized = width <= 0 || height <= 0;
            if (points > 0f)
            {
                slot.Points = points;
                slot.Style = style;
            }

            if (control.Parent != this)
            {
                Controls.Add(control);
            }

            Apply(control, slot);
            return control;
        }

        /// <summary>Moves a placed control to another design position, keeping its design size.</summary>
        public void MoveTo(Control control, int x, int y)
        {
            Slot slot;
            if (control != null && _slots.TryGetValue(control, out slot))
            {
                slot.Bounds = new Rectangle(x, y, slot.Bounds.Width, slot.Bounds.Height);
                Apply(control, slot);
            }
        }

        /// <summary>Changes the design font size (in points) and style of a placed control.</summary>
        public void SetFont(Control control, float points, FontStyle style = FontStyle.Regular)
        {
            Slot slot;
            if (control != null && points > 0f && _slots.TryGetValue(control, out slot)
                && (Math.Abs(slot.Points - points) > 0.001f || slot.Style != style))
            {
                slot.Points = points;
                slot.Style = style;
                Apply(control, slot);
            }
        }

        /// <summary>The design position of a placed control (width and height 0 for one that sizes itself).</summary>
        public Rectangle DesignBounds(Control control)
        {
            Slot slot;
            return control != null && _slots.TryGetValue(control, out slot) ? slot.Bounds : Rectangle.Empty;
        }

        /// <summary>The design font size of a placed control in points, or 0 when its font is not managed.</summary>
        public float DesignPoints(Control control)
        {
            Slot slot;
            return control != null && _slots.TryGetValue(control, out slot) ? slot.Points : 0f;
        }

        /// <summary>
        /// The game's font at a design size, scaled to the current size of the panel. The font belongs to the
        /// surface: do not dispose it, and fetch it again after <see cref="FactorChanged"/>.
        /// </summary>
        public Font FontFor(float points, FontStyle style = FontStyle.Regular)
        {
            long key = ((long)Math.Round(points * 100f) << 8) | (uint)style;
            Font font;
            if (!_fonts.TryGetValue(key, out font))
            {
                float pixels = Math.Max(1f, points * PixelsPerPoint * _factor);
                font = new Font(FontName, pixels, style, GraphicsUnit.Pixel);
                _fonts.Add(key, font);
            }

            return font;
        }

        /// <summary>Converts a rectangle on the design surface to device pixels inside the panel.</summary>
        public Rectangle ToDevice(Rectangle design)
        {
            int left = _origin.X + (int)Math.Round(design.Left * _factor);
            int top = _origin.Y + (int)Math.Round(design.Top * _factor);
            int right = _origin.X + (int)Math.Round(design.Right * _factor);
            int bottom = _origin.Y + (int)Math.Round(design.Bottom * _factor);
            return Rectangle.FromLTRB(left, top, Math.Max(left + 1, right), Math.Max(top + 1, bottom));
        }

        /// <summary>Converts a length on the design surface to device pixels.</summary>
        public int ToDevice(int designLength)
        {
            return (int)Math.Round(designLength * _factor);
        }

        /// <summary>Converts a point inside the panel to design pixels.</summary>
        public Point ToDesign(Point device)
        {
            return new Point(
                (int)Math.Round((device.X - _origin.X) / _factor),
                (int)Math.Round((device.Y - _origin.Y) / _factor));
        }

        /// <summary>Children are positioned by this class, never by the form's automatic scaling.</summary>
        protected override bool ScaleChildren
        {
            get { return false; }
        }

        /// <summary>Lays the controls out again for the panel's new size.</summary>
        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            Arrange();
        }

        /// <summary>Lays the controls out once the panel has its window.</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Arrange();
        }

        /// <summary>Forgets the place of a control that was taken off the surface.</summary>
        protected override void OnControlRemoved(ControlEventArgs e)
        {
            base.OnControlRemoved(e);
            if (e.Control != null)
            {
                _slots.Remove(e.Control);
            }
        }

        /// <summary>Releases the fonts the surface made.</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (Font font in _fonts.Values)
                {
                    font.Dispose();
                }

                _fonts.Clear();
                _slots.Clear();
            }

            base.Dispose(disposing);
        }

        private void Arrange()
        {
            Size client = ClientSize;
            if (_arranging || client.Width <= 0 || client.Height <= 0)
            {
                return;
            }

            float factor = Math.Min(client.Width / (float)DesignWidth, client.Height / (float)DesignHeight);
            if (factor < MinimumFactor)
            {
                factor = MinimumFactor;
            }

            var origin = new Point(
                Math.Max(0, (int)Math.Round((client.Width - DesignWidth * factor) / 2f)),
                Math.Max(0, (int)Math.Round((client.Height - DesignHeight * factor) / 2f)));
            bool factorChanged = Math.Abs(factor - _factor) > 0.0005f;
            if (!factorChanged && origin == _origin)
            {
                return;
            }

            _arranging = true;
            SuspendLayout();
            try
            {
                Dictionary<long, Font> retired = null;
                if (factorChanged)
                {
                    retired = _fonts;
                    _fonts = new Dictionary<long, Font>();
                }

                _factor = factor;
                _origin = origin;
                foreach (KeyValuePair<Control, Slot> pair in _slots)
                {
                    Apply(pair.Key, pair.Value);
                }

                if (retired != null)
                {
                    foreach (Font font in retired.Values)
                    {
                        font.Dispose();
                    }
                }
            }
            finally
            {
                ResumeLayout(true);
                _arranging = false;
            }

            if (factorChanged)
            {
                EventHandler handler = FactorChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }

            Invalidate();
        }

        private void Apply(Control control, Slot slot)
        {
            if (slot.Points > 0f)
            {
                Font font = FontFor(slot.Points, slot.Style);
                if (!ReferenceEquals(control.Font, font))
                {
                    control.Font = font;
                }
            }

            Rectangle device = ToDevice(slot.Bounds);
            if (slot.AutoSized)
            {
                if (control.Location != device.Location)
                {
                    control.Location = device.Location;
                }
            }
            else if (control.Bounds != device)
            {
                control.Bounds = device;
            }
        }
    }
}
