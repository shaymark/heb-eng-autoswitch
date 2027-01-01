namespace AutoSwitch;

internal static class LayoutSwitcher
{
    public static string? CurrentLayout()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        var thread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        var hkl = NativeMethods.GetKeyboardLayout(thread);
        var lang = (int)hkl & 0xFFFF;
        return lang switch
        {
            0x040D => "he",
            0x0409 => "en",
            0x0809 => "en",
            0x0C09 => "en",
            _ => lang == 0x040D ? "he" : (lang & 0xFF) == 0x09 ? "en" : null
        };
    }

    public static void Select(string layout)
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return;
        var klid = layout == "he" ? "0000040D" : "00000409";
        var hkl = NativeMethods.LoadKeyboardLayout(klid, 1);
        NativeMethods.PostMessage(hwnd, NativeMethods.WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
    }

    /// <summary>
    /// Ask the foreground window to switch layout, then poll GetKeyboardLayout
    /// on that window's thread until the change is visible or the timeout ends.
    /// Scancode replay is only safe after this returns true.
    /// </summary>
    public static bool SelectAndConfirm(string layout, int timeoutMs = 250)
    {
        Select(layout);
        var deadline = Environment.TickCount64 + timeoutMs;
        while (true)
        {
            if (CurrentLayout() == layout) return true;
            if (Environment.TickCount64 >= deadline) return CurrentLayout() == layout;
            Thread.Sleep(10);
        }
    }
}
