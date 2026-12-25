using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed class SketchbookGuideForm : Form
{
    private readonly Func<UserPreferences> getPreferences;
    private readonly Action<UserPreferences> applyPreferences;

    private readonly TableLayoutPanel root = new TableLayoutPanel();
    private readonly Label titleLabel = new Label();
    private readonly Label subtitleLabel = new Label();
    private readonly Button langButton = new Button();
    private readonly Label stepsHeading = new Label();
    private readonly Label stepsBody = new Label();
    private readonly Label optionsHeading = new Label();
    private readonly CheckBox scancodeCheckBox = new CheckBox();
    private readonly CheckBox pasteCheckBox = new CheckBox();
    private readonly CheckBox autoPasteMultilineCheckBox = new CheckBox();
    private readonly Label speedLabel = new Label();
    private readonly ComboBox speedComboBox = new ComboBox();
    private readonly Label stopBadge = new Label();
    private readonly Label multiLineNote = new Label();
    private readonly Label footerLabel = new Label();
    private readonly Button closeButton = new Button();
    private readonly List<Font> ownedFonts = new List<Font>();
    private bool syncing;

    internal SketchbookGuideForm(
        Icon appIcon,
        Func<UserPreferences> getPreferences,
        Action<UserPreferences> applyPreferences)
    {
        this.getPreferences = getPreferences;
        this.applyPreferences = applyPreferences;

        Icon = appIcon;
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = SketchbookUI.PaperBg;
        ForeColor = SketchbookUI.InkColor;
        CancelButton = closeButton;
        Font = TrackFont("Segoe UI", 9.5f, FontStyle.Regular);

        BuildLayout();
        ResumeLayout(true);
        RefreshLanguage();
        PerformLayout();
    }

    private Font TrackFont(string family, float size, FontStyle style)
    {
        var font = new Font(family, size, style);
        ownedFonts.Add(font);
        return font;
    }

    private void ApplyFonts(UiLanguage lang)
    {
        string family = lang == UiLanguage.Zh ? "Microsoft YaHei UI" : "Segoe UI";
        var oldFonts = new List<Font>(ownedFonts);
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

    protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
    {
        base.ScaleControl(factor, specified);
        UpdateWrapWidths();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (Font font in ownedFonts) font.Dispose();
        ownedFonts.Clear();
        base.Dispose(disposing);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    internal void SetOptionsEnabled(bool enabled)
    {
        scancodeCheckBox.Enabled = enabled;
        pasteCheckBox.Enabled = enabled;
        autoPasteMultilineCheckBox.Enabled = enabled;
        speedComboBox.Enabled = enabled;
    }

    private void BuildLayout()
    {
        root.AutoSize = true;
        root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        root.Dock = DockStyle.Fill;
        root.Padding = new Padding(16);
        root.ColumnCount = 1;
        root.RowCount = 4;
        root.MinimumSize = new Size(492, 0);
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++) root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildStepsCard(), 0, 1);
        root.Controls.Add(BuildOptionsCard(), 0, 2);
        root.Controls.Add(BuildFooter(), 0, 3);
        Controls.Add(root);
    }

    private Control BuildHeader()
    {
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, 10) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var titles = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        titleLabel.AutoSize = true;
        titleLabel.ForeColor = SketchbookUI.InkColor;
        titleLabel.Text = "TypeTray";
        titleLabel.Margin = new Padding(0, 0, 0, 2);

        subtitleLabel.AutoSize = true;
        subtitleLabel.ForeColor = SketchbookUI.MutedInk;
        subtitleLabel.Margin = Padding.Empty;
        titles.Controls.Add(titleLabel);
        titles.Controls.Add(subtitleLabel);

        langButton.AutoSize = true;
        langButton.MinimumSize = new Size(68, 28);
        langButton.Padding = new Padding(8, 2, 8, 2);
        langButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        langButton.FlatStyle = FlatStyle.Flat;
        langButton.FlatAppearance.BorderColor = SketchbookUI.InkColor;
        langButton.FlatAppearance.BorderSize = 1;
        langButton.BackColor = SketchbookUI.CardBg;
        langButton.ForeColor = SketchbookUI.InkColor;
        langButton.Cursor = Cursors.Hand;
        langButton.Click += delegate { UpdatePreferences(delegate(UserPreferences p) { p.Language = p.Language == UiLanguage.En ? UiLanguage.Zh : UiLanguage.En; }); };

        header.Controls.Add(titles, 0, 0);
        header.Controls.Add(langButton, 1, 0);
        return header;
    }

    private Control BuildStepsCard()
    {
        var stepsCard = new SketchbookCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
        var inner = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, BackColor = SketchbookUI.CardBg, ColumnCount = 1, RowCount = 2 };
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inner.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        inner.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        stepsHeading.AutoSize = true;
        stepsHeading.ForeColor = SketchbookUI.AccentOrange;
        stepsHeading.BackColor = SketchbookUI.CardBg;
        stepsHeading.Margin = new Padding(0, 0, 0, 4);

        stepsBody.AutoSize = true;
        stepsBody.ForeColor = SketchbookUI.InkColor;
        stepsBody.BackColor = SketchbookUI.CardBg;
        stepsBody.Margin = Padding.Empty;

        inner.Controls.Add(stepsHeading, 0, 0);
        inner.Controls.Add(stepsBody, 0, 1);
        stepsCard.Controls.Add(inner);
        return stepsCard;
    }

    private Control BuildOptionsCard()
    {
        var card = new SketchbookCard { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };
        var inner = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, BackColor = SketchbookUI.CardBg, ColumnCount = 1, RowCount = 7 };
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 7; i++) inner.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        optionsHeading.AutoSize = true;
        optionsHeading.ForeColor = SketchbookUI.AccentBlue;
        optionsHeading.BackColor = SketchbookUI.CardBg;
        optionsHeading.Margin = new Padding(0, 0, 0, 6);

        ConfigureOptionCheckBox(scancodeCheckBox);
        scancodeCheckBox.CheckedChanged += delegate
        {
            if (!syncing)
                UpdatePreferences(delegate(UserPreferences p) { p.ScancodeMode = scancodeCheckBox.Checked; if (p.ScancodeMode) p.PasteMode = false; });
        };

        ConfigureOptionCheckBox(pasteCheckBox);
        pasteCheckBox.CheckedChanged += delegate
        {
            if (!syncing)
                UpdatePreferences(delegate(UserPreferences p) { p.PasteMode = pasteCheckBox.Checked; if (p.PasteMode) p.ScancodeMode = false; });
        };

        ConfigureOptionCheckBox(autoPasteMultilineCheckBox);
        autoPasteMultilineCheckBox.CheckedChanged += delegate
        {
            if (!syncing)
                UpdatePreferences(delegate(UserPreferences p) { p.AutoPasteMultiline = autoPasteMultilineCheckBox.Checked; });
        };

        var speedRow = new FlowLayoutPanel { AutoSize = true, BackColor = SketchbookUI.CardBg, Margin = new Padding(0, 4, 0, 6), WrapContents = false };
        speedLabel.AutoSize = true;
        speedLabel.BackColor = SketchbookUI.CardBg;
        speedLabel.ForeColor = SketchbookUI.InkColor;
        speedLabel.Margin = new Padding(0, 5, 8, 0);

        speedComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
        speedComboBox.Width = 150;
        speedComboBox.SelectedIndexChanged += delegate
        {
            if (!syncing && speedComboBox.SelectedIndex >= 0)
            {
                TypingSpeed chosen = speedComboBox.SelectedIndex == 0 ? TypingSpeed.Fast : speedComboBox.SelectedIndex == 2 ? TypingSpeed.Slow : TypingSpeed.Standard;
                UpdatePreferences(delegate(UserPreferences p) { p.Speed = chosen; });
            }
        };
        speedRow.Controls.Add(speedLabel);
        speedRow.Controls.Add(speedComboBox);

        stopBadge.AutoSize = true;
        stopBadge.Dock = DockStyle.Fill;
        stopBadge.BackColor = SketchbookUI.BadgeBg;
        stopBadge.ForeColor = SketchbookUI.AccentOrange;
        stopBadge.Padding = new Padding(6, 4, 6, 4);
        stopBadge.Margin = new Padding(0, 2, 0, 6);

        multiLineNote.AutoSize = true;
        multiLineNote.ForeColor = SketchbookUI.MutedInk;
        multiLineNote.BackColor = SketchbookUI.CardBg;
        multiLineNote.Margin = Padding.Empty;

        inner.Controls.Add(optionsHeading, 0, 0);
        inner.Controls.Add(scancodeCheckBox, 0, 1);
        inner.Controls.Add(pasteCheckBox, 0, 2);
        inner.Controls.Add(autoPasteMultilineCheckBox, 0, 3);
        inner.Controls.Add(speedRow, 0, 4);
        inner.Controls.Add(stopBadge, 0, 5);
        inner.Controls.Add(multiLineNote, 0, 6);
        card.Controls.Add(inner);
        return card;
    }

    private Control BuildFooter()
    {
        var footer = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        footerLabel.AutoSize = true;
        footerLabel.Anchor = AnchorStyles.Left;
        footerLabel.ForeColor = SketchbookUI.MutedInk;
        footerLabel.Margin = new Padding(0, 6, 8, 0);

        closeButton.AutoSize = true;
        closeButton.MinimumSize = new Size(104, 30);
        closeButton.Padding = new Padding(10, 2, 10, 2);
        closeButton.Anchor = AnchorStyles.Right;
        closeButton.FlatStyle = FlatStyle.Flat;
        closeButton.FlatAppearance.BorderColor = SketchbookUI.InkColor;
        closeButton.FlatAppearance.BorderSize = 1;
        closeButton.BackColor = SketchbookUI.InkColor;
        closeButton.ForeColor = SketchbookUI.CardBg;
        closeButton.Cursor = Cursors.Hand;
        closeButton.Click += delegate { Hide(); };

        footer.Controls.Add(footerLabel, 0, 0);
        footer.Controls.Add(closeButton, 1, 0);
        return footer;
    }

    private static void ConfigureOptionCheckBox(CheckBox box)
    {
        box.AutoSize = true;
        box.BackColor = SketchbookUI.CardBg;
        box.ForeColor = SketchbookUI.InkColor;
        box.Margin = new Padding(0, 2, 0, 2);
    }

    private void UpdateWrapWidths()
    {
        int cardInnerWidth = Math.Max(320, root.MinimumSize.Width - root.Padding.Horizontal - 40);
        stepsBody.MaximumSize = new Size(cardInnerWidth, 0);
        stopBadge.MaximumSize = new Size(cardInnerWidth, 0);
        multiLineNote.MaximumSize = new Size(cardInnerWidth, 0);
    }

    private void UpdatePreferences(Action<UserPreferences> mutate)
    {
        UserPreferences current = getPreferences();
        mutate(current);
        applyPreferences(current);
    }

    internal void RefreshLanguage()
    {
        UserPreferences prefs = getPreferences();
        UiLanguage lang = prefs.Language;
        SuspendLayout();
        ApplyFonts(lang);
        UpdateWrapWidths();

        Text = Localization.GuideTitle(lang);
        subtitleLabel.Text = Localization.GuideSubtitle(lang);
        langButton.Text = Localization.GuideLangButton(lang);
        stepsHeading.Text = Localization.GuideStepsHeading(lang);
        stepsBody.Text = Localization.GuideStepsBody(lang);
        optionsHeading.Text = Localization.GuideOptionsHeading(lang);
        scancodeCheckBox.Text = Localization.MenuScancodeMode(lang);
        pasteCheckBox.Text = Localization.MenuPasteMode(lang);
        autoPasteMultilineCheckBox.Text = Localization.MenuAutoPasteMultiline(lang);
        speedLabel.Text = Localization.MenuSpeed(lang);
        stopBadge.Text = Localization.GuideStopBadge(lang);
        multiLineNote.Text = Localization.GuideMultiLineNote(lang);
        footerLabel.Text = Localization.GuideFooter(lang);
        closeButton.Text = Localization.GuideCloseButton(lang);

        syncing = true;
        speedComboBox.Items.Clear();
        speedComboBox.Items.Add(Localization.SpeedOption(lang, TypingSpeed.Fast));
        speedComboBox.Items.Add(Localization.SpeedOption(lang, TypingSpeed.Standard));
        speedComboBox.Items.Add(Localization.SpeedOption(lang, TypingSpeed.Slow));
        syncing = false;

        SyncFromPreferences();
        ResumeLayout(true);
        PerformLayout();
    }

    internal void SyncFromPreferences()
    {
        UserPreferences prefs = getPreferences();
        syncing = true;
        scancodeCheckBox.Checked = prefs.ScancodeMode;
        pasteCheckBox.Checked = prefs.PasteMode;
        autoPasteMultilineCheckBox.Checked = prefs.AutoPasteMultiline;
        speedComboBox.SelectedIndex = prefs.Speed == TypingSpeed.Fast ? 0 : prefs.Speed == TypingSpeed.Slow ? 2 : 1;
        syncing = false;
    }
}
