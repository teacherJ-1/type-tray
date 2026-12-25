using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class SketchbookUI
{
    internal static readonly Color PaperBg = Color.FromArgb(250, 246, 238);
    internal static readonly Color CardBg = Color.FromArgb(255, 253, 248);
    internal static readonly Color InkColor = Color.FromArgb(36, 41, 47);
    internal static readonly Color MutedInk = Color.FromArgb(95, 107, 122);
    internal static readonly Color ShadowColor = Color.FromArgb(214, 207, 194);
    internal static readonly Color AccentOrange = Color.FromArgb(230, 100, 36);
    internal static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
    internal static readonly Color BadgeBg = Color.FromArgb(254, 243, 231);

    internal static Icon CreateTrayIcon(bool active)
    {
        int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
        using (var bmp = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bmp))
        {
            g.ScaleTransform(size / 32f, size / 32f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color border = active ? AccentOrange : InkColor;
            Color fill = active ? Color.FromArgb(255, 247, 237) : PaperBg;

            using (var shadowPath = RoundedRect(new Rectangle(4, 5, 24, 24), 6))
            using (var shadowBrush = new SolidBrush(Color.FromArgb(140, 36, 41, 47)))
                g.FillPath(shadowBrush, shadowPath);

            using (var cardPath = RoundedRect(new Rectangle(2, 2, 24, 24), 6))
            using (var fillBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border, 2.4f))
            {
                g.FillPath(fillBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            using (var glyphPen = new Pen(border, 2.8f))
            {
                glyphPen.StartCap = LineCap.Round;
                glyphPen.EndCap = LineCap.Round;
                g.DrawLine(glyphPen, 9, 9, 19, 9);
                g.DrawLine(glyphPen, 14, 9, 14, 20);
            }

            if (active)
            {
                using (var dotBrush = new SolidBrush(AccentOrange))
                using (var dotBorder = new Pen(CardBg, 1.5f))
                {
                    g.FillEllipse(dotBrush, 21, 1, 9, 9);
                    g.DrawEllipse(dotBorder, 21, 1, 9, 9);
                }
            }

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using (Icon temp = Icon.FromHandle(hIcon))
                    return (Icon)temp.Clone();
            }
            finally
            {
                DestroyIcon(hIcon);
            }
        }
    }

    internal static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}

internal sealed class SketchbookCard : Panel
{
    internal SketchbookCard()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = SketchbookUI.PaperBg;
        Padding = new Padding(14, 12, 18, 16);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 28 || Height < 28) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var shadowRect = new Rectangle(3, 3, Width - 5, Height - 5);
        var cardRect = new Rectangle(1, 1, Width - 6, Height - 6);

        using (var shadowPath = SketchbookUI.RoundedRect(shadowRect, 10))
        using (var shadowBrush = new SolidBrush(SketchbookUI.ShadowColor))
            e.Graphics.FillPath(shadowBrush, shadowPath);

        using (var cardPath = SketchbookUI.RoundedRect(cardRect, 10))
        using (var fillBrush = new SolidBrush(SketchbookUI.CardBg))
        using (var borderPen = new Pen(SketchbookUI.InkColor, 1.8f))
        {
            e.Graphics.FillPath(fillBrush, cardPath);
            e.Graphics.DrawPath(borderPen, cardPath);
        }
    }
}
