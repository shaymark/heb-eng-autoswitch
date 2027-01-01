namespace AutoSwitch;

internal sealed class SettingsForm : Form
{
    private readonly CheckBox _enabled = new() { AutoSize = true };
    private readonly CheckBox _launch = new() { AutoSize = true };
    private readonly CheckBox _debug = new() { AutoSize = true };
    private readonly TrackBar _sensitivity = new() { Minimum = 1, Maximum = 5, TickFrequency = 1, Width = 220 };
    private readonly TextBox _hotkey = new() { Width = 220 };
    private readonly TextBox _excluded = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Width = 420, Height = 140 };
    private readonly ComboBox _language = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160 };
    private readonly Label _privacy = new() { AutoSize = true, MaximumSize = new Size(420, 0) };
    private readonly Label _sensLabel = new() { AutoSize = true };
    private readonly Label _hotkeyLabel = new() { AutoSize = true };
    private readonly Label _excludedLabel = new() { AutoSize = true };
    private readonly Label _languageLabel = new() { AutoSize = true };
    private readonly Button _save = new() { AutoSize = true };
    private readonly Button _close = new() { AutoSize = true };

    public event EventHandler? Saved;
    private bool _reloading;

    public SettingsForm()
    {
        Width = 500;
        Height = 620;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Build();
        Reload();
    }

    public void Reload()
    {
        _reloading = true;
        try
        {
            ReloadCore();
        }
        finally
        {
            _reloading = false;
        }
    }

    private void ReloadCore()
    {
        Text = Loc.T("settingsTitle");
        RightToLeft = Loc.IsRtl ? RightToLeft.Yes : RightToLeft.No;
        RightToLeftLayout = Loc.IsRtl;
        _enabled.Text = Loc.T("enableAuto");
        _launch.Text = Loc.T("launchAtLogin");
        _debug.Text = Loc.T("debugLog");
        _sensLabel.Text = Loc.T("sensitivity") + " (" + Loc.T("conservative") + " → " + Loc.T("aggressive") + ")";
        _hotkeyLabel.Text = Loc.T("hotkey");
        _excludedLabel.Text = Loc.T("excluded");
        _languageLabel.Text = Loc.T("language");
        _privacy.Text = Loc.T("privacy");
        _save.Text = Loc.T("save");
        _close.Text = Loc.T("close");
        _enabled.Checked = SettingsStore.Current.Enabled;
        _launch.Checked = SettingsStore.Current.LaunchAtLogin;
        _debug.Checked = SettingsStore.Current.DebugLogging;
        _sensitivity.Value = Math.Clamp(SettingsStore.Current.Sensitivity, 1, 5);
        _hotkey.Text = SettingsStore.Current.Hotkey;
        _excluded.Text = string.Join(Environment.NewLine, SettingsStore.Current.ExcludedApps);
        _language.Items.Clear();
        _language.Items.Add(Loc.T("hebrew"));
        _language.Items.Add(Loc.T("english"));
        _language.SelectedIndex = SettingsStore.Current.UiLanguage == "en" ? 1 : 0;
    }

    private void Build()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(16),
            AutoScroll = true
        };
        _language.SelectedIndexChanged += (_, _) =>
        {
            if (_reloading || _language.SelectedIndex < 0) return;
            SettingsStore.Current.UiLanguage = _language.SelectedIndex == 1 ? "en" : "he";
            SettingsStore.Save();
            Reload();
            Saved?.Invoke(this, EventArgs.Empty);
        };
        _save.Click += (_, _) =>
        {
            SettingsStore.Current.Enabled = _enabled.Checked;
            SettingsStore.Current.LaunchAtLogin = _launch.Checked;
            SettingsStore.Current.DebugLogging = _debug.Checked;
            SettingsStore.Current.Sensitivity = _sensitivity.Value;
            SettingsStore.Current.Hotkey = _hotkey.Text.Trim();
            SettingsStore.Current.ExcludedApps = _excluded.Text
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToList();
            SettingsStore.Save();
            Saved?.Invoke(this, EventArgs.Empty);
            Close();
        };
        _close.Click += (_, _) => Close();

        panel.Controls.Add(_enabled);
        panel.Controls.Add(_sensLabel);
        panel.Controls.Add(_sensitivity);
        panel.Controls.Add(_hotkeyLabel);
        panel.Controls.Add(_hotkey);
        panel.Controls.Add(_excludedLabel);
        panel.Controls.Add(_excluded);
        panel.Controls.Add(_launch);
        panel.Controls.Add(_debug);
        panel.Controls.Add(_languageLabel);
        panel.Controls.Add(_language);
        panel.Controls.Add(_privacy);
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        buttons.Controls.Add(_save);
        buttons.Controls.Add(_close);
        panel.Controls.Add(buttons);
        Controls.Add(panel);
    }
}
