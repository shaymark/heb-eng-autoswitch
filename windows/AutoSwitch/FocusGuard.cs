using System.Diagnostics;
using System.Text;

namespace AutoSwitch;

internal static class FocusGuard
{
    private const int GWL_STYLE = -16;
    private const int ES_PASSWORD = 0x20;

    public static bool ShouldIgnoreTyping()
    {
        return IsExcludedApp() || IsPasswordField();
    }

    public static bool IsExcludedApp()
    {
        try
        {
            var hwnd = NativeMethods.GetForegroundWindow();
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            using var process = Process.GetProcessById((int)pid);
            var name = process.ProcessName;
            return SettingsStore.Current.ExcludedApps.Any(item =>
                string.Equals(item, name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item, name + ".exe", StringComparison.OrdinalIgnoreCase));
        }
        catch
        {
            return false;
        }
    }

    public static bool IsPasswordField()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        var thread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        var info = new NativeMethods.GUITHREADINFO { cbSize = MarshalSize() };
        if (!NativeMethods.GetGUIThreadInfo(thread, ref info) || info.hwndFocus == IntPtr.Zero)
        {
            return false;
        }
        var style = NativeMethods.GetWindowLong(info.hwndFocus, GWL_STYLE);
        if ((style & ES_PASSWORD) == ES_PASSWORD)
        {
            return true;
        }
        var className = new StringBuilder(256);
        NativeMethods.GetClassName(info.hwndFocus, className, className.Capacity);
        var cls = className.ToString();
        return cls.Contains("Password", StringComparison.OrdinalIgnoreCase);
    }

    private static int MarshalSize() => System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.GUITHREADINFO>();
}
