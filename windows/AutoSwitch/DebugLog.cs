namespace AutoSwitch;

/// <summary>
/// Opt-in local log. Writes only when Settings.DebugLogging is on.
/// Path: %LOCALAPPDATA%\AutoSwitch\debug.log. Never leaves the machine.
/// </summary>
internal static class DebugLog
{
    private static readonly object Gate = new();

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AutoSwitch",
        "debug.log");

    public static void Write(string message)
    {
        if (!SettingsStore.Current.DebugLogging) return;
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine;
            lock (Gate)
            {
                File.AppendAllText(FilePath, line);
            }
        }
        catch
        {
            // Logging must never break typing.
        }
    }
}
