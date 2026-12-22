using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class SketchbookUI
{
    // Sketchbook Design System palette
    internal static readonly Color PaperBg = Color.FromArgb(250, 246, 238);      // #FAF6EE
    internal static readonly Color CardBg = Color.FromArgb(255, 253, 248);       // #FFFDF8
    internal static readonly Color InkColor = Color.FromArgb(36, 41, 47);        // #24292F
    internal static readonly Color MutedInk = Color.FromArgb(95, 107, 122);      // #5F6B7A
    internal static readonly Color ShadowColor = Color.FromArgb(214, 207, 194);  // #D6CFC2
    internal static readonly Color AccentOrange = Color.FromArgb(230, 100, 36);  // #E66424
    internal static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);    // #3B82F6
    internal static readonly Color BadgeBg = Color.FromArgb(254, 243, 231);      // Soft warm badge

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

            // Sketch offset shadow
            using (var shadowPath = RoundedRect(new Rectangle(4, 5, 24, 24), 6))
            using (var shadowBrush = new SolidBrush(Color.FromArgb(140, 36, 41, 47)))
            {
                g.FillPath(shadowBrush, shadowPath);
            }

            // Keycap card body
            using (var cardPath = RoundedRect(new Rectangle(2, 2, 24, 24), 6))
            using (var fillBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border, 2.4f))
            {
                g.FillPath(fillBrush, cardPath);
                g.DrawPath(borderPen, cardPath);
            }

            // Crisp "T" key glyph
            using (var glyphPen = new Pen(border, 2.8f))
            {
                glyphPen.StartCap = LineCap.Round;
                glyphPen.EndCap = LineCap.Round;
                g.DrawLine(glyphPen, 9, 9, 19, 9);
                g.DrawLine(glyphPen, 14, 9, 14, 20);
            }

            // Active armed/typing indicator dot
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
                {
                    return (Icon)temp.Clone();
                }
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
        BackColor = SketchbookUI.PaperBg;
        Padding = new Padding(14, 12, 16, 14);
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
        {
            e.Graphics.FillPath(shadowBrush, shadowPath);
        }

        using (var cardPath = SketchbookUI.RoundedRect(cardRect, 10))
        using (var fillBrush = new SolidBrush(SketchbookUI.CardBg))
        using (var borderPen = new Pen(SketchbookUI.InkColor, 1.8f))
        {
            e.Graphics.FillPath(fillBrush, cardPath);
            e.Graphics.DrawPath(borderPen, cardPath);
        }
    }
}

internal sealed class SketchbookGuideForm : Form
{
    private readonly Func<UiLanguage> getLanguage;
    private readonly Action onToggleLanguage;
    private readonly Func<bool> getPasteMode;
    private readonly Action<bool> setPasteMode;

    private readonly Label titleLabel = new Label();
    private readonly Label subtitleLabel = new Label();
    private readonly Button langButton = new Button();
    private readonly Label stepsHeading = new Label();
    private readonly Label stepsBody = new Label();
    private readonly Label optionsHeading = new Label();
    private readonly CheckBox pasteCheckBox = new CheckBox();
    private readonly Label stopBadge = new Label();
    private readonly Label multiLineNote = new Label();
    private readonly Label footerLabel = new Label();
    private readonly Button closeButton = new Button();
    private bool syncing;
    private readonly System.Collections.Generic.List<Font> ownedFonts = new System.Collections.Generic.List<Font>();
    private bool allowClose = false;

    internal SketchbookGuideForm(
        Icon appIcon,
        Func<UiLanguage> getLanguage,
        Action onToggleLanguage,
        Func<bool> getPasteMode,
        Action<bool> setPasteMode)
    {
        this.getLanguage = getLanguage;
        this.onToggleLanguage = onToggleLanguage;
        this.getPasteMode = getPasteMode;
        this.setPasteMode = setPasteMode;

        Icon = appIcon;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SketchbookUI.PaperBg;
        ForeColor = SketchbookUI.InkColor;
        ClientSize = new Size(460, 390);
        CancelButton = closeButton;
        Font = TrackFont("Segoe UI", 9.5f, FontStyle.Regular);

        BuildLayout();
        RefreshLanguage();
        ResumeLayout(false);
        PerformLayout();
    }

    private Font TrackFont(string family, float size, FontStyle style)
    { Font font = new Font(family, size, style); ownedFonts.Add(font); return font; }

    private void ApplyFonts(UiLanguage lang)
    {
        string family = lang == UiLanguage.Zh ? "Microsoft YaHei UI" : "Segoe UI";
        System.Collections.Generic.List<Font> oldFonts = new System.Collections.Generic.List<Font>(ownedFonts);
        ownedFonts.Clear();
        Font = TrackFont(family, 9.5f, FontStyle.Regular);
        titleLabel.Font = TrackFont(family, 13.5f, FontStyle.Bold);
        subtitleLabel.Font = TrackFont(family, 8.8f, FontStyle.Regular);
        langButton.Font = TrackFont(family, 8.8f, FontStyle.Bold);
        stepsHeading.Font = TrackFont(family, 9.5f, FontStyle.Bold);
        optionsHeading.Font = TrackFont(family, 9.5f, FontStyle.Bold);
        stopBadge.Font = TrackFont(family, 8.4f, FontStyle.Bold);
        multiLineNote.Font = TrackFont(family, 8.2f, FontStyle.Regular);
        footerLabel.Font = TrackFont(family, 8.2f, FontStyle.Regular);
        closeButton.Font = TrackFont(family, 8.8f, FontStyle.Bold);
        foreach (Font font in oldFonts) font.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (Font font in ownedFonts) font.Dispose();
        ownedFonts.Clear();
        base.Dispose(disposing);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !allowClose) { e.Cancel = true; Hide(); }
        base.OnFormClosing(e);
    }

    internal void SetOptionsEnabled(bool enabled) { pasteCheckBox.Enabled = enabled; }

    private void BuildLayout()
    {
        titleLabel.Location = new Point(20, 16);
        titleLabel.AutoSize = true;
        titleLabel.ForeColor = SketchbookUI.InkColor;
        titleLabel.Text = "TypeTray";

        subtitleLabel.Location = new Point(20, 44);
        subtitleLabel.AutoSize = true;
        subtitleLabel.ForeColor = SketchbookUI.MutedInk;

        langButton.Location = new Point(372, 18);
        langButton.Size = new Size(68, 28);
        langButton.FlatStyle = FlatStyle.Flat;
        langButton.FlatAppearance.BorderColor = SketchbookUI.InkColor;
        langButton.FlatAppearance.BorderSize = 1;
        langButton.BackColor = SketchbookUI.CardBg;
        langButton.ForeColor = SketchbookUI.InkColor;
        langButton.Cursor = Cursors.Hand;
        langButton.Click += delegate { onToggleLanguage(); };

        var stepsCard = new SketchbookCard();
        stepsCard.Location = new Point(18, 72);
        stepsCard.Size = new Size(424, 118);

        stepsHeading.Location = new Point(14, 10);
        stepsHeading.AutoSize = true;
        stepsHeading.ForeColor = SketchbookUI.AccentOrange;
        stepsHeading.BackColor = SketchbookUI.CardBg;

        stepsBody.Location = new Point(14, 34);
        stepsBody.Size = new Size(392, 72);
        stepsBody.ForeColor = SketchbookUI.InkColor;
        stepsBody.BackColor = SketchbookUI.CardBg;

        stepsCard.Controls.Add(stepsHeading);
        stepsCard.Controls.Add(stepsBody);

        var optionsCard = new SketchbookCard();
        optionsCard.Location = new Point(18, 200);
        optionsCard.Size = new Size(424, 128);

        optionsHeading.Location = new Point(14, 10);
        optionsHeading.AutoSize = true;
        optionsHeading.ForeColor = SketchbookUI.AccentBlue;
        optionsHeading.BackColor = SketchbookUI.CardBg;

        pasteCheckBox.Location = new Point(16, 34);
        pasteCheckBox.AutoSize = true;
        pasteCheckBox.BackColor = SketchbookUI.CardBg;
        pasteCheckBox.ForeColor = SketchbookUI.InkColor;
        pasteCheckBox.CheckedChanged += delegate
        {
            if (!syncing)
                setPasteMode(pasteCheckBox.Checked);
        };

        stopBadge.Location = new Point(14, 62);
        stopBadge.Size = new Size(392, 24);
        stopBadge.BackColor = SketchbookUI.BadgeBg;
        stopBadge.ForeColor = SketchbookUI.AccentOrange;
        stopBadge.TextAlign = ContentAlignment.MiddleLeft;
        stopBadge.Padding = new Padding(6, 0, 6, 0);

        multiLineNote.Location = new Point(14, 92);
        multiLineNote.Size = new Size(392, 28);
        multiLineNote.ForeColor = SketchbookUI.MutedInk;
        multiLineNote.BackColor = SketchbookUI.CardBg;

        optionsCard.Controls.Add(optionsHeading);
        optionsCard.Controls.Add(pasteCheckBox);
        optionsCard.Controls.Add(stopBadge);
        optionsCard.Controls.Add(multiLineNote);

        footerLabel.Location = new Point(20, 344);
        footerLabel.Size = new Size(310, 26);
        footerLabel.ForeColor = SketchbookUI.MutedInk;
        footerLabel.TextAlign = ContentAlignment.MiddleLeft;

        closeButton.Location = new Point(338, 340);
        closeButton.Size = new Size(104, 30);
        closeButton.FlatStyle = FlatStyle.Flat;
        closeButton.FlatAppearance.BorderColor = SketchbookUI.InkColor;
        closeButton.FlatAppearance.BorderSize = 1;
        closeButton.BackColor = SketchbookUI.InkColor;
        closeButton.ForeColor = SketchbookUI.CardBg;
        closeButton.Cursor = Cursors.Hand;
        closeButton.Click += delegate { Hide(); };

        Controls.Add(titleLabel);
        Controls.Add(subtitleLabel);
        Controls.Add(langButton);
        Controls.Add(stepsCard);
        Controls.Add(optionsCard);
        Controls.Add(footerLabel);
        Controls.Add(closeButton);
    }

    internal void RefreshLanguage()
    {
        UiLanguage lang = getLanguage();
        ApplyFonts(lang);
        Text = Localization.GuideTitle(lang);
        subtitleLabel.Text = Localization.GuideSubtitle(lang);
        langButton.Text = Localization.GuideLangButton(lang);
        stepsHeading.Text = Localization.GuideStepsHeading(lang);
        stepsBody.Text = Localization.GuideStepsBody(lang);
        optionsHeading.Text = Localization.GuideOptionsHeading(lang);
        pasteCheckBox.Text = Localization.MenuPasteMode(lang);
        stopBadge.Text = Localization.GuideStopBadge(lang);
        multiLineNote.Text = Localization.GuideMultiLineNote(lang);
        footerLabel.Text = Localization.GuideFooter(lang);
        closeButton.Text = Localization.GuideCloseButton(lang);
        SyncPasteCheckbox();
    }

    internal void SyncPasteCheckbox()
    {
        syncing = true;
        pasteCheckBox.Checked = getPasteMode();
        syncing = false;
    }
}
