using System.Windows.Forms;

internal sealed partial class TrayTypingContext
{
    private void LoadInitialPreferences()
    {
        UserPreferences preferences = Localization.LoadPreferences();
        language = preferences.Language;
        typingSpeed = preferences.Speed;
        syncingOptions = true;
        scancodeMode.Checked = preferences.ScancodeMode;
        pasteMode.Checked = preferences.PasteMode;
        autoPasteMultiline.Checked = preferences.AutoPasteMultiline;
        UpdateSpeedCheckmarks();
        syncingOptions = false;
    }

    private void InitializeMenu()
    {
        armItem.Click += delegate { TriggerArmOrCancel(); };
        stop.Click += delegate { Finish(TrayStatusKey.Stopped); };
        scancodeMode.CheckedChanged += delegate
        {
            if (syncingOptions) return;
            syncingOptions = true;
            if (scancodeMode.Checked) pasteMode.Checked = false;
            syncingOptions = false;
            PersistAndSyncOptions();
        };
        pasteMode.CheckedChanged += delegate
        {
            if (syncingOptions) return;
            syncingOptions = true;
            if (pasteMode.Checked) scancodeMode.Checked = false;
            syncingOptions = false;
            PersistAndSyncOptions();
        };
        autoPasteMultiline.CheckedChanged += delegate
        {
            if (!syncingOptions) PersistAndSyncOptions();
        };
        speedFast.Click += delegate { SetSpeed(TypingSpeed.Fast, true); };
        speedStandard.Click += delegate { SetSpeed(TypingSpeed.Standard, true); };
        speedSlow.Click += delegate { SetSpeed(TypingSpeed.Slow, true); };
        guideItem.Click += delegate { ShowGuideForm(); };
        languageItem.Click += delegate { ToggleLanguage(); };
        exitItem.Click += delegate { ExitThread(); };

        speedMenu.DropDownItems.Add(speedFast);
        speedMenu.DropDownItems.Add(speedStandard);
        speedMenu.DropDownItems.Add(speedSlow);

        menu.Items.Add(statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(armItem);
        menu.Items.Add(stop);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(scancodeMode);
        menu.Items.Add(pasteMode);
        menu.Items.Add(autoPasteMultiline);
        menu.Items.Add(speedMenu);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(guideItem);
        menu.Items.Add(languageItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);
    }

    private void SetOptionsEnabled(bool enabled)
    {
        scancodeMode.Enabled = enabled;
        pasteMode.Enabled = enabled;
        autoPasteMultiline.Enabled = enabled;
        speedMenu.Enabled = enabled;
        if (guideForm != null && !guideForm.IsDisposed) guideForm.SetOptionsEnabled(enabled);
    }

    private UserPreferences SnapshotPreferences()
    {
        return new UserPreferences
        {
            Language = language,
            PasteMode = pasteMode.Checked,
            ScancodeMode = scancodeMode.Checked,
            AutoPasteMultiline = autoPasteMultiline.Checked,
            Speed = typingSpeed
        };
    }

    private void PersistAndSyncOptions()
    {
        Localization.SavePreferences(SnapshotPreferences());
        if (guideForm != null && !guideForm.IsDisposed) guideForm.SyncFromPreferences();
    }

    private void ApplyPreferencesFromGuide(UserPreferences next)
    {
        bool languageChanged = next.Language != language;
        language = next.Language;
        typingSpeed = next.Speed;
        syncingOptions = true;
        scancodeMode.Checked = next.ScancodeMode;
        pasteMode.Checked = next.PasteMode;
        autoPasteMultiline.Checked = next.AutoPasteMultiline;
        UpdateSpeedCheckmarks();
        syncingOptions = false;
        Localization.SavePreferences(SnapshotPreferences());
        if (languageChanged) ApplyLanguage();
        else if (guideForm != null && !guideForm.IsDisposed) guideForm.SyncFromPreferences();
    }

    internal void SetSpeed(TypingSpeed nextSpeed, bool persist)
    {
        typingSpeed = nextSpeed;
        UpdateSpeedCheckmarks();
        if (persist) PersistAndSyncOptions();
        else if (guideForm != null && !guideForm.IsDisposed) guideForm.SyncFromPreferences();
    }

    private void UpdateSpeedCheckmarks()
    {
        speedFast.Checked = typingSpeed == TypingSpeed.Fast;
        speedStandard.Checked = typingSpeed == TypingSpeed.Standard;
        speedSlow.Checked = typingSpeed == TypingSpeed.Slow;
    }

    private void ToggleLanguage()
    {
        SetLanguage(language == UiLanguage.En ? UiLanguage.Zh : UiLanguage.En, true);
    }

    internal void SetLanguage(UiLanguage nextLanguage, bool persist)
    {
        language = nextLanguage;
        if (persist) Localization.SavePreferences(SnapshotPreferences());
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        armItem.Text = Localization.MenuArm(language);
        stop.Text = Localization.MenuStop(language);
        scancodeMode.Text = Localization.MenuScancodeMode(language);
        pasteMode.Text = Localization.MenuPasteMode(language);
        autoPasteMultiline.Text = Localization.MenuAutoPasteMultiline(language);
        speedMenu.Text = Localization.MenuSpeed(language);
        speedFast.Text = Localization.SpeedOption(language, TypingSpeed.Fast);
        speedStandard.Text = Localization.SpeedOption(language, TypingSpeed.Standard);
        speedSlow.Text = Localization.SpeedOption(language, TypingSpeed.Slow);
        guideItem.Text = Localization.MenuGuide(language);
        languageItem.Text = Localization.MenuToggleLanguage(language);
        exitItem.Text = Localization.MenuExit(language);
        SetStatus(lastStatus);
        if (guideForm != null && !guideForm.IsDisposed) guideForm.RefreshLanguage();
    }

    private void ShowGuideForm()
    {
        if (guideForm == null || guideForm.IsDisposed)
            guideForm = new SketchbookGuideForm(idleIcon, SnapshotPreferences, ApplyPreferencesFromGuide);
        guideForm.RefreshLanguage();
        guideForm.SetOptionsEnabled(phase == Phase.Idle);
        guideForm.Show();
        guideForm.BringToFront();
        guideForm.Activate();
    }

    private void SetStatus(TrayStatusKey status)
    {
        lastStatus = status;
        icon.Text = Localization.TrayTooltip(language, status);
        statusItem.Text = Localization.StatusPrefix(language) + Localization.StatusText(language, status);
    }
}
