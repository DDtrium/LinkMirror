using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace ScrcpyManager
{
    /// <summary>
    /// Colors shared by the main window, dialogs, overlay bars and title-bar buttons.
    /// Light mode keeps the original light look; dark mode is the optional night theme.
    /// </summary>
    public sealed class ThemePalette
    {
        public bool Dark;
        public Color WindowBg;
        public Color DialogBg;
        public Color CardBg;
        public Color CardBorder;
        public Color Text;
        public Color Muted;
        public Color InputBg;
        public Color ButtonBg;
        public Color ButtonHover;
        public Color ButtonPressed;
        public Color ButtonBorder;
        public Color Accent;
        public Color SelectionBg;
        public Color HeaderBg;
        public Color TileBg;
        public Color TileHover;
        public Color TileSelected;
        public Color TileOpenText;
        public Color Danger;
        public Color Error;
        public Color TitleBar;
        public Color TitleBarText;
    }
    public static class AppTheme
    {
        public static readonly ThemePalette Light = CreateLight();
        public static readonly ThemePalette Dark = CreateDark();
        public static ThemePalette For(bool nightMode)
        {
            return nightMode ? Dark : Light;
        }
        private static ThemePalette CreateLight()
        {
            ThemePalette p = new ThemePalette();
            p.Dark = false;
            p.WindowBg = Color.FromArgb(242, 245, 250);
            p.DialogBg = Color.FromArgb(248, 250, 253);
            p.CardBg = Color.White;
            p.CardBorder = Color.FromArgb(232, 237, 245);
            p.Text = Color.FromArgb(16, 24, 40);
            p.Muted = Color.FromArgb(102, 112, 133);
            p.InputBg = Color.White;
            p.ButtonBg = Color.FromArgb(245, 247, 251);
            p.ButtonHover = Color.FromArgb(236, 243, 255);
            p.ButtonPressed = Color.FromArgb(222, 235, 255);
            p.ButtonBorder = Color.FromArgb(221, 228, 238);
            p.Accent = Color.FromArgb(47, 107, 255);
            p.SelectionBg = Color.FromArgb(237, 244, 255);
            p.HeaderBg = Color.FromArgb(248, 250, 253);
            p.TileBg = Color.White;
            p.TileHover = Color.FromArgb(244, 248, 255);
            p.TileSelected = Color.FromArgb(234, 241, 255);
            p.TileOpenText = Color.FromArgb(7, 148, 85);
            p.Danger = Color.FromArgb(229, 72, 77);
            p.Error = Color.FromArgb(229, 72, 77);
            p.TitleBar = Color.White;
            p.TitleBarText = Color.FromArgb(16, 24, 40);
            return p;
        }
        private static ThemePalette CreateDark()
        {
            ThemePalette p = new ThemePalette();
            p.Dark = true;
            p.WindowBg = Color.FromArgb(11, 16, 32);
            p.DialogBg = Color.FromArgb(17, 24, 43);
            p.CardBg = Color.FromArgb(17, 24, 43);
            p.CardBorder = Color.FromArgb(33, 45, 72);
            p.Text = Color.FromArgb(232, 240, 255);
            p.Muted = Color.FromArgb(143, 160, 189);
            p.InputBg = Color.FromArgb(22, 31, 53);
            p.ButtonBg = Color.FromArgb(27, 39, 65);
            p.ButtonHover = Color.FromArgb(34, 50, 82);
            p.ButtonPressed = Color.FromArgb(42, 63, 105);
            p.ButtonBorder = Color.FromArgb(48, 66, 102);
            p.Accent = Color.FromArgb(110, 168, 255);
            p.SelectionBg = Color.FromArgb(22, 40, 79);
            p.HeaderBg = Color.FromArgb(20, 28, 49);
            p.TileBg = Color.FromArgb(17, 24, 43);
            p.TileHover = Color.FromArgb(22, 34, 60);
            p.TileSelected = Color.FromArgb(23, 42, 80);
            p.TileOpenText = Color.FromArgb(110, 231, 183);
            p.Danger = Color.FromArgb(248, 113, 113);
            p.Error = Color.FromArgb(248, 113, 113);
            p.TitleBar = Color.FromArgb(17, 24, 43);
            p.TitleBarText = Color.FromArgb(232, 240, 255);
            return p;
        }
    }

    /// <summary>
    /// Shared styling entry point for context/toolbox/tray menus so they match the modern card UI.
    /// Call from menu construction and from Opening/theme-change handlers.
    /// </summary>
    public static class ModernMenuStyle
    {
        public static void Apply(ContextMenuStrip menu, bool nightMode)
        {
            if (menu == null) return;
            ThemePalette p = AppTheme.For(nightMode);
            menu.Renderer = new ModernMenuRenderer(nightMode);
            menu.BackColor = p.CardBg;
            menu.ForeColor = p.Text;
            menu.Font = new Font("Microsoft YaHei UI", 9.5F);
            menu.Padding = new Padding(6);
            menu.DropShadowEnabled = true;
            foreach (ToolStripItem item in menu.Items)
            {
                item.BackColor = p.CardBg;
                item.ForeColor = p.Text;
                ToolStripMenuItem mi = item as ToolStripMenuItem;
                if (mi != null)
                {
                    mi.Font = menu.Font;
                    mi.Padding = new Padding(12, 6, 14, 6);
                    mi.Margin = new Padding(2, 1, 2, 1);
                }
                else if (item is ToolStripSeparator)
                {
                    item.Margin = new Padding(10, 4, 10, 4);
                }
            }
            menu.Region = null;
        }

        internal static GraphicsPath RoundedPath(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0f || r.Width <= 1f || r.Height <= 1f) { path.AddRectangle(r); path.CloseFigure(); return path; }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.Left, r.Top, d, d, 180f, 90f);
            path.AddArc(r.Right - d, r.Top, d, d, 270f, 90f);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }

    public sealed class ModernMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly ThemePalette _p;
        public ModernMenuRenderer(bool nightMode) : base() { _p = AppTheme.For(nightMode); }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush brush = new SolidBrush(_p.CardBg))
            {
                g.FillRectangle(brush, 0, 0, e.ToolStrip.Width, e.ToolStrip.Height);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen pen = new Pen(_p.CardBorder, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(1, e.ToolStrip.Width - 1), Math.Max(1, e.ToolStrip.Height - 1));
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle b = e.Item.Bounds;
            using (SolidBrush bgBrush = new SolidBrush(_p.CardBg))
            {
                g.FillRectangle(bgBrush, b);
            }
            if (!e.Item.Enabled) return;

            Color fill = Color.Empty;
            if (e.Item.Pressed) fill = _p.ButtonPressed;
            else if (e.Item.Selected) fill = _p.ButtonHover;
            if (fill.IsEmpty) return;

            SmoothingMode prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rr = new RectangleF(b.Left + 4f, b.Top + 1f, Math.Max(4f, b.Width - 8f), Math.Max(4f, b.Height - 2f));
            using (GraphicsPath path = ModernMenuStyle.RoundedPath(rr, 8f))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
            }
            g.SmoothingMode = prev;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Color color = _p.Text;
            if (!e.Item.Enabled) color = _p.Muted;
            else if (e.Item.Selected) color = _p.Accent;
            else if (e.Item is ToolStripDropDownItem && ((ToolStripDropDownItem)e.Item).HasDropDownItems) color = _p.Text;

            Rectangle rc = new Rectangle(e.Item.Bounds.Left + 12, e.Item.Bounds.Top, Math.Max(10, e.Item.Bounds.Width - 20), e.Item.Bounds.Height);
            if (e.Item.Image != null)
            {
                rc = new Rectangle(e.TextRectangle.Left, e.Item.Bounds.Top, Math.Max(10, e.Item.Bounds.Right - e.TextRectangle.Left - 8), e.Item.Bounds.Height);
            }
            Font f = e.Item.Font != null ? e.Item.Font : e.ToolStrip.Font;
            TextRenderer.DrawText(e.Graphics, e.Item.Text, f, rc, color, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            // No checkbox column drawn; keep menu items clean and left-aligned with text.
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            Rectangle b = e.Item.Bounds;
            using (SolidBrush bgBrush = new SolidBrush(_p.CardBg))
            {
                e.Graphics.FillRectangle(bgBrush, b);
            }
            using (Pen pen = new Pen(_p.CardBorder, 1f))
            {
                int y = b.Top + b.Height / 2;
                e.Graphics.DrawLine(pen, b.Left + 10, y, b.Right - 10, y);
            }
        }
    }
}
