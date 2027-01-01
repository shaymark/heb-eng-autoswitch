namespace AutoSwitch;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }
}

internal sealed class TrayContext : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly CoreNative _core;
    private readonly KeyboardHook _hook;
    private SettingsForm? _settings;

    public TrayContext()
    {
        SettingsStore.Load();
        _core = new CoreNative();
        _hook = new KeyboardHook(_core);
        _hook.Start();

        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            Text = Loc.T("appName")
        };
        _tray.DoubleClick += (_, _) => OpenSettings();
        RebuildMenu();
    }

    private void RebuildMenu()
    {
        var menu = new ContextMenuStrip
        {
            RightToLeft = Loc.IsRtl ? RightToLeft.Yes : RightToLeft.No
        };
        var enabled = new ToolStripMenuItem(Loc.T("enabled"))
        {
            Checked = SettingsStore.Current.Enabled,
            CheckOnClick = true
        };
        enabled.CheckedChanged += (_, _) =>
        {
            SettingsStore.Current.Enabled = enabled.Checked;
            SettingsStore.Save();
            _core.ApplySettings();
            _tray.Text = SettingsStore.Current.Enabled ? Loc.T("statusOn") : Loc.T("statusOff");
        };
        menu.Items.Add(enabled);
        menu.Items.Add(Loc.T("convertLast"), null, (_, _) => _hook.PerformManualConvert());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Loc.T("settings"), null, (_, _) =>
        {
            // Open after the tray menu closes so the UI thread is not blocked
            // inside the menu callback or the keyboard hook.
            if (_tray.ContextMenuStrip?.InvokeRequired == true)
            {
                _tray.ContextMenuStrip.BeginInvoke(OpenSettings);
            }
            else
            {
                SynchronizationContext.Current?.Post(_ => OpenSettings(), null);
            }
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Loc.T("quit"), null, (_, _) => ExitThread());
        _tray.ContextMenuStrip = menu;
        _tray.Text = SettingsStore.Current.Enabled ? Loc.T("statusOn") : Loc.T("statusOff");
    }

    private void OpenSettings()
    {
        if (_settings == null || _settings.IsDisposed)
        {
            _settings = new SettingsForm();
            _settings.Saved += (_, _) =>
            {
                _core.ApplySettings();
                RebuildMenu();
            };
        }
        if (_settings.InvokeRequired)
        {
            _settings.BeginInvoke(_settings.Reload);
            _settings.BeginInvoke(() =>
            {
                _settings.Show();
                _settings.Activate();
            });
            return;
        }
        _settings.Reload();
        _settings.Show();
        _settings.Activate();
    }

    protected override void ExitThreadCore()
    {
        _hook.Dispose();
        _core.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}
