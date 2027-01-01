using System.Text.Json;
using Microsoft.Win32;

namespace AutoSwitch;

internal sealed class AppSettings
{
    public bool Enabled { get; set; } = true;
    public int Sensitivity { get; set; } = 3;
    public string Hotkey { get; set; } = "ctrl+shift+l";
    public List<string> ExcludedApps { get; set; } = SettingsStore.DefaultExcluded.ToList();
    public bool LaunchAtLogin { get; set; }
    public string UiLanguage { get; set; } = "he";
    public bool DebugLogging { get; set; }
}

internal static class SettingsStore
{
    public static readonly string[] DefaultExcluded =
    [
        "cmd", "powershell", "pwsh", "WindowsTerminal", "OpenConsole",
        "Code", "devenv", "Cursor", "idea64",
        "1Password", "KeePass", "KeePassXC", "Bitwarden",
        "CredentialUIBroker"
    ];

    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "AutoSwitch");

    private static readonly string FilePath = Path.Combine(Dir, "settings.json");

    public static AppSettings Current { get; private set; } = Load();

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                if (loaded != null)
                {
                    loaded.Sensitivity = Math.Clamp(loaded.Sensitivity, 1, 5);
                    if (loaded.ExcludedApps.Count == 0)
                    {
                        loaded.ExcludedApps = DefaultExcluded.ToList();
                    }
                    Current = loaded;
                    return loaded;
                }
            }
        }
        catch
        {
            // Keep defaults if the settings file is unreadable.
        }
        Current = new AppSettings();
        return Current;
    }

    public static void Save()
    {
        Directory.CreateDirectory(Dir);
        var json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(FilePath, json);
        ApplyLaunchAtLogin(Current.LaunchAtLogin);
    }

    public static void ApplyLaunchAtLogin(bool enabled)
    {
        const string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using var key = Registry.CurrentUser.OpenSubKey(runKey, writable: true);
        if (key == null) return;
        if (enabled)
        {
            var exe = Environment.ProcessPath ?? Application.ExecutablePath;
            key.SetValue("AutoSwitch", $"\"{exe}\"");
        }
        else if (key.GetValue("AutoSwitch") != null)
        {
            key.DeleteValue("AutoSwitch", throwOnMissingValue: false);
        }
    }
}
