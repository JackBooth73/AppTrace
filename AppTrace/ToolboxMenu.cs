using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AppTrace;

internal enum ToolboxIcon
{
    Startup,
    Checkup,
    Package,
    Quarantine,
    Snapshot,
    Protection
}

internal sealed class ToolboxMenu : ContextMenuStrip
{
    private readonly float _scale;
    private readonly Font _headingFont;
    private readonly Font _captionFont;

    internal int Px(float value) => Math.Max(1, (int)Math.Round(value * _scale));
    internal Font HeadingFont => _headingFont;
    internal Font CaptionFont => _captionFont;
    internal float UiScale => _scale;

    internal ToolboxMenu(int dpi)
    {
        _scale = Math.Max(0.75f, dpi / 96f) * Math.Max(1f, Theme.Scale);
        _headingFont = Theme.F("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
        _captionFont = Theme.F("Microsoft YaHei UI", 8.5f);
        Font = Theme.F("Microsoft YaHei UI", 10f);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        ShowImageMargin = false;
        ShowCheckMargin = false;
        Padding = new Padding(Px(1));
        AutoSize = false;
        Renderer = new ToolboxRenderer();
        AutoClose = true;
        Items.Add(new ToolStripLabel("工具箱")
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Size = new Size(Px(270), Px(30)),
            Font = _headingFont
        });
    }

    internal void AddTool(string text, ToolboxIcon icon, EventHandler action)
    {
        var item = new ToolStripMenuItem(text)
        {
            Tag = icon,
            AutoSize = false,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            Font = Font,
            ForeColor = Theme.Text,
            Size = new Size(Px(270), Px(38)),
            AccessibleName = text
        };
        item.Click += action;
        Items.Add(item);
    }

    internal void AddDivider()
    {
        Items.Add(new ToolStripSeparator
        {
            AutoSize = false,
            Margin = Padding.Empty,
            Size = new Size(Px(270), Px(11))
        });
    }

    internal void FitItems()
    {
        int width = Px(250);
        foreach (ToolStripItem item in Items)
        {
            if (item is ToolStripMenuItem)
            {
                int textWidth = TextRenderer.MeasureText(item.Text, item.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                width = Math.Max(width, textWidth + Px(58));
            }
        }
        int height = 0;
        foreach (ToolStripItem item in Items)
        {
            item.Size = new Size(width, item.Height);
            height += item.Height;
        }
        Size = new Size(width + Padding.Horizontal, height + Padding.Vertical);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (Width < 2 || Height < 2) return;
        using (GraphicsPath path = Gfx.RoundRect(new Rectangle(0, 0, Width, Height), Px(12)))
            Region = new Region(path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Font.Dispose();
            _headingFont.Dispose();
            _captionFont.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal sealed class ToolboxRenderer : ToolStripRenderer
{
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolboxMenu menu)) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Surface);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolboxMenu menu)) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Gfx.DrawRound(e.Graphics, Theme.Border, menu.ClientRectangle, menu.Px(12), 1f);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolboxMenu menu)) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Rectangle bounds = new Rectangle(0, 0, e.Item.Width, e.Item.Height);
        if (e.Item.Selected || e.Item.Pressed)
        {
            Color fill = Liquid.Mix(Theme.SurfaceHover, Theme.Accent, e.Item.Pressed ? 0.22f : 0.10f);
            Gfx.FillRound(g, fill, new Rectangle(menu.Px(1), menu.Px(2), bounds.Width - menu.Px(2), bounds.Height - menu.Px(4)), menu.Px(8));
        }
        int iconSize = menu.Px(26);
        Rectangle icon = new Rectangle(menu.Px(7), (bounds.Height - iconSize) / 2, iconSize, iconSize);
        Gfx.FillRound(g, Liquid.Mix(Theme.Surface2, Theme.Accent, Theme.Light ? 0.10f : 0.14f), icon, menu.Px(7));
        if (e.Item.Tag is ToolboxIcon kind)
            DrawIcon(g, icon, kind, Theme.AccentDim);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolboxMenu menu)) return;
        if (e.Item is ToolStripLabel)
        {
            int margin = menu.Px(9);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(e.Graphics, e.Text, menu.HeadingFont,
                new Rectangle(margin, 0, e.Item.Width / 2, e.Item.Height), Theme.StrongText, flags | TextFormatFlags.Left);
            TextRenderer.DrawText(e.Graphics, "快捷入口", menu.CaptionFont,
                new Rectangle(margin, 0, Math.Max(1, e.Item.Width - margin * 2), e.Item.Height), Theme.Muted, flags | TextFormatFlags.Right);
            return;
        }
        int left = menu.Px(43);
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont,
            new Rectangle(left, 0, Math.Max(1, e.Item.Width - left - menu.Px(8)), e.Item.Height),
            e.Item.Enabled ? Theme.Text : Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        if (!(e.ToolStrip is ToolboxMenu menu)) return;
        using (Pen pen = new Pen(Theme.Border))
            e.Graphics.DrawLine(pen, menu.Px(7), e.Item.Height / 2, e.Item.Width - menu.Px(7), e.Item.Height / 2);
    }

    private static void DrawIcon(Graphics g, Rectangle box, ToolboxIcon kind, Color color)
    {
        GraphicsState state = g.Save();
        try
        {
            float size = box.Width * 0.62f;
            g.TranslateTransform(box.X + (box.Width - size) / 2, box.Y + (box.Height - size) / 2);
            g.ScaleTransform(size / 20f, size / 20f);
            using (Pen pen = new Pen(color, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (kind)
                {
                    case ToolboxIcon.Startup:
                        g.DrawLine(pen, 2, 5, 17, 5);
                        g.DrawLine(pen, 2, 10, 10, 10);
                        g.DrawLine(pen, 2, 15, 8, 15);
                        g.DrawEllipse(pen, 11, 10, 8, 8);
                        g.DrawLines(pen, new[] { new PointF(15, 12), new PointF(15, 14), new PointF(17, 15) });
                        break;
                    case ToolboxIcon.Checkup:
                        g.DrawLines(pen, new[] { new PointF(1, 11), new PointF(5, 11), new PointF(8, 4), new PointF(12, 16), new PointF(15, 9), new PointF(19, 9) });
                        break;
                    case ToolboxIcon.Package:
                        g.DrawLines(pen, new[] { new PointF(2, 6), new PointF(10, 2), new PointF(18, 6), new PointF(18, 15), new PointF(10, 19), new PointF(2, 15), new PointF(2, 6), new PointF(10, 10), new PointF(18, 6) });
                        g.DrawLine(pen, 10, 10, 10, 19);
                        break;
                    case ToolboxIcon.Quarantine:
                        g.DrawRectangle(pen, 3, 7, 14, 11);
                        g.DrawRectangle(pen, 2, 3, 16, 4);
                        g.DrawLine(pen, 8, 11, 12, 11);
                        break;
                    case ToolboxIcon.Snapshot:
                        g.DrawLines(pen, new[] { new PointF(3, 3), new PointF(3, 17), new PointF(18, 17) });
                        g.DrawLines(pen, new[] { new PointF(6, 13), new PointF(10, 9), new PointF(13, 11), new PointF(18, 4) });
                        break;
                    case ToolboxIcon.Protection:
                        g.DrawPolygon(pen, new[] { new PointF(10, 2), new PointF(17, 5), new PointF(16, 12), new PointF(13, 16), new PointF(10, 18), new PointF(7, 16), new PointF(4, 12), new PointF(3, 5) });
                        g.DrawLines(pen, new[] { new PointF(7, 10), new PointF(9, 12), new PointF(13, 8) });
                        break;
                }
            }
        }
        finally { g.Restore(state); }
    }
}
