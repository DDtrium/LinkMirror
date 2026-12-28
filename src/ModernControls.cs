using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;
namespace ScrcpyManager
{
    public static class UiThemeColors
    {
        public static Color Blend(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            int r = (int)(a.R + (b.R - a.R) * t + 0.5f);
            int g = (int)(a.G + (b.G - a.G) * t + 0.5f);
            int bl = (int)(a.B + (b.B - a.B) * t + 0.5f);
            return Color.FromArgb(r, g, bl);
        }
        public static Color WindowBg(bool dark) { return dark ? Color.FromArgb(11, 16, 32) : Color.FromArgb(242, 245, 250); }
        public static Color CardBg(bool dark) { return dark ? Color.FromArgb(17, 24, 43) : Color.White; }
        public static Color CardBorder(bool dark) { return dark ? Color.FromArgb(33, 45, 72) : Color.FromArgb(232, 237, 245); }
        public static Color Text(bool dark) { return dark ? Color.FromArgb(232, 240, 255) : Color.FromArgb(16, 24, 40); }
        public static Color Muted(bool dark) { return dark ? Color.FromArgb(143, 160, 189) : Color.FromArgb(102, 112, 133); }
        public static Color SubtleMuted(bool dark) { return dark ? Color.FromArgb(118, 132, 160) : Color.FromArgb(152, 162, 179); }
        public static Color Accent(bool dark) { return dark ? Color.FromArgb(110, 168, 255) : Color.FromArgb(47, 107, 255); }
        public static Color AccentStrong(bool dark) { return dark ? Color.FromArgb(76, 141, 255) : Color.FromArgb(37, 99, 235); }
        public static Color AccentSoftBg(bool dark) { return dark ? Color.FromArgb(23, 38, 70) : Color.FromArgb(238, 244, 255); }
        public static Color AccentSoftBorder(bool dark) { return dark ? Color.FromArgb(44, 76, 143) : Color.FromArgb(201, 220, 255); }
        public static Color SoftPanelBg(bool dark) { return dark ? Color.FromArgb(21, 30, 51) : Color.FromArgb(246, 248, 252); }
        public static Color InputBg(bool dark) { return dark ? Color.FromArgb(17, 24, 43) : Color.White; }
        public static Color SuccessText(bool dark) { return dark ? Color.FromArgb(110, 231, 183) : Color.FromArgb(7, 148, 85); }
        public static Color SuccessSoftBg(bool dark) { return dark ? Color.FromArgb(20, 48, 42) : Color.FromArgb(236, 253, 243); }
        public static Color SuccessDot() { return Color.FromArgb(18, 183, 106); }
        public static Color Danger(bool dark) { return dark ? Color.FromArgb(255, 138, 138) : Color.FromArgb(229, 72, 77); }
        public static Color DangerSoftBg(bool dark) { return dark ? Color.FromArgb(58, 27, 39) : Color.FromArgb(255, 240, 240); }
        public static Color ButtonBorder(bool dark) { return dark ? Color.FromArgb(45, 61, 92) : Color.FromArgb(225, 231, 240); }
        public static Color ButtonBg(bool dark) { return dark ? Color.FromArgb(24, 34, 58) : Color.White; }
    }
    public static class UiIcons
    {
        public static void Draw(Graphics g, string kind, RectangleF box, Color color)
        {
            if (string.IsNullOrEmpty(kind) || box.Width <= 2f || box.Height <= 2f) return;
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float penW = Math.Max(1.4f, Math.Min(box.Width, box.Height) * 0.085f);
            using (Pen pen = new Pen(color, penW))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float l = box.Left, t = box.Top, w = box.Width, h = box.Height, r = box.Right, b = box.Bottom;
                switch (kind)
                {
                    case "whole":
                    {
                        RectangleF frame = new RectangleF(l + w * 0.08f, t + h * 0.16f, w * 0.84f, h * 0.62f);
                        using (GraphicsPath p = OverlayDrawing.Rounded(frame, w * 0.12f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, l + w * 0.5f, t + h * 0.78f, l + w * 0.5f, t + h * 0.9f);
                        g.DrawLine(pen, l + w * 0.28f, t + h * 0.92f, l + w * 0.72f, t + h * 0.92f);
                        // cast dot + small wave inside bottom-left of monitor
                        g.DrawEllipse(pen, l + w * 0.22f, t + h * 0.56f, penW * 0.9f, penW * 0.9f);
                        g.DrawArc(pen, l + w * 0.16f, t + h * 0.36f, w * 0.26f, h * 0.3f, 270, 90);
                        break;
                    }
                    case "tablet":
                    {
                        RectangleF body = new RectangleF(l + w * 0.2f, t + h * 0.06f, w * 0.6f, h * 0.88f);
                        using (GraphicsPath p = OverlayDrawing.Rounded(body, w * 0.14f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, l + w * 0.43f, t + h * 0.84f, l + w * 0.57f, t + h * 0.84f);
                        break;
                    }
                    case "phone":
                    {
                        RectangleF body = new RectangleF(l + w * 0.29f, t + h * 0.05f, w * 0.42f, h * 0.9f);
                        using (GraphicsPath p = OverlayDrawing.Rounded(body, w * 0.13f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, l + w * 0.44f, t + h * 0.86f, l + w * 0.56f, t + h * 0.86f);
                        break;
                    }
                    case "plus":
                        g.DrawLine(pen, l + w * 0.5f, t + h * 0.2f, l + w * 0.5f, t + h * 0.8f);
                        g.DrawLine(pen, l + w * 0.2f, t + h * 0.5f, l + w * 0.8f, t + h * 0.5f);
                        break;
                    case "minus":
                        g.DrawLine(pen, l + w * 0.2f, t + h * 0.5f, l + w * 0.8f, t + h * 0.5f);
                        break;
                    case "refresh":
                        g.DrawArc(pen, l + w * 0.16f, t + h * 0.16f, w * 0.68f, h * 0.68f, -215f, 285f);
                        g.DrawLines(pen, new PointF[] {
                            new PointF(l + w * 0.74f, t + h * 0.12f),
                            new PointF(l + w * 0.84f, t + h * 0.27f),
                            new PointF(l + w * 0.67f, t + h * 0.31f) });
                        break;
                    case "scan":
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.34f, t + h * 0.1f), new PointF(l + w * 0.1f, t + h * 0.1f), new PointF(l + w * 0.1f, t + h * 0.34f) });
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.66f, t + h * 0.1f), new PointF(l + w * 0.9f, t + h * 0.1f), new PointF(l + w * 0.9f, t + h * 0.34f) });
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.1f, t + h * 0.66f), new PointF(l + w * 0.1f, t + h * 0.9f), new PointF(l + w * 0.34f, t + h * 0.9f) });
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.9f, t + h * 0.66f), new PointF(l + w * 0.9f, t + h * 0.9f), new PointF(l + w * 0.66f, t + h * 0.9f) });
                        g.DrawLine(pen, l + w * 0.28f, t + h * 0.5f, l + w * 0.72f, t + h * 0.5f);
                        break;
                    case "expand":
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.36f, t + h * 0.1f), new PointF(l + w * 0.1f, t + h * 0.1f), new PointF(l + w * 0.1f, t + h * 0.36f) });
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.64f, t + h * 0.1f), new PointF(l + w * 0.9f, t + h * 0.1f), new PointF(l + w * 0.9f, t + h * 0.36f) });
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.1f, t + h * 0.64f), new PointF(l + w * 0.1f, t + h * 0.9f), new PointF(l + w * 0.36f, t + h * 0.9f) });
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.9f, t + h * 0.64f), new PointF(l + w * 0.9f, t + h * 0.9f), new PointF(l + w * 0.64f, t + h * 0.9f) });
                        break;
                    case "log":
                        using (GraphicsPath p = OverlayDrawing.Rounded(new RectangleF(l + w * 0.2f, t + h * 0.08f, w * 0.6f, h * 0.84f), w * 0.08f)) g.DrawPath(pen, p);
                        g.DrawLine(pen, l + w * 0.34f, t + h * 0.34f, l + w * 0.66f, t + h * 0.34f);
                        g.DrawLine(pen, l + w * 0.34f, t + h * 0.52f, l + w * 0.66f, t + h * 0.52f);
                        g.DrawLine(pen, l + w * 0.34f, t + h * 0.7f, l + w * 0.56f, t + h * 0.7f);
                        break;
                    case "sliders":
                        g.DrawLine(pen, l + w * 0.1f, t + h * 0.28f, l + w * 0.9f, t + h * 0.28f);
                        g.DrawLine(pen, l + w * 0.1f, t + h * 0.72f, l + w * 0.9f, t + h * 0.72f);
                        using (SolidBrush b1 = new SolidBrush(color))
                        {
                            g.FillEllipse(b1, l + w * 0.56f - penW * 1.2f, t + h * 0.28f - penW * 1.2f, penW * 2.4f, penW * 2.4f);
                            g.FillEllipse(b1, l + w * 0.32f - penW * 1.2f, t + h * 0.72f - penW * 1.2f, penW * 2.4f, penW * 2.4f);
                        }
                        break;
                    case "moon":
                        g.DrawArc(pen, l + w * 0.16f, t + h * 0.12f, w * 0.72f, h * 0.76f, 110, 245);
                        g.DrawArc(pen, l + w * 0.34f, t + h * 0.14f, w * 0.52f, h * 0.52f, 210, 125);
                        break;
                    case "spark":
                        g.DrawLine(pen, l + w * 0.08f, t + h * 0.54f, l + w * 0.3f, t + h * 0.54f);
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.3f, t + h * 0.54f), new PointF(l + w * 0.42f, t + h * 0.2f), new PointF(l + w * 0.58f, t + h * 0.82f), new PointF(l + w * 0.7f, t + h * 0.54f), new PointF(l + w * 0.92f, t + h * 0.54f) });
                        break;
                    case "shield":
                    {
                        using (GraphicsPath sp = new GraphicsPath())
                        {
                            sp.AddPolygon(new PointF[] {
                                new PointF(l + w * 0.5f, t + h * 0.08f),
                                new PointF(l + w * 0.86f, t + h * 0.22f),
                                new PointF(l + w * 0.82f, t + h * 0.62f),
                                new PointF(l + w * 0.5f, t + h * 0.92f),
                                new PointF(l + w * 0.18f, t + h * 0.62f),
                                new PointF(l + w * 0.14f, t + h * 0.22f)
                            });
                            g.DrawPath(pen, sp);
                        }
                        g.DrawLines(pen, new PointF[] { new PointF(l + w * 0.34f, t + h * 0.48f), new PointF(l + w * 0.45f, t + h * 0.6f), new PointF(l + w * 0.68f, t + h * 0.36f) });
                        break;
                    }
                }
            }
            g.SmoothingMode = oldMode;
        }
    }
    public class ModernCardPanel : Panel
    {
        private float _cornerRadius = 24f;
        private bool _showBorder = true;
        private Color _borderColor = Color.Empty;
        public float CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }
        public bool ShowBorder
        {
            get { return _showBorder; }
            set { _showBorder = value; Invalidate(); }
        }
        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }
        public ModernCardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.White;
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color parentBg = Parent != null ? Parent.BackColor : UiThemeColors.WindowBg(false);
            if (parentBg.A == 0) parentBg = Color.White;
            g.Clear(parentBg);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = OverlayDrawing.Rounded(rect, Math.Min(_cornerRadius, Height / 2f)))
            {
                using (SolidBrush fill = new SolidBrush(BackColor)) g.FillPath(fill, path);
                if (_showBorder)
                {
                    Color bc = _borderColor != Color.Empty ? _borderColor : BackColor;
                    using (Pen pen = new Pen(bc, 1f)) g.DrawPath(pen, path);
                }
            }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
        }
    }
    public enum ModernButtonStyle
    {
        Primary,
        AccentSoft,
        Outline,
        White,
        Glass,
        DangerSoft,
        Danger
    }
    public class ModernButton : Button
    {
        private ModernButtonStyle _variant = ModernButtonStyle.Outline;
        private string _iconKind = "";
        private int _cornerRadius = 13;
        private Color _surfaceColor = Color.Empty;
        private bool _hover;
        private bool _pressed;
                private bool _nightMode;
                private bool _loading;
                public bool Loading
                {
                    get { return _loading; }
                    set { if (_loading != value) { _loading = value; Invalidate(); } }
                }
                public float LoadingAngle { get; set; }
                public ModernButtonStyle Variant
        {
            get { return _variant; }
            set { _variant = value; Invalidate(); }
        }
        public string IconKind
        {
            get { return _iconKind; }
            set { _iconKind = value ?? ""; Invalidate(); }
        }
        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }
        public Color SurfaceColor
        {
            get { return _surfaceColor; }
            set { _surfaceColor = value; Invalidate(); }
        }
        public Func<Graphics, bool> PaintBackground;
        public bool NightMode
        {
            get { return _nightMode; }
            set { _nightMode = value; Invalidate(); }
        }
        public ModernButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        private void GetVisualColors(out Color bg, out Color fg, out Color border, out bool hasBorder)
        {
            bool dark = _nightMode;
            border = Color.Empty;
            hasBorder = false;
            Color accent = dark ? Color.FromArgb(59, 124, 255) : Color.FromArgb(47, 107, 255);
            switch (_variant)
            {
                case ModernButtonStyle.Primary:
                    bg = dark ? Color.FromArgb(61, 130, 255) : Color.FromArgb(47, 107, 255);
                    fg = Color.White;
                    if (_hover && Enabled) bg = dark ? Color.FromArgb(79, 145, 255) : Color.FromArgb(36, 94, 240);
                    if (_pressed) bg = dark ? Color.FromArgb(50, 110, 225) : Color.FromArgb(28, 80, 214);
                    break;
                case ModernButtonStyle.AccentSoft:
                    bg = UiThemeColors.AccentSoftBg(dark);
                    fg = UiThemeColors.AccentStrong(dark);
                    border = UiThemeColors.AccentSoftBorder(dark);
                    hasBorder = true;
                    if (_hover && Enabled) bg = UiThemeColors.Blend(bg, accent, 0.1f);
                    break;
                case ModernButtonStyle.White:
                    bg = Color.White;
                    fg = Color.FromArgb(29, 91, 255);
                    if (_hover && Enabled) bg = Color.FromArgb(243, 247, 255);
                    break;
                case ModernButtonStyle.Glass:
                    bg = Color.FromArgb(54, 255, 255, 255);
                    fg = Color.White;
                    border = Color.FromArgb(92, 255, 255, 255);
                    hasBorder = true;
                    break;
                case ModernButtonStyle.DangerSoft:
                    bg = UiThemeColors.DangerSoftBg(dark);
                    fg = UiThemeColors.Danger(dark);
                    border = dark ? Color.FromArgb(94, 40, 52) : Color.FromArgb(255, 212, 212);
                    hasBorder = true;
                    if (_hover && Enabled) bg = UiThemeColors.Blend(bg, fg, 0.08f);
                    break;
                case ModernButtonStyle.Danger:
                    bg = Color.FromArgb(229, 72, 77);
                    fg = Color.White;
                    if (_hover && Enabled) bg = Color.FromArgb(212, 54, 59);
                    break;
                default: // Outline
                    bg = UiThemeColors.ButtonBg(dark);
                    fg = dark ? Color.FromArgb(216, 228, 248) : Color.FromArgb(52, 64, 84);
                    border = UiThemeColors.ButtonBorder(dark);
                    hasBorder = true;
                    if (_hover && Enabled)
                    {
                        bg = UiThemeColors.AccentSoftBg(dark);
                        fg = UiThemeColors.AccentStrong(dark);
                        border = UiThemeColors.AccentSoftBorder(dark);
                    }
                    break;
            }
            if (!Enabled)
            {
                Color surf = GetSurfaceColor();
                bg = UiThemeColors.Blend(bg, surf, dark ? 0.55f : 0.45f);
                fg = UiThemeColors.Blend(fg, surf, 0.62f);
                border = UiThemeColors.Blend(border.A > 0 ? border : surf, surf, 0.35f);
            }
        }
        private Color GetSurfaceColor()
        {
            if (_surfaceColor != Color.Empty) return _surfaceColor;
            ModernCardPanel card = Parent as ModernCardPanel;
            if (card != null) return card.BackColor;
            if (Parent != null && Parent.BackColor.A == 255) return Parent.BackColor;
            return UiThemeColors.WindowBg(_nightMode);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color surf = GetSurfaceColor();
            if (PaintBackground == null || !PaintBackground(g)) g.Clear(surf);
            // Glass buttons blend their translucent tint over the local background so
            // rounded corners never show a solid rectangle halo.
            Color bg, fg, border;
            bool hasBorder;
            GetVisualColors(out bg, out fg, out border, out hasBorder);
            if (_variant == ModernButtonStyle.Glass)
            {
                float tint = !Enabled ? 0.08f : (_pressed ? 0.30f : (_hover ? 0.26f : 0.16f));
                bg = UiThemeColors.Blend(surf, Color.White, tint);
                border = UiThemeColors.Blend(surf, Color.White, Enabled ? 0.34f : 0.2f);
            }
            float radius = _cornerRadius <= 0 ? Math.Min(13, Height / 2f) : Math.Min(_cornerRadius, Height / 2f);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = OverlayDrawing.Rounded(rect, radius))
            {
                using (SolidBrush brush = new SolidBrush(bg)) g.FillPath(brush, path);
                if (hasBorder)
                {
                    using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
                }
            }
            Font font = Font;
            Size textSize = TextRenderer.MeasureText(g, Text ?? "", font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            int maxTextW = Math.Max(10, Width - 14 - (string.IsNullOrEmpty(_iconKind) ? 0 : 24));
            textSize.Width = Math.Min(textSize.Width, maxTextW);
                        bool hasIcon = !string.IsNullOrEmpty(_iconKind) || _loading;
                        int iconSize = 16;
                        int totalW = textSize.Width + (hasIcon ? iconSize + 7 : 0);
                        int startX = Math.Max(7, (Width - totalW) / 2);
                        int centerY = Height / 2;
                        if (hasIcon)
                        {
                            if (_loading) DrawSpinnerArc(g, new RectangleF(startX, centerY - iconSize / 2f, iconSize, iconSize), fg, LoadingAngle);
                            else UiIcons.Draw(g, _iconKind, new RectangleF(startX, centerY - iconSize / 2f, iconSize, iconSize), fg);
                            startX += iconSize + 7;
                        }
            Rectangle textRect = new Rectangle(startX, centerY - 11, Math.Max(4, Width - startX - 5), 22);
            TextRenderer.DrawText(g, Text ?? "", font, textRect, fg,
                                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                        }
                        private void DrawSpinnerArc(Graphics g, RectangleF box, Color color, float angle)
                        {
                            using (Pen pen = new Pen(color, 1.8f))
                            {
                                pen.StartCap = LineCap.Round;
                                pen.EndCap = LineCap.Round;
                                g.DrawArc(pen, box, angle, 250f);
                            }
                        }
                    }
                    public class SwitchCheckBox : CheckBox
    {
        private bool _nightMode;
        private Color _surfaceColor = Color.Empty;
        private bool _hover;
        public bool NightMode
        {
            get { return _nightMode; }
            set { _nightMode = value; Invalidate(); }
        }
        public Color SurfaceColor
        {
            get { return _surfaceColor; }
            set { _surfaceColor = value; Invalidate(); }
        }
        public SwitchCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = false;
            Size = new Size(40, 22);
            Text = "";
            Cursor = Cursors.Hand;
            AutoCheck = true;
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color surf = _surfaceColor != Color.Empty ? _surfaceColor
                : (Parent is ModernCardPanel ? Parent.BackColor : (Parent != null ? Parent.BackColor : UiThemeColors.CardBg(_nightMode)));
            if (surf.A == 0) surf = UiThemeColors.CardBg(_nightMode);
            g.Clear(surf);
            Color track = Checked
                ? (_nightMode ? Color.FromArgb(61, 130, 255) : Color.FromArgb(47, 107, 255))
                : (_nightMode ? Color.FromArgb(48, 62, 90) : Color.FromArgb(205, 214, 228));
            if (_hover && Enabled) track = UiThemeColors.Blend(track, Checked ? Color.White : Color.Black, 0.08f);
            if (!Enabled) track = UiThemeColors.Blend(track, surf, 0.55f);
            int w = Width, h = Height;
            RectangleF trackRect = new RectangleF(0.5f, 0.5f, w - 1, h - 1);
            using (GraphicsPath path = OverlayDrawing.Rounded(trackRect, h / 2f))
            {
                using (SolidBrush brush = new SolidBrush(track)) g.FillPath(brush, path);
                if (!Checked)
                {
                    using (Pen borderPen = new Pen(_nightMode ? Color.FromArgb(76, 94, 130) : Color.FromArgb(184, 196, 214), 1f)) g.DrawPath(borderPen, path);
                }
            }
            float d = h - 7f;
            float x = Checked ? (w - d - 3.5f) : 3.5f;
            RectangleF thumbShadow = new RectangleF(x, 4f, d, d);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(38, 15, 23, 42))) g.FillEllipse(shadow, thumbShadow);
            RectangleF thumb = new RectangleF(x, 3.5f, d, d);
            using (SolidBrush brush = new SolidBrush(Color.White)) g.FillEllipse(brush, thumb);
        }
    }
    public class HeroBannerPanel : Panel
    {
        public Button PrimaryButton;
        public Button SecondaryButton;
        public bool NightMode { get; set; }
        public bool MirrorOpen { get; set; }
        public string DeviceName { get; set; }
        public string DeviceOnlineText { get; set; }
        public int CurrentMaxFps { get; set; }
        private ModernButton _backdropPrimary;
        private ModernButton _backdropSecondary;
        public HeroBannerPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(47, 107, 255);
            CurrentMaxFps = 60;
        }
        public Color LocalGradientColor(int x)
        {
            Color left = NightMode ? Color.FromArgb(10, 61, 194) : Color.FromArgb(31, 99, 255);
            Color right = NightMode ? Color.FromArgb(42, 136, 245) : Color.FromArgb(100, 170, 255);
            float t = Width > 1 ? (float)x / Width : 0.5f;
            return UiThemeColors.Blend(left, right, t);
        }
        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int buttonH = 44;
            int buttonY = Math.Max(120, Height - buttonH - 20);
            int primaryW = Math.Min(176, Math.Max(136, Width / 4));
            if (PrimaryButton != null)
            {
                PrimaryButton.SetBounds(24, buttonY, primaryW, buttonH);
                ModernButton mb = PrimaryButton as ModernButton;
                if (mb != null) mb.SurfaceColor = LocalGradientColor(PrimaryButton.Left + PrimaryButton.Width / 2);
                if (mb != null && !ReferenceEquals(_backdropPrimary, mb))
                {
                    _backdropPrimary = mb;
                    ModernButton localPrimary = mb;
                    mb.PaintBackground = delegate(Graphics bg) { PaintHeroBackgroundForChild(bg, localPrimary); return true; };
                }
            }
            if (SecondaryButton != null)
            {
                int sx = (PrimaryButton != null ? PrimaryButton.Right : 24) + 12;
                SecondaryButton.SetBounds(sx, buttonY, 116, buttonH);
                ModernButton mb = SecondaryButton as ModernButton;
                if (mb != null) mb.SurfaceColor = LocalGradientColor(SecondaryButton.Left + SecondaryButton.Width / 2);
                if (mb != null && !ReferenceEquals(_backdropSecondary, mb))
                {
                    _backdropSecondary = mb;
                    ModernButton localSecondary = mb;
                    mb.PaintBackground = delegate(Graphics bg) { PaintHeroBackgroundForChild(bg, localSecondary); return true; };
                }
            }
        }
        private void PaintHeroBackgroundForChild(Graphics g, Control child)
        {
            GraphicsState gs = g.Save();
            try
            {
                // Paint the exact local gradient and light blooms from the card's coordinate space
                // so rounded button corners blend seamlessly in both Day and Night without square halos.
                g.TranslateTransform(-child.Left, -child.Top);
                RectangleF cardRect = new RectangleF(0, 0, Width, Height);
                Color left = NightMode ? Color.FromArgb(10, 61, 194) : Color.FromArgb(31, 99, 255);
                Color right = MirrorOpen
                    ? (NightMode ? Color.FromArgb(36, 150, 255) : Color.FromArgb(56, 189, 248))
                    : (NightMode ? Color.FromArgb(42, 136, 245) : Color.FromArgb(100, 170, 255));
                RectangleF paintRect = new RectangleF(child.Left - 1, child.Top - 1, child.Width + 2, child.Height + 2);
                using (LinearGradientBrush bgBrush = new LinearGradientBrush(cardRect, left, right, LinearGradientMode.Horizontal))
                    g.FillRectangle(bgBrush, paintRect);
                using (SolidBrush bloom = new SolidBrush(Color.FromArgb(34, 255, 255, 255)))
                    g.FillEllipse(bloom, Width - 210, -130, 360, 360);
                using (SolidBrush bloom2 = new SolidBrush(Color.FromArgb(24, 180, 235, 255)))
                    g.FillEllipse(bloom2, Width / 3, Height - 30, 340, 200);
            }
            finally
            {
                g.Restore(gs);
            }
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color parentBg = Parent != null ? Parent.BackColor : UiThemeColors.WindowBg(NightMode);
            e.Graphics.Clear(parentBg.A == 0 ? UiThemeColors.WindowBg(NightMode) : parentBg);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Color parentBg = Parent != null ? Parent.BackColor : UiThemeColors.WindowBg(NightMode);
            g.Clear(parentBg.A == 0 ? UiThemeColors.WindowBg(NightMode) : parentBg);
            RectangleF cardRect = new RectangleF(0, 0, Width, Height);
            using (GraphicsPath cardPath = OverlayDrawing.Rounded(cardRect, 28f))
            {
                Color left = NightMode ? Color.FromArgb(10, 61, 194) : Color.FromArgb(31, 99, 255);
                Color right = MirrorOpen
                    ? (NightMode ? Color.FromArgb(36, 150, 255) : Color.FromArgb(56, 189, 248))
                    : (NightMode ? Color.FromArgb(42, 136, 245) : Color.FromArgb(100, 170, 255));
                using (LinearGradientBrush bgBrush = new LinearGradientBrush(cardRect, left, right, LinearGradientMode.Horizontal))
                {
                    g.FillPath(bgBrush, cardPath);
                }
                g.SetClip(cardPath);
                // Soft light blooms
                using (SolidBrush bloom = new SolidBrush(Color.FromArgb(34, 255, 255, 255)))
                    g.FillEllipse(bloom, Width - 210, -130, 360, 360);
                using (SolidBrush bloom2 = new SolidBrush(Color.FromArgb(24, 180, 235, 255)))
                    g.FillEllipse(bloom2, Width / 3, Height - 30, 340, 200);
                int btnTop = Math.Max(120, Height - 64);
                // Tag pill (text starts 36px from left, full remaining width so 4 Chinese glyphs never clip)
                RectangleF tagRect = new RectangleF(24, btnTop - 134, L10n.IsEnglish ? 136f : 116f, 26);
                using (GraphicsPath tagPath = OverlayDrawing.Rounded(tagRect, 13f))
                using (SolidBrush tagBg = new SolidBrush(Color.FromArgb(42, 255, 255, 255))) g.FillPath(tagBg, tagPath);
                using (SolidBrush tileBlue = new SolidBrush(Color.FromArgb(37, 99, 235)))
                {
                    RectangleF miniTile = new RectangleF(tagRect.Left + 9, tagRect.Top + 3, 20, 20);
                    using (GraphicsPath mp = OverlayDrawing.Rounded(miniTile, 6f)) g.FillPath(tileBlue, mp);
                    UiIcons.Draw(g, "whole", new RectangleF(miniTile.Left + 2.5f, tagRect.Top + 5.5f, 15, 15), Color.White);
                }
                using (Font tagFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, L10n.T("整机投屏"), tagFont, new Rectangle((int)tagRect.Left + 36, (int)tagRect.Top, (int)tagRect.Width - 40, 26),
                        Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
                using (Font titleFont = new Font("Microsoft YaHei UI", 19.5F, FontStyle.Bold))
                using (SolidBrush titleBrush = new SolidBrush(Color.White))
                {
                                        string title = MirrorOpen ? "整机投屏进行中\n窗口已在电脑打开" : "把设备屏幕\n带到电脑上";
                                        g.DrawString(L10n.T(title), titleFont, titleBrush, new PointF(23f, btnTop - 101));
                }
                using (Font descFont = new Font("Microsoft YaHei UI", 9.2F))
                using (SolidBrush descBrush = new SolidBrush(Color.FromArgb(226, 238, 255)))
                {
                                        string fpsText = CurrentMaxFps > 0 ? (CurrentMaxFps.ToString() + " fps") : L10n.T("不限帧");
                                        string desc = MirrorOpen
                                            ? "键盘鼠标可直接操作；点击按钮可关闭整机窗口。"
                                            : ("低延迟镜像，键鼠直控 · 当前帧率上限 " + (L10n.IsEnglish && CurrentMaxFps <= 0 ? "Auto" : (CurrentMaxFps > 0 ? (CurrentMaxFps.ToString() + " fps") : "不限帧")));
                                        g.DrawString(L10n.T(desc), descFont, descBrush, new PointF(24f, btnTop - 28));
                }
                // Right tablet illustration
                float cx = Width - 150f;
                float cy = Height / 2f + 2f;
                if (Width >= 540)
                {
                    GraphicsState state = g.Save();
                    g.TranslateTransform(cx, cy);
                    g.RotateTransform(-5.5f);
                    RectangleF bezel = new RectangleF(-106, -64, 212, 132);
                    using (GraphicsPath bp = OverlayDrawing.Rounded(bezel, 19f))
                    using (SolidBrush dark = new SolidBrush(Color.FromArgb(11, 27, 63))) g.FillPath(dark, bp);
                    using (GraphicsPath rp = OverlayDrawing.Rounded(bezel, 19f))
                    using (Pen rim = new Pen(Color.FromArgb(120, 255, 255, 255), 1.2f)) g.DrawPath(rim, rp);
                    RectangleF screen = new RectangleF(-98, -56, 196, 116);
                    using (GraphicsPath sp = OverlayDrawing.Rounded(screen, 13f))
                    using (LinearGradientBrush sb = new LinearGradientBrush(screen, Color.FromArgb(220, 234, 255), Color.FromArgb(214, 227, 255), 60f))
                        g.FillPath(sb, sp);
                    using (Font timeFont = new Font("Segoe UI", 16F, FontStyle.Bold))
                    using (SolidBrush darkText = new SolidBrush(Color.FromArgb(18, 35, 74)))
                    {
                        g.DrawString(DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture), timeFont, darkText, -84, -47);
                    }
                    using (Font smallFont = new Font("Microsoft YaHei UI", 6.5F, FontStyle.Regular))
                    using (SolidBrush subText = new SolidBrush(Color.FromArgb(90, 110, 155)))
                    {
                        g.DrawString(L10n.T("主屏实时镜像"), smallFont, subText, -83, -14);
                    }
                    Color[] appColors = new Color[] {
                        Color.FromArgb(249, 115, 22), Color.FromArgb(234, 88, 12), Color.FromArgb(99, 102, 241), Color.FromArgb(250, 204, 21),
                        Color.FromArgb(236, 72, 153), Color.FromArgb(71, 85, 105), Color.FromArgb(56, 189, 248), Color.FromArgb(20, 184, 166)
                    };
                    for (int i = 0; i < 8; i++)
                    {
                        float ax = -82 + (i % 4) * 44;
                        float ay = 14 + (i / 4) * 21;
                        RectangleF tile = new RectangleF(ax, ay, 15, 15);
                        using (GraphicsPath tp = OverlayDrawing.Rounded(tile, 4f))
                        using (SolidBrush tb = new SolidBrush(appColors[i])) g.FillPath(tb, tp);
                    }
                    g.Restore(state);
                    // Floating connection pill
                    string pillText = L10n.T(string.IsNullOrEmpty(DeviceOnlineText) ? "已连接" : DeviceOnlineText);
                    using (Font pillFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold))
                    {
                        Size pillTextSize = TextRenderer.MeasureText(g, pillText, pillFont, new Size(200, 30), TextFormatFlags.NoPrefix);
                        int pw = pillTextSize.Width + 30;
                        RectangleF pill = new RectangleF(Width - pw - 18, 12, pw, 26);
                        using (GraphicsPath pp = OverlayDrawing.Rounded(pill, 13f)) using (SolidBrush pb = new SolidBrush(Color.White)) g.FillPath(pb, pp);
                        using (SolidBrush dot = new SolidBrush(UiThemeColors.SuccessDot())) g.FillEllipse(dot, pill.Left + 10, pill.Top + 10, 6, 6);
                        TextRenderer.DrawText(g, pillText, pillFont, new Rectangle((int)pill.Left + 21, (int)pill.Top, pillTextSize.Width + 4, 26),
                            Color.FromArgb(29, 41, 57), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }
                    // Bottom window chip
                    string shortDev = string.IsNullOrEmpty(DeviceName) ? "整机窗口" : DeviceName;
                    if (shortDev.Length > 10) shortDev = shortDev.Substring(0, 10);
                    string chipText = shortDev + " · " + L10n.T("整机投屏");
                    using (Font chipFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Bold))
                    {
                        Size cs = TextRenderer.MeasureText(g, chipText, chipFont, new Size(260, 30), TextFormatFlags.NoPrefix);
                        int cw = cs.Width + 44;
                        RectangleF chip = new RectangleF(Width - cw - 12, Height - 42, cw, 30);
                        using (GraphicsPath cp = OverlayDrawing.Rounded(chip, 10f)) using (SolidBrush cb = new SolidBrush(Color.FromArgb(248, 250, 255))) g.FillPath(cb, cp);
                        RectangleF tileBox = new RectangleF(chip.Left + 5, chip.Top + 5, 20, 20);
                        using (GraphicsPath tp = OverlayDrawing.Rounded(tileBox, 6f))
                        using (LinearGradientBrush tb = new LinearGradientBrush(tileBox, Color.FromArgb(37, 99, 235), Color.FromArgb(56, 189, 248), 45f))
                            g.FillPath(tb, tp);
                        UiIcons.Draw(g, "whole", new RectangleF(tileBox.Left + 2.5f, tileBox.Top + 2.5f, 15, 15), Color.White);
                        TextRenderer.DrawText(g, chipText, chipFont, new Rectangle((int)chip.Left + 30, (int)chip.Top, cs.Width + 4, 30),
                            Color.FromArgb(29, 41, 57), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    }
                }
                g.ResetClip();
            }
        }
    }
    public class ModernSlider : Control
    {
        private int _stopCount = 4;
        private int _selectedIndex;
        private string _caption = "";
        private string _valueText = "";
        private string[] _tickLabels = new string[0];
        private bool _nightMode;
        private bool _dragging;
        public event EventHandler SelectedIndexChanged;
        public string Caption
        {
            get { return _caption; }
            set { _caption = value ?? ""; AccessibleName = value; Invalidate(); }
        }
        public string ValueText
        {
            get { return _valueText; }
            set { _valueText = value ?? ""; AccessibleDescription = value; Text = value; Invalidate(); }
        }
        public string[] TickLabels
        {
            get { return _tickLabels; }
            set { _tickLabels = value ?? new string[0]; Invalidate(); }
        }
        public int StopCount
        {
            get { return _stopCount; }
            set { _stopCount = Math.Max(2, value); Invalidate(); }
        }
        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = Math.Max(0, Math.Min(_stopCount - 1, value));
                if (clamped != _selectedIndex)
                {
                    _selectedIndex = clamped;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }
        public bool NightMode
        {
            get { return _nightMode; }
            set { _nightMode = value; Invalidate(); }
        }
        public ModernSlider()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Height = 88;
        }
        private float TrackLeft { get { return 10f; } }
        private float TrackRight { get { return Math.Max(20f, Width - 10f); } }
        private float ThumbX
        {
            get
            {
                if (_stopCount <= 1) return TrackLeft;
                float t = (float)_selectedIndex / (_stopCount - 1);
                return TrackLeft + (TrackRight - TrackLeft) * t;
            }
        }
        private void PickFromX(int x)
        {
            float t = (x - TrackLeft) / Math.Max(1f, TrackRight - TrackLeft);
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            SelectedIndex = (int)Math.Round(t * (_stopCount - 1));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _dragging = true; Focus(); PickFromX(e.X); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) PickFromX(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) { if (SelectedIndex > 0) SelectedIndex--; e.Handled = true; }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) { if (SelectedIndex < _stopCount - 1) SelectedIndex++; e.Handled = true; }
            base.OnKeyDown(e);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Color bg = Parent != null ? Parent.BackColor : UiThemeColors.CardBg(_nightMode);
            e.Graphics.Clear(bg);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Color bg = Parent != null ? Parent.BackColor : UiThemeColors.CardBg(_nightMode);
            g.Clear(bg);
            using (Font capFont = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold))
            using (SolidBrush capBrush = new SolidBrush(UiThemeColors.Text(_nightMode)))
            {
                g.DrawString(_caption, capFont, capBrush, 0, 0);
            }
            using (Font valFont = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, _valueText, valFont, new Rectangle(Width - 220, 1, 220, 22), _nightMode ? Color.FromArgb(110, 168, 255) : Color.FromArgb(47, 107, 255),
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
            float ty = 37f;
            float th = 5f;
            RectangleF fullTrack = new RectangleF(TrackLeft, ty - th / 2f, TrackRight - TrackLeft, th);
            using (GraphicsPath fp = OverlayDrawing.Rounded(fullTrack, th / 2f))
            using (SolidBrush fb = new SolidBrush(_nightMode ? Color.FromArgb(43, 56, 84) : Color.FromArgb(231, 235, 242)))
                g.FillPath(fb, fp);
            float tx = ThumbX;
            if (tx > TrackLeft)
            {
                RectangleF activeTrack = new RectangleF(TrackLeft, ty - th / 2f, tx - TrackLeft, th);
                using (GraphicsPath ap = OverlayDrawing.Rounded(activeTrack, th / 2f))
                using (SolidBrush ab = new SolidBrush(_nightMode ? Color.FromArgb(77, 141, 255) : Color.FromArgb(47, 107, 255)))
                    g.FillPath(ab, ap);
            }
            // Outer blue ring + white center
            Color accent = _nightMode ? Color.FromArgb(110, 168, 255) : Color.FromArgb(47, 107, 255);
            using (SolidBrush ring = new SolidBrush(accent)) g.FillEllipse(ring, tx - 9f, ty - 9f, 18f, 18f);
            using (SolidBrush inner = new SolidBrush(Color.White)) g.FillEllipse(inner, tx - 6.2f, ty - 6.2f, 12.4f, 12.4f);
            using (Font tickFont = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular))
            {
                Color tickColor = UiThemeColors.SubtleMuted(_nightMode);
                int n = Math.Max(1, _tickLabels.Length);
                for (int i = 0; i < n; i++)
                {
                    string label = i < _tickLabels.Length ? _tickLabels[i] : "";
                    if (label.Length == 0) continue;
                    float pos = n == 1 ? 0f : (float)i / (n - 1);
                    int lx = (int)(TrackLeft + (TrackRight - TrackLeft) * pos);
                    TextFormatFlags flags = pos < 0.05f ? (TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix)
                        : (pos > 0.95f ? (TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix) : (TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix));
                    int rx = pos < 0.05f ? lx : (pos > 0.95f ? lx - 40 : lx - 30);
                    int rw = pos < 0.05f ? 50 : (pos > 0.95f ? 50 : 60);
                    TextRenderer.DrawText(g, label, tickFont, new Rectangle(rx, 52, rw, 20), tickColor, flags);
                }
            }
        }
    }
    public class ModernDropdown : Control
    {
        private readonly List<string> _items = new List<string>();
        private int _selectedIndex;
        private bool _nightMode;
        private bool _hover;
        private ModernDropdownPopup _popup;
        public event EventHandler SelectedIndexChanged;
        public List<string> Items { get { return _items; } }
        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int c = Math.Max(0, Math.Min(Math.Max(0, _items.Count - 1), value));
                if (c != _selectedIndex)
                {
                    _selectedIndex = c;
                    Text = CurrentText;
                    if (!string.IsNullOrEmpty(Caption)) AccessibleName = Caption;
                    AccessibleDescription = CurrentText;
                    Invalidate();
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
            }
        }
        public bool NightMode
        {
            get { return _nightMode; }
            set { _nightMode = value; Invalidate(); }
        }
        public string Caption { get; set; }
        public ModernDropdown()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Height = 34;
        }
        public string CurrentText
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : ""; }
        }
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { Focus(); TogglePopup(); }
            base.OnMouseDown(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { TogglePopup(); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { SelectedIndex = Math.Max(0, _selectedIndex - 1); e.Handled = true; }
            base.OnKeyDown(e);
        }
        public void TogglePopup()
        {
            if (_popup != null && !_popup.IsDisposed) { _popup.Close(); _popup = null; return; }
            if (_items.Count == 0) return;
            _popup = new ModernDropdownPopup(_items, _selectedIndex, _nightMode, Width);
            _popup.ItemPicked += delegate(object s, int idx)
            {
                SelectedIndex = idx;
                if (_popup != null) { _popup.Close(); _popup = null; }
            };
            _popup.FormClosed += delegate { _popup = null; };
            Point p = PointToScreen(new Point(0, Height + 5));
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int ph = _popup.Height;
            if (p.Y + ph > wa.Bottom) p = PointToScreen(new Point(0, -ph - 5));
            if (p.X + Width > wa.Right) p.X = wa.Right - Width;
            _popup.Location = p;
            _popup.Show(this.FindForm());
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = Parent != null ? Parent.BackColor : UiThemeColors.CardBg(_nightMode);
            g.Clear(bg);
            Color fill = _nightMode ? Color.FromArgb(24, 35, 60) : Color.FromArgb(248, 250, 253);
            if (_hover && Enabled) fill = _nightMode ? Color.FromArgb(31, 45, 76) : Color.FromArgb(238, 244, 255);
            Color border = _hover ? UiThemeColors.Accent(_nightMode) : (_nightMode ? Color.FromArgb(44, 60, 92) : Color.FromArgb(222, 229, 239));
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
            using (GraphicsPath path = OverlayDrawing.Rounded(rect, 11f))
            {
                using (SolidBrush fb = new SolidBrush(fill)) g.FillPath(fb, path);
                using (Pen pen = new Pen(border, 1f)) g.DrawPath(pen, path);
            }
            if (Text != CurrentText) Text = CurrentText;
            if (!string.IsNullOrEmpty(Caption)) AccessibleName = Caption;
            AccessibleDescription = CurrentText;
            using (Font font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular))
            {
                TextRenderer.DrawText(g, CurrentText, font, new Rectangle(13, 0, Math.Max(10, Width - 44), Height), UiThemeColors.Text(_nightMode),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
            using (Pen pen = new Pen(UiThemeColors.Muted(_nightMode), 1.5f))
            {
                pen.StartCap = LineCap.Round; pen.EndCap = LineCap.Round;
                float cx = Width - 19f, cy = Height / 2f - 1f;
                g.DrawLine(pen, cx - 4f, cy - 2f, cx, cy + 2f);
                g.DrawLine(pen, cx, cy + 2f, cx + 4f, cy - 2f);
            }
        }
    }
    public class ModernDropdownPopup : Form
    {
        private readonly ListBox _list;
        public event EventHandler<int> ItemPicked;
        public ModernDropdownPopup(List<string> items, int selectedIndex, bool nightMode, int width)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            Width = Math.Max(160, width);
            Height = Math.Min(240, items.Count * 34 + 12);
            BackColor = nightMode ? Color.FromArgb(24, 35, 60) : Color.White;
            _list = new ListBox();
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 34;
            _list.BorderStyle = BorderStyle.None;
            _list.Font = new Font("Microsoft YaHei UI", 9F);
            _list.BackColor = BackColor;
            _list.ForeColor = nightMode ? Color.FromArgb(232, 240, 255) : Color.FromArgb(16, 24, 40);
            _list.Location = new Point(5, 5);
            _list.Size = new Size(Width - 10, Height - 10);
            _list.IntegralHeight = false;
            foreach (string it in items) _list.Items.Add(it);
            if (selectedIndex >= 0 && selectedIndex < items.Count) _list.SelectedIndex = selectedIndex;
            _list.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                Color rowBg = sel ? (nightMode ? Color.FromArgb(23, 42, 80) : Color.FromArgb(234, 241, 255)) : BackColor;
                using (SolidBrush b = new SolidBrush(rowBg))
                    e.Graphics.FillRectangle(b, new Rectangle(e.Bounds.X, e.Bounds.Y + 1, e.Bounds.Width, e.Bounds.Height - 2));
                TextRenderer.DrawText(e.Graphics, items[e.Index], _list.Font, new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 20, e.Bounds.Height),
                    nightMode ? Color.FromArgb(232, 240, 255) : Color.FromArgb(16, 24, 40),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            _list.Click += delegate
            {
                int idx = _list.SelectedIndex;
                if (idx >= 0 && ItemPicked != null) ItemPicked(this, idx);
            };
            _list.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && _list.SelectedIndex >= 0)
                {
                    int idx = _list.SelectedIndex;
                    if (ItemPicked != null) ItemPicked(this, idx);
                }
            };
            Controls.Add(_list);
            Deactivate += delegate { try { Close(); } catch { } };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (Pen p = new Pen(Color.FromArgb(210, 220, 236))) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { _list.Focus(); } catch { }
        }
    }
    public class SearchBoxPanel : Panel
    {
        private readonly Pen _iconPen = new Pen(Color.FromArgb(152, 162, 179), 1.7f);
        public SearchBoxPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width > 4 && Height > 4)
            {
                using (GraphicsPath p = OverlayDrawing.Rounded(new RectangleF(0f, 0f, Width, Height), Height / 2f))
                {
                    Region old = Region;
                    Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            }
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color bc = Color.FromArgb(226, 232, 242);
            if (BackColor.ToArgb() != Color.White.ToArgb()) bc = Color.FromArgb(43, 58, 88);
            using (GraphicsPath bp = OverlayDrawing.Rounded(rect, Height / 2f))
            using (Pen borderPen = new Pen(bc, 1f)) g.DrawPath(borderPen, bp);
            _iconPen.Color = BackColor.ToArgb() == Color.White.ToArgb() ? Color.FromArgb(140, 152, 170) : Color.FromArgb(148, 163, 190);
            float cy = Height / 2f;
            g.DrawEllipse(_iconPen, 14f, cy - 5f, 10f, 10f);
            g.DrawLine(_iconPen, 22f, cy + 3f, 26f, cy + 7f);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { _iconPen.Dispose(); }
            base.Dispose(disposing);
        }
    }
    public class NoFocusScrollPanel : Panel
    {
        protected override Point ScrollToControl(Control activeControl)
        {
            return this.DisplayRectangle.Location;
        }
    }
    public sealed class ScrollBarStripPanel : Panel
    {
        public ScrollBarStripPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
    }
    public sealed class ModernScrollOverlay : IDisposable
    {
        private const int SB_VERT = 1;
        private const uint SIF_ALL = 0x0017;
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct SCROLLINFO
        {
            public int cbSize;
            public uint fMask;
            public int nMin;
            public int nMax;
            public uint nPage;
            public int nPos;
            public int nTrackPos;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr hwnd, int bar, ref SCROLLINFO si);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        private readonly Panel _clipHost;
        private readonly ScrollableControl _scroll;
        private readonly bool _adjustWidth;
        private readonly Panel _bar;
        private readonly Timer _timer;
        private bool _dragging;
        private int _dragOffsetY;
        private bool _adjustingWidth;
        private float _thumbTop;
        private float _thumbHeight;
        public ModernScrollOverlay(Panel clipHost, ScrollableControl scrollControl, string barRoleTag, bool adjustInnerWidth)
        {
            _clipHost = clipHost;
            _scroll = scrollControl;
            _adjustWidth = adjustInnerWidth;
            _bar = new ScrollBarStripPanel();
            _bar.Width = 14;
            _bar.Height = Math.Max(10, _clipHost.ClientSize.Height);
            _bar.Margin = new Padding(0);
            _bar.Tag = barRoleTag;
            _bar.BackColor = _clipHost.BackColor;
            _bar.TabStop = false;
            _bar.Cursor = Cursors.Default;
            _bar.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bg = new SolidBrush(_bar.BackColor)) e.Graphics.FillRectangle(bg, e.ClipRectangle);
                DrawThumb(e.Graphics, false);
            };
            _bar.MouseEnter += delegate { _bar.Invalidate(); };
            _bar.MouseLeave += delegate { if (!_dragging) _bar.Invalidate(); };
            _bar.MouseDown += OnBarMouseDown;
            _bar.MouseMove += OnBarMouseMove;
            _bar.MouseUp += OnBarMouseUp;
            _bar.MouseWheel += OnWheel;
            _clipHost.Controls.Add(_bar);
            _bar.Dock = DockStyle.None;
            _bar.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            _bar.BringToFront();
            _clipHost.MouseWheel += OnWheel;
            if (_adjustWidth)
            {
                _scroll.ClientSizeChanged += delegate { AdjustInnerWidth(); };
            }
            _scroll.Layout += delegate { UpdateBarBounds(); };
            _timer = new Timer();
            _timer.Interval = 120;
            _timer.Tick += delegate { UpdateBarBounds(); };
            _timer.Start();
        }
        private int GetMaxPosition()
        {
            int fromApi = 0;
            try
            {
                SCROLLINFO si = new SCROLLINFO();
                si.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(SCROLLINFO));
                si.fMask = SIF_ALL;
                if (GetScrollInfo(_scroll.Handle, SB_VERT, ref si))
                {
                    long m = (long)si.nMax - (long)si.nPage + 1L;
                    fromApi = (int)Math.Max(0L, Math.Min(int.MaxValue, m));
                }
            }
            catch { }
            int fromManaged = 0;
            try
            {
                fromManaged = Math.Max(0, _scroll.VerticalScroll.Maximum - _scroll.VerticalScroll.LargeChange + 1);
            }
            catch { }
            return Math.Max(fromApi, fromManaged);
        }
        private int CurrentPosition()
        {
            return Math.Max(0, -_scroll.AutoScrollPosition.Y);
        }
        private void ScrollTo(int pos)
        {
            int max = GetMaxPosition();
            if (pos < 0) pos = 0;
            if (pos > max) pos = max;
            _scroll.AutoScrollPosition = new Point(0, pos);
            UpdateBarBounds();
            _bar.Invalidate();
        }
        private void DrawThumb(Graphics g, bool invalidateOnly)
        {
            int max = GetMaxPosition();
            float h = _bar.Height;
            float thumbH = Math.Max(28f, h * Math.Min(1f, (h / Math.Max(1f, h + max))));
            float maxThumbTravel = Math.Max(1f, h - thumbH - 4f);
            float cur = CurrentPosition();
            float ratio = max > 0 ? Math.Min(1f, (float)cur / max) : 0f;
            float top = 2f + maxThumbTravel * ratio;
            _thumbTop = top;
            _thumbHeight = thumbH;
            if (max <= 0) return;
            Color thumbColor = _bar.BackColor.R < 60
                ? Color.FromArgb(74, 92, 128)
                : Color.FromArgb(198, 206, 218);
            if (_dragging) thumbColor = UiThemeColors.Accent(false);
            using (GraphicsPath p = OverlayDrawing.Rounded(new RectangleF(4f, top, 6f, thumbH), 3f))
            using (SolidBrush b = new SolidBrush(thumbColor)) g.FillPath(b, p);
        }
        private void UpdateBarBounds()
        {
            if (_bar == null || _bar.IsDisposed) return;
            if (_adjustWidth) AdjustInnerWidth();
            int targetH = Math.Max(10, _clipHost.ClientSize.Height);
            int leftPos = Math.Max(0, _clipHost.ClientSize.Width - 14);
            if (_bar.Bounds != new Rectangle(leftPos, 0, 14, targetH))
                _bar.SetBounds(leftPos, 0, 14, targetH);
            _bar.BackColor = _clipHost.BackColor;
            if (_bar.IsHandleCreated)
                SetWindowPos(_bar.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
            _bar.BringToFront();
            _bar.Invalidate();
        }
        private void AdjustInnerWidth()
        {
            if (_adjustingWidth || _scroll == null || _scroll.IsDisposed) return;
            _adjustingWidth = true;
            try
            {
                int outerW = _clipHost.ClientSize.Width;
                if (outerW < 50) return;
                // Setting ClientSize lets WinForms expand outer Width to include hidden native scrollbar
                // on the right (outside clip bounds) while inner client width stays exactly outerW.
                int targetH = Math.Max(10, _clipHost.ClientSize.Height);
                int pushExtra = SystemInformation.VerticalScrollBarWidth + 4;
                int wantedW = outerW + pushExtra;
                if (_scroll.ClientSize.Width != wantedW || _scroll.ClientSize.Height != targetH)
                    _scroll.ClientSize = new Size(wantedW, targetH);
            }
            catch { }
            finally { _adjustingWidth = false; }
        }
        private void OnBarMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int max = GetMaxPosition();
            if (max <= 0) return;
            if (e.Y >= _thumbTop && e.Y <= _thumbTop + _thumbHeight)
            {
                _dragging = true;
                _dragOffsetY = e.Y - (int)_thumbTop;
            }
            else
            {
                // Click on track: page toward position
                int trackH = Math.Max(1, _bar.Height - (int)_thumbHeight - 4);
                int target = (int)((long)(e.Y - _thumbHeight / 2f) / Math.Max(1f, trackH) * max);
                ScrollTo(target);
                _dragging = true;
                _dragOffsetY = (int)(_thumbHeight / 2f);
            }
            _bar.Invalidate();
        }
        private void OnBarMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            int max = GetMaxPosition();
            float track = Math.Max(1f, _bar.Height - _thumbHeight - 4f);
            float top = e.Y - _dragOffsetY;
            int target = (int)(top / track * max);
            ScrollTo(target);
        }
        private void OnBarMouseUp(object sender, MouseEventArgs e)
        {
            _dragging = false;
            _bar.Invalidate();
        }
        private void OnWheel(object sender, MouseEventArgs e)
        {
            int delta = -e.Delta;
            int step = Math.Max(60, _scroll.VerticalScroll.SmallChange * 3);
            int next = CurrentPosition() + (delta / 120) * step;
            ScrollTo(next);
        }
        public void Dispose()
        {
            try { _timer.Stop(); _timer.Dispose(); } catch { }
            try { if (_bar != null && !_bar.IsDisposed) _bar.Dispose(); } catch { }
        }
    }

    /// <summary>
    /// Opaque loading veil for the app grid: fills the card background and draws a rotating
    /// accent ring while the device app catalog is being fetched.
    /// </summary>
    public class AppLoadingOverlay : Control
    {
        private float _angle;
        private bool _nightMode;
        private float _fadeProgress;

        public float Angle
        {
            get { return _angle; }
            set { _angle = value; Invalidate(); }
        }
        public bool NightMode
        {
            get { return _nightMode; }
            set { _nightMode = value; BackColor = UiThemeColors.CardBg(value); Invalidate(); }
        }

        public AppLoadingOverlay()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            TabStop = false;
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        public bool IsCrossFading { get { return _fadeProgress > 0f; } }

        public void BeginCrossFade()
        {
            // DWM layered child-window alpha: zero CPU repaint during fade, underlying real list shows through.
            int ex = GetWindowLong(Handle, -20);
            SetWindowLong(Handle, -20, ex | 0x80000);
            _fadeProgress = 0.001f;
            SetLayeredWindowAttributes(Handle, 0, 255, 0x2);
        }
        public void SetCrossFadeProgress(float progress)
        {
            _fadeProgress = Math.Max(0f, Math.Min(1f, progress));
            byte alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round((1f - _fadeProgress) * 255f)));
            SetLayeredWindowAttributes(Handle, 0, alpha, 0x2);
        }
        public void EndCrossFade()
        {
            _fadeProgress = 0f;
            int ex = GetWindowLong(Handle, -20);
            SetWindowLong(Handle, -20, ex & ~0x80000);
        }
        private void ClearFadeFrames() { EndCrossFade(); }
        protected override void Dispose(bool disposing)
        {
            if (disposing) ClearFadeFrames();
            base.Dispose(disposing);
        }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Never skip WM_ERASEBKGND: skipping background erase leaves a 1px system gray
            // (128,128,128) border line on the top and left edges of the veil.
            Color bg = UiThemeColors.CardBg(_nightMode);
            using (SolidBrush clear = new SolidBrush(bg)) e.Graphics.FillRectangle(clear, e.ClipRectangle);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            Color bg = UiThemeColors.CardBg(_nightMode);
            using (SolidBrush clear = new SolidBrush(bg)) g.FillRectangle(clear, ClientRectangle);

            float cx = Width / 2f;
            float cy = Height / 2f;
            float radius = 22f;
            using (SolidBrush halo = new SolidBrush(UiThemeColors.AccentSoftBg(_nightMode)))
                g.FillEllipse(halo, cx - radius - 8f, cy - radius - 8f, (radius + 8f) * 2f, (radius + 8f) * 2f);
            using (Pen track = new Pen(UiThemeColors.AccentSoftBorder(_nightMode), 3.0f))
                g.DrawEllipse(track, cx - radius, cy - radius, radius * 2f, radius * 2f);
            using (Pen arc = new Pen(UiThemeColors.Accent(_nightMode), 3.2f))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                g.DrawArc(arc, cx - radius, cy - radius, radius * 2f, radius * 2f, _angle, 88f);
            }
        }
    }

    public sealed class ToolboxPopupMenu : Form
    {
        private sealed class MenuEntry
        {
            public string Text;
            public EventHandler OnClick;
            public bool IsSeparator;
        }

        private sealed class MenuRow : Control
        {
            private readonly bool _dark;
            private readonly Color _textColor;
            private readonly Color _bg;
            private readonly Color _hoverBg;
            private readonly Color _accent;
            private bool _hover;
            private bool _pressed;

            public MenuRow(string text, bool dark, Color bg, Color textColor, Color hoverBg, Color accent)
            {
                _dark = dark;
                _bg = bg;
                _textColor = textColor;
                _hoverBg = hoverBg;
                _accent = accent;
                Text = text;
                Height = 36;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bgBrush = new SolidBrush(_bg)) g.FillRectangle(bgBrush, ClientRectangle);
                if (_hover || _pressed)
                {
                    RectangleF rr = new RectangleF(2f, 1f, Math.Max(4, Width - 4), Math.Max(4, Height - 2));
                    using (GraphicsPath path = OverlayDrawing.Rounded(rr, 8f))
                    using (SolidBrush hb = new SolidBrush(_hoverBg)) g.FillPath(hb, path);
                }
                Color fg = _hover ? _accent : _textColor;
                Rectangle textRect = new Rectangle(14, 0, Math.Max(10, Width - 28), Height);
                TextRenderer.DrawText(g, Text, Font, textRect, fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }

        private sealed class SeparatorLine : Control
        {
            private readonly Color _lineColor;
            private readonly Color _bg;
            public SeparatorLine(Color bg, Color line)
            {
                _bg = bg; _lineColor = line;
                Height = 9;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                using (SolidBrush b = new SolidBrush(_bg)) e.Graphics.FillRectangle(b, ClientRectangle);
                using (Pen p = new Pen(_lineColor, 1f))
                    e.Graphics.DrawLine(p, 12, Height / 2, Math.Max(12, Width - 12), Height / 2);
            }
        }

        private readonly List<MenuEntry> _entries = new List<MenuEntry>();
        private readonly bool _dark;
        private int _contentWidth = 316;

        public ToolboxPopupMenu(bool darkMode)
        {
            _dark = darkMode;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Microsoft YaHei UI", 9.5F);
            ThemePalette p = AppTheme.For(darkMode);
            BackColor = p.CardBg;
            Padding = new Padding(6);
        }

        public void AddItem(string text, EventHandler handler)
        {
            _entries.Add(new MenuEntry { Text = text, OnClick = handler });
        }

        public void AddSeparator()
        {
            _entries.Add(new MenuEntry { IsSeparator = true });
        }

        public void ShowNear(Control anchor, IWin32Window owner)
        {
            ThemePalette p = AppTheme.For(_dark);
            int maxTextW = 0;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                foreach (MenuEntry en in _entries)
                {
                    if (en.IsSeparator) continue;
                    Size sz = TextRenderer.MeasureText(g, en.Text, Font, new Size(600, 60), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    if (sz.Width > maxTextW) maxTextW = sz.Width;
                }
            }
            _contentWidth = Math.Max(276, Math.Min(440, maxTextW + 56));
            int bodyH = 12;
            foreach (MenuEntry en in _entries) bodyH += en.IsSeparator ? 9 : 36;

            Controls.Clear();
            int y = 6;
            foreach (MenuEntry en in _entries)
            {
                if (en.IsSeparator)
                {
                    SeparatorLine sep = new SeparatorLine(p.CardBg, p.CardBorder);
                    sep.SetBounds(6, y, _contentWidth - 12, 9);
                    Controls.Add(sep);
                    y += 9;
                }
                else
                {
                    MenuRow row = new MenuRow(en.Text, _dark, p.CardBg, p.Text, UiThemeColors.AccentSoftBg(_dark), p.Accent);
                    row.Font = Font;
                    row.SetBounds(6, y, _contentWidth - 12, 36);
                    EventHandler toRun = en.OnClick;
                    row.Click += delegate
                    {
                        try { Close(); } catch { }
                        if (toRun != null) toRun(this, EventArgs.Empty);
                    };
                    Controls.Add(row);
                    y += 36;
                }
            }
            ClientSize = new Size(_contentWidth, Math.Max(40, bodyH));

            Rectangle wa = Screen.FromControl(anchor).WorkingArea;
            Point below = anchor.PointToScreen(new Point(0, anchor.Height + 4));
            int nx = below.X;
            int ny = below.Y;
            if (ny + Height > wa.Bottom) ny = anchor.PointToScreen(new Point(0, -Height - 4)).Y;
            if (nx + Width > wa.Right) nx = wa.Right - Width;
            if (nx < wa.Left) nx = wa.Left;
            if (ny < wa.Top) ny = wa.Top;
            Location = new Point(nx, ny);
            Show(owner);
            Activate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            ThemePalette p = AppTheme.For(_dark);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Math.Max(1, Width - 1), Math.Max(1, Height - 1));
            using (GraphicsPath path = OverlayDrawing.Rounded(r, 12f))
            using (SolidBrush b = new SolidBrush(p.CardBg)) g.FillPath(b, path);
            using (GraphicsPath path = OverlayDrawing.Rounded(r, 12f))
            using (Pen pen = new Pen(p.CardBorder, 1f)) g.DrawPath(pen, path);
            base.OnPaint(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            try { Close(); } catch { }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                try { Close(); } catch { }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
