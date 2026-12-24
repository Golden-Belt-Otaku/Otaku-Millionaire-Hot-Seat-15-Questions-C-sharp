using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Otaku_Millionaire_Hot_Seat.UI
{
    /// <summary>
    /// The About box: the logo, the program's name, its version, the copyright line and the company, with an
    /// OK button. A small fixed dialog that opens in the middle of the window it belongs to.
    /// </summary>
    public sealed class AboutForm : Form
    {
        private const string DefaultProduct = "Otaku Millionaire Hot Seat";
        private const string DefaultCompany = "Golden Belt Otaku";

        // Sizes in pixels at 96 dots per inch; the dialog scales itself to the display it is on.
        private const int Edge = 9;
        private const int LogoWidth = 256;
        private const int LogoHeight = 144;
        private const int TextLeft = Edge + LogoWidth + 12;
        private const int TextWidth = 257;
        private const int LineHeight = 17;
        private const int LinePitch = 25;
        private const int ButtonWidth = 75;
        private const int ButtonHeight = 23;

        private bool _shown;

        /// <summary>Creates the dialog and fills it in from the program's own details.</summary>
        public AboutForm()
        {
            Assembly program = typeof(AboutForm).Assembly;
            string product = OrDefault(Product(program), DefaultProduct);
            string title = OrDefault(Title(program), product);
            Version version = program.GetName().Version;
            string copyright = Copyright(program);
            string company = OrDefault(Company(program), DefaultCompany);

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "About " + title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowIcon = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
            ClientSize = new Size(TextLeft + TextWidth + Edge, Edge + LogoHeight + Edge);

            var logo = new OpeningPage.LogoPicture { Bounds = new Rectangle(Edge, Edge, LogoWidth, LogoHeight) };
            Controls.Add(logo);
            AddLine(product, 0);
            AddLine("Version " + (version != null ? version.ToString() : string.Empty), 1);
            AddLine(copyright, 2);
            AddLine(company, 3);

            var ok = new Button
            {
                Text = "&OK",
                DialogResult = DialogResult.OK,
                UseVisualStyleBackColor = true,
                Bounds = new Rectangle(
                    TextLeft + TextWidth - ButtonWidth,
                    Edge + LogoHeight - ButtonHeight,
                    ButtonWidth,
                    ButtonHeight),
                TabIndex = 0
            };
            ok.Click += OnOkClick;
            Controls.Add(ok);
            AcceptButton = ok;
            CancelButton = ok;
            ResumeLayout(false);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            CenterOnOwner();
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

        /// <summary>Alt with a letter that no menu knows is answered without the Windows warning tone.</summary>
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            UnknownMenuKeys.Answer(ref m);
        }

        protected override void OnShown(EventArgs e)
        {
            _shown = true;
            base.OnShown(e);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            if (!_shown)
            {
                // Moving to the owner's display changed the size of the dialog: centre it again.
                CenterOnOwner();
            }
        }

        private static string OrDefault(string text, string fallback)
        {
            return string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();
        }

        private static string Product(Assembly program)
        {
            var attribute = (AssemblyProductAttribute)Attribute.GetCustomAttribute(program, typeof(AssemblyProductAttribute));
            return attribute != null ? attribute.Product : null;
        }

        private static string Title(Assembly program)
        {
            var attribute = (AssemblyTitleAttribute)Attribute.GetCustomAttribute(program, typeof(AssemblyTitleAttribute));
            return attribute != null ? attribute.Title : null;
        }

        private static string Copyright(Assembly program)
        {
            var attribute = (AssemblyCopyrightAttribute)Attribute.GetCustomAttribute(program, typeof(AssemblyCopyrightAttribute));
            return attribute != null && attribute.Copyright != null ? attribute.Copyright.Trim() : string.Empty;
        }

        private static string Company(Assembly program)
        {
            var attribute = (AssemblyCompanyAttribute)Attribute.GetCustomAttribute(program, typeof(AssemblyCompanyAttribute));
            return attribute != null ? attribute.Company : null;
        }

        private void AddLine(string text, int row)
        {
            Controls.Add(new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                Text = text ?? string.Empty,
                TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(TextLeft, Edge + row * LinePitch, TextWidth, LineHeight)
            });
        }

        private void OnOkClick(object sender, EventArgs e)
        {
            Close();
        }

        /// <summary>Puts the dialog in the middle of the window it belongs to, kept inside that window's display.</summary>
        private void CenterOnOwner()
        {
            Form owner = Owner;
            Rectangle limits;
            Rectangle anchor;
            if (owner != null && !owner.IsDisposed && owner.Visible && owner.WindowState != FormWindowState.Minimized)
            {
                anchor = owner.Bounds;
                limits = Screen.FromControl(owner).WorkingArea;
            }
            else
            {
                limits = Screen.FromPoint(Cursor.Position).WorkingArea;
                anchor = limits;
            }

            int x = anchor.Left + (anchor.Width - Width) / 2;
            int y = anchor.Top + (anchor.Height - Height) / 2;
            x = Math.Max(limits.Left, Math.Min(x, limits.Right - Width));
            y = Math.Max(limits.Top, Math.Min(y, limits.Bottom - Height));
            Location = new Point(x, y);
        }
    }
}
