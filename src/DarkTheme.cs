using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VernierDNS
{
    public static class DarkTheme
    {
        public static bool IsDark { get; private set; }

        public static string CurrentThemeName
        {
            get { return IsDark ? "Dark" : "Light"; }
        }

        public static Color BgRoot { get; private set; }
        public static Color BgCard { get; private set; }
        public static Color BgCardAlt { get; private set; }
        public static Color BgRowAlt { get; private set; }
        public static Color BgHover { get; private set; }
        public static Color BgActiveRow { get; private set; }
        public static Color BgErrorBanner { get; private set; }
        public static Color BgDisabled { get; private set; }
        public static Color Border { get; private set; }
        public static Color BorderSubtle { get; private set; }
        public static Color TextPrimary { get; private set; }
        public static Color TextSecondary { get; private set; }
        public static Color TextMuted { get; private set; }
        public static Color Accent { get; private set; }
        public static Color AccentHover { get; private set; }
        public static Color AccentText { get; private set; }
        public static Color AccentTextOnSurface { get; private set; }
        public static Color FocusRing { get; private set; }
        public static Color Success { get; private set; }
        public static Color SuccessFill { get; private set; }
        public static Color SuccessHover { get; private set; }
        public static Color Warning { get; private set; }
        public static Color Danger { get; private set; }
        public static Color DangerTextOnBanner { get; private set; }
        public static Color DangerFill { get; private set; }
        public static Color DangerHover { get; private set; }

        public static readonly Font DefaultButtonFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        static DarkTheme()
        {
            SetTheme("Dark");
            TryEnableDarkAppChrome();
        }

        public static void SetTheme(string themeMode)
        {
            IsDark = !string.Equals(themeMode, "Light", StringComparison.OrdinalIgnoreCase);
            if (IsDark)
            {
                BgRoot = Color.FromArgb(20, 19, 17);              // #141311
                BgCard = Color.FromArgb(28, 26, 23);              // #1C1A17
                BgCardAlt = Color.FromArgb(38, 35, 31);           // #26231F
                BgRowAlt = Color.FromArgb(24, 22, 20);            // #181614
                BgHover = Color.FromArgb(51, 47, 41);             // #332F29
                BgActiveRow = Color.FromArgb(29, 44, 34);         // #1D2C22
                BgErrorBanner = Color.FromArgb(58, 27, 27);       // #3A1B1B
                BgDisabled = Color.FromArgb(32, 30, 26);          // #201E1A
                Border = Color.FromArgb(122, 115, 104);           // #7A7368
                BorderSubtle = Color.FromArgb(58, 54, 48);        // #3A3630
                TextPrimary = Color.FromArgb(245, 242, 235);      // #F5F2EB
                TextSecondary = Color.FromArgb(200, 194, 184);    // #C8C2B8
                TextMuted = Color.FromArgb(166, 159, 147);        // #A69F93
                Accent = Color.FromArgb(245, 158, 11);            // #F59E0B
                AccentHover = Color.FromArgb(251, 191, 36);       // #FBBF24
                AccentText = Color.FromArgb(20, 19, 17);          // #141311
                AccentTextOnSurface = Color.FromArgb(245, 158, 11); // #F59E0B
                FocusRing = Color.FromArgb(245, 158, 11);         // #F59E0B
                Success = Color.FromArgb(52, 211, 153);           // #34D399
                SuccessFill = Color.FromArgb(6, 95, 70);          // #065F46
                SuccessHover = Color.FromArgb(4, 120, 87);        // #047857
                Warning = Color.FromArgb(251, 191, 36);           // #FBBF24
                Danger = Color.FromArgb(248, 113, 113);           // #F87171
                DangerTextOnBanner = Color.FromArgb(252, 165, 165); // #FCA5A5
                DangerFill = Color.FromArgb(185, 28, 28);         // #B91C1C
                DangerHover = Color.FromArgb(220, 38, 38);        // #DC2626
            }
            else
            {
                BgRoot = Color.FromArgb(245, 243, 238);           // #F5F3EE
                BgCard = Color.FromArgb(255, 255, 255);           // #FFFFFF
                BgCardAlt = Color.FromArgb(235, 231, 223);        // #EBE7DF
                BgRowAlt = Color.FromArgb(248, 247, 244);         // #F8F7F4
                BgHover = Color.FromArgb(226, 221, 211);          // #E2DDD3
                BgActiveRow = Color.FromArgb(230, 244, 236);      // #E6F4EC
                BgErrorBanner = Color.FromArgb(253, 236, 236);    // #FDECEC
                BgDisabled = Color.FromArgb(229, 224, 215);       // #E5E0D7
                Border = Color.FromArgb(122, 115, 104);           // #7A7368
                BorderSubtle = Color.FromArgb(214, 208, 196);     // #D6D0C4
                TextPrimary = Color.FromArgb(26, 24, 21);         // #1A1815
                TextSecondary = Color.FromArgb(74, 69, 62);       // #4A453E
                TextMuted = Color.FromArgb(92, 86, 77);           // #5C564D
                Accent = Color.FromArgb(180, 83, 9);              // #B45309
                AccentHover = Color.FromArgb(146, 64, 14);        // #92400E
                AccentText = Color.FromArgb(255, 255, 255);       // #FFFFFF
                AccentTextOnSurface = Color.FromArgb(146, 64, 14); // #92400E
                FocusRing = Color.FromArgb(180, 83, 9);           // #B45309
                Success = Color.FromArgb(6, 95, 70);              // #065F46
                SuccessFill = Color.FromArgb(6, 95, 70);          // #065F46
                SuccessHover = Color.FromArgb(4, 120, 87);        // #047857
                Warning = Color.FromArgb(154, 52, 18);            // #9A3412
                Danger = Color.FromArgb(185, 28, 28);             // #B91C1C
                DangerTextOnBanner = Color.FromArgb(153, 27, 27); // #991B1B
                DangerFill = Color.FromArgb(185, 28, 28);         // #B91C1C
                DangerHover = Color.FromArgb(153, 27, 27);        // #991B1B
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("uxtheme.dll", EntryPoint = "#135")]
        private static extern int SetPreferredAppMode(int appMode);

        [DllImport("uxtheme.dll", EntryPoint = "#133")]
        private static extern bool AllowDarkModeForWindow(IntPtr hWnd, bool allow);

        private static void TryEnableDarkAppChrome()
        {
            try
            {
                SetPreferredAppMode(1); // AllowDark
            }
            catch
            {
            }
        }

        public static void EnableDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero)
            {
                return;
            }
            try
            {
                int useImmersiveDarkMode = IsDark ? 1 : 0;
                int hr = DwmSetWindowAttribute(hwnd, 20, ref useImmersiveDarkMode, sizeof(int));
                if (hr != 0)
                {
                    DwmSetWindowAttribute(hwnd, 19, ref useImmersiveDarkMode, sizeof(int));
                }
            }
            catch
            {
            }
        }

        public static void ApplyControlDarkChrome(Control ctrl)
        {
            if (ctrl == null || !ctrl.IsHandleCreated)
            {
                return;
            }
            try
            {
                AllowDarkModeForWindow(ctrl.Handle, IsDark);
                SetWindowTheme(ctrl.Handle, IsDark ? "DarkMode_Explorer" : "Explorer", null);
            }
            catch
            {
            }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0 || bounds.Width <= d || bounds.Height <= d)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void StyleComboBox(ComboBox cb)
        {
            cb.FlatStyle = FlatStyle.Flat;
            cb.BackColor = BgCardAlt;
            cb.ForeColor = TextPrimary;
            cb.DropDownStyle = ComboBoxStyle.DropDownList;
            cb.Cursor = cb.Enabled ? Cursors.Hand : Cursors.No;
        }

        public static void StyleTextBox(TextBox tb)
        {
            tb.BorderStyle = BorderStyle.FixedSingle;
            tb.BackColor = BgCardAlt;
            tb.ForeColor = TextPrimary;
        }
    }

    public class RoundedPanel : Panel
    {
        private int _cornerRadius;
        private Color _borderColor;

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public RoundedPanel()
        {
            _cornerRadius = 8;
            _borderColor = DarkTheme.BorderSubtle;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : DarkTheme.BgRoot;
            g.Clear(parentBg);

            Rectangle rect = new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));
            using (GraphicsPath path = DarkTheme.CreateRoundedRect(rect, _cornerRadius))
            using (SolidBrush fill = new SolidBrush(BackColor))
            using (Pen borderPen = new Pen(_borderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(borderPen, path);
            }
        }
    }

    public class BufferedListView : ListView
    {
        public BufferedListView()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            UpdateStyles();
        }
    }

    public class ThemedComboBox : ComboBox
    {
        private const int WmPaint = 0x000F;
        private bool _hovering;

        public ThemedComboBox()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            ItemHeight = 22;
            Cursor = Cursors.Hand;
            BackColor = DarkTheme.BgCardAlt;
            ForeColor = DarkTheme.TextPrimary;
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.No;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count)
            {
                return;
            }
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? DarkTheme.BgHover : DarkTheme.BgCardAlt;
            Color fg = DarkTheme.TextPrimary;
            using (SolidBrush brush = new SolidBrush(bg))
            {
                e.Graphics.FillRectangle(brush, e.Bounds);
            }
            string text = GetItemText(Items[e.Index]) ?? "";
            Rectangle textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, Font, textRect, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WmPaint)
            {
                PaintCustomFrame();
            }
        }

        private void PaintCustomFrame()
        {
            if (!IsHandleCreated || Width <= 2 || Height <= 2)
            {
                return;
            }
            try
            {
                using (Graphics g = CreateGraphics())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Color parentBg = Parent != null ? Parent.BackColor : DarkTheme.BgCard;
                    g.Clear(parentBg);

                    bool showFocus = Focused && Enabled && ShowFocusCues;
                    Rectangle rect = showFocus
                        ? new Rectangle(2, 2, Math.Max(4, Width - 5), Math.Max(4, Height - 5))
                        : new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));

                    Color fill = !Enabled ? DarkTheme.BgDisabled : (_hovering || DroppedDown ? DarkTheme.BgHover : DarkTheme.BgCardAlt);
                    Color borderCol = Enabled ? DarkTheme.Border : DarkTheme.BorderSubtle;

                    using (GraphicsPath path = DarkTheme.CreateRoundedRect(rect, 5))
                    using (SolidBrush bgBrush = new SolidBrush(fill))
                    using (Pen borderPen = new Pen(borderCol, 1f))
                    {
                        g.FillPath(bgBrush, path);
                        g.DrawPath(borderPen, path);
                    }

                    if (showFocus)
                    {
                        Rectangle focusRect = new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));
                        using (GraphicsPath focusPath = DarkTheme.CreateRoundedRect(focusRect, 6))
                        using (Pen focusPen = new Pen(DarkTheme.FocusRing, 2f))
                        {
                            g.DrawPath(focusPen, focusPath);
                        }
                    }

                    string text = SelectedIndex >= 0 && SelectedIndex < Items.Count
                        ? (GetItemText(Items[SelectedIndex]) ?? "")
                        : (Text ?? "");
                    Rectangle textRect = new Rectangle(rect.X + 8, rect.Y, Math.Max(4, rect.Width - 28), rect.Height);
                    Color textCol = Enabled ? DarkTheme.TextPrimary : DarkTheme.TextMuted;
                    TextRenderer.DrawText(g, text, Font, textRect, textCol,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                    int cx = rect.Right - 14;
                    int cy = rect.Y + (rect.Height / 2) - 1;
                    using (Pen arrowPen = new Pen(Enabled ? DarkTheme.TextSecondary : DarkTheme.TextMuted, 1.7f))
                    {
                        arrowPen.StartCap = LineCap.Round;
                        arrowPen.EndCap = LineCap.Round;
                        arrowPen.LineJoin = LineJoin.Round;
                        g.DrawLines(arrowPen, new Point[]
                        {
                            new Point(cx - 4, cy - 1),
                            new Point(cx, cy + 3),
                            new Point(cx + 4, cy - 1)
                        });
                    }
                }
            }
            catch
            {
            }
        }
    }

    public class ThemedCheckBox : CheckBox
    {
        private bool _hovering;

        public ThemedCheckBox()
        {
            AutoSize = false;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size textSz = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
            return new Size(textSz.Width + 28, Math.Max(24, textSz.Height + 6));
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.No;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : DarkTheme.BgCard;
            g.Clear(parentBg);

            int boxSize = 16;
            int boxY = Math.Max(2, (Height - boxSize) / 2);
            Rectangle boxRect = new Rectangle(2, boxY, boxSize, boxSize);

            if (Focused && Enabled && ShowFocusCues)
            {
                Rectangle focusRect = new Rectangle(0, Math.Max(0, boxY - 2), boxSize + 4, boxSize + 4);
                using (GraphicsPath fp = DarkTheme.CreateRoundedRect(focusRect, 5))
                using (Pen fpen = new Pen(DarkTheme.FocusRing, 2f))
                {
                    g.DrawPath(fpen, fp);
                }
            }

            Color boxFill = Checked
                ? (Enabled ? DarkTheme.Accent : DarkTheme.BgDisabled)
                : (_hovering && Enabled ? DarkTheme.BgHover : DarkTheme.BgCardAlt);
            Color boxBorder = Checked
                ? (Enabled ? DarkTheme.Accent : DarkTheme.BorderSubtle)
                : (Enabled ? DarkTheme.Border : DarkTheme.BorderSubtle);

            using (GraphicsPath bp = DarkTheme.CreateRoundedRect(boxRect, 4))
            using (SolidBrush fillBrush = new SolidBrush(boxFill))
            using (Pen borderPen = new Pen(boxBorder, 1.2f))
            {
                g.FillPath(fillBrush, bp);
                g.DrawPath(borderPen, bp);
            }

            if (Checked)
            {
                using (Pen checkPen = new Pen(Enabled ? DarkTheme.AccentText : DarkTheme.TextMuted, 2f))
                {
                    checkPen.StartCap = LineCap.Round;
                    checkPen.EndCap = LineCap.Round;
                    checkPen.LineJoin = LineJoin.Round;
                    g.DrawLines(checkPen, new Point[]
                    {
                        new Point(boxRect.X + 3, boxRect.Y + 8),
                        new Point(boxRect.X + 7, boxRect.Y + 12),
                        new Point(boxRect.X + 13, boxRect.Y + 4)
                    });
                }
            }

            Rectangle textRect = new Rectangle(boxRect.Right + 7, 0, Math.Max(4, Width - boxRect.Right - 7), Height);
            Color textCol = Enabled ? DarkTheme.TextPrimary : DarkTheme.TextMuted;
            TextRenderer.DrawText(g, Text ?? "", Font, textRect, textCol,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class ModernButton : Button
    {
        private bool _hovering;
        private bool _pressing;
        private Color _normalBack;
        private Color _hoverBack;
        private Color _borderColor;
        private int _radius;
        private bool _isAccentButton;

        public Color NormalBackColor
        {
            get { return _normalBack; }
            set { _normalBack = value; Invalidate(); }
        }

        public Color HoverBackColor
        {
            get { return _hoverBack; }
            set { _hoverBack = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _radius; }
            set { _radius = value; Invalidate(); }
        }

        public bool IsAccentButton
        {
            get { return _isAccentButton; }
            set { _isAccentButton = value; Invalidate(); }
        }

        public ModernButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
            _normalBack = DarkTheme.BgCardAlt;
            _hoverBack = DarkTheme.BgHover;
            _borderColor = DarkTheme.Border;
            _radius = 6;
            ForeColor = DarkTheme.TextPrimary;
            Font = DarkTheme.DefaultButtonFont;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.No;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            _pressing = false;
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            _pressing = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressing = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressing = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnKeyDown(KeyEventArgs kevent)
        {
            if (kevent.KeyCode == Keys.Space)
            {
                _pressing = true;
                Invalidate();
            }
            base.OnKeyDown(kevent);
        }

        protected override void OnKeyUp(KeyEventArgs kevent)
        {
            if (kevent.KeyCode == Keys.Space)
            {
                _pressing = false;
                Invalidate();
            }
            base.OnKeyUp(kevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBg = Parent != null ? Parent.BackColor : DarkTheme.BgRoot;
            g.Clear(parentBg);

            bool showFocus = Focused && Enabled && ShowFocusCues;
            Rectangle fillRect = showFocus
                ? new Rectangle(3, 3, Math.Max(4, Width - 7), Math.Max(4, Height - 7))
                : new Rectangle(0, 0, Math.Max(4, Width - 1), Math.Max(4, Height - 1));

            Color fill = _normalBack;
            if (!Enabled)
            {
                fill = DarkTheme.BgDisabled;
            }
            else if (_pressing)
            {
                fill = DarkTheme.IsDark
                    ? ControlPaint.Dark(_hoverBack, 0.08f)
                    : ControlPaint.Dark(_hoverBack, 0.05f);
            }
            else if (_hovering)
            {
                fill = _hoverBack;
            }

            Color borderCol = Enabled ? _borderColor : DarkTheme.BorderSubtle;
            using (GraphicsPath path = DarkTheme.CreateRoundedRect(fillRect, _radius))
            using (SolidBrush brush = new SolidBrush(fill))
            using (Pen pen = new Pen(borderCol, 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            if (showFocus)
            {
                Rectangle focusRect = new Rectangle(1, 1, Math.Max(4, Width - 3), Math.Max(4, Height - 3));
                Color ringColor = _isAccentButton ? DarkTheme.TextPrimary : DarkTheme.FocusRing;
                using (GraphicsPath focusPath = DarkTheme.CreateRoundedRect(focusRect, _radius + 1))
                using (Pen focusPen = new Pen(ringColor, 2f))
                {
                    g.DrawPath(focusPen, focusPath);
                }
            }

            Color textCol = Enabled ? ForeColor : DarkTheme.TextMuted;
            TextRenderer.DrawText(g, Text, Font, fillRect, textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class DarkColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder { get { return DarkTheme.Border; } }
        public override Color MenuItemBorder { get { return DarkTheme.Accent; } }
        public override Color MenuItemSelected { get { return DarkTheme.BgHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return DarkTheme.BgHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return DarkTheme.BgHover; } }
        public override Color ToolStripDropDownBackground { get { return DarkTheme.BgCard; } }
        public override Color ImageMarginGradientBegin { get { return DarkTheme.BgCard; } }
        public override Color ImageMarginGradientMiddle { get { return DarkTheme.BgCard; } }
        public override Color ImageMarginGradientEnd { get { return DarkTheme.BgCard; } }
        public override Color SeparatorDark { get { return DarkTheme.BorderSubtle; } }
        public override Color SeparatorLight { get { return DarkTheme.BorderSubtle; } }
    }

    public class DarkToolStripRenderer : ToolStripProfessionalRenderer
    {
        public DarkToolStripRenderer() : base(new DarkColorTable())
        {
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? DarkTheme.TextPrimary : DarkTheme.TextMuted;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            using (SolidBrush bg = new SolidBrush(DarkTheme.BgActiveRow))
            using (Pen border = new Pen(DarkTheme.Success, 1.5f))
            {
                e.Graphics.FillRectangle(bg, r);
                e.Graphics.DrawRectangle(border, r);
            }
            using (Pen checkPen = new Pen(DarkTheme.Success, 2f))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.DrawLines(checkPen, new Point[]
                {
                    new Point(r.Left + 3, r.Top + r.Height / 2),
                    new Point(r.Left + r.Width / 2 - 1, r.Bottom - 4),
                    new Point(r.Right - 3, r.Top + 4)
                });
            }
        }
    }
}
