using System.Runtime.InteropServices;
using System.Text;

namespace AutoSwitch;

internal sealed class KeyboardHook : IDisposable
{
    private readonly CoreNative _core;
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private readonly SynchronizationContext? _ui;
    private IntPtr _hook;
    private bool _injecting;

    public KeyboardHook(CoreNative core)
    {
        _core = core;
        _proc = HookCallback;
        _ui = SynchronizationContext.Current;
    }

    public void Start()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        using var module = process.MainModule;
        var handle = NativeMethods.GetModuleHandle(module?.ModuleName);
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, handle, 0);
    }

    public void PerformManualConvert()
    {
        if (FocusGuard.ShouldIgnoreTyping()) return;
        var layout = LayoutSwitcher.CurrentLayout() ?? "en";
        _core.SetLayout(layout);
        if (TryGetSelectedText(out var selected) && selected.Length > 1)
        {
            QueueApply(_core.ConvertSelection(selected, layout));
            return;
        }
        QueueApply(_core.ConvertLast());
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == NativeMethods.WM_KEYDOWN || wParam == NativeMethods.WM_SYSKEYDOWN))
        {
            var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
            if (info.dwExtraInfo == NativeMethods.InjectMagic || (info.flags & NativeMethods.LLKHF_INJECTED) != 0)
            {
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }
            if (_injecting)
            {
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            if (MatchesHotkey(info.vkCode))
            {
                PerformManualConvert();
                return (IntPtr)1;
            }

            if (IsModifierDown())
            {
                _core.Reset();
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            if (!SettingsStore.Current.Enabled || FocusGuard.ShouldIgnoreTyping())
            {
                _core.Reset();
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            var layout = LayoutSwitcher.CurrentLayout();
            if (layout == null)
            {
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }
            _core.SetLayout(layout);

            if (info.vkCode == NativeMethods.VK_BACK)
            {
                var undo = _core.OnBackspace();
                if (undo.type == "undo")
                {
                    QueueApply(undo);
                    return (IntPtr)1;
                }
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            if (info.vkCode is NativeMethods.VK_LEFT or NativeMethods.VK_RIGHT or NativeMethods.VK_UP
                or NativeMethods.VK_DOWN or NativeMethods.VK_ESCAPE or NativeMethods.VK_DELETE)
            {
                _core.Reset();
                return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            var text = Translate(info);
            if (!string.IsNullOrEmpty(text))
            {
                var action = _core.OnChar(text);
                if (action.type is "replace" or "undo")
                {
                    // Let the triggering character land, then delete the whole
                    // wrong token and retype the converted text.
                    QueueApply(action);
                }
            }
        }
        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void QueueApply(CoreAction action)
    {
        void Run()
        {
            Thread.Sleep(20);
            Apply(action);
        }

        if (_ui != null)
        {
            _ui.Post(_ => Run(), null);
        }
        else
        {
            Task.Run(Run);
        }
    }

    private void Apply(CoreAction action)
    {
        if (action.type is not ("replace" or "undo")) return;
        _injecting = true;
        try
        {
            TextInjector.Apply(action);
            if (!string.IsNullOrEmpty(action.layout))
            {
                _core.SetLayout(action.layout);
            }
        }
        finally
        {
            _injecting = false;
        }
    }

    private static bool IsModifierDown()
    {
        return (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0
            || (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0
            || (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LWIN) & 0x8000) != 0
            || (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RWIN) & 0x8000) != 0;
    }

    private static bool MatchesHotkey(uint vkCode)
    {
        var spec = SettingsStore.Current.Hotkey.ToLowerInvariant();
        var needCtrl = spec.Contains("ctrl") || spec.Contains("control");
        var needShift = spec.Contains("shift");
        var needAlt = spec.Contains("alt");
        var ctrl = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0;
        var shift = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
        var alt = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_MENU) & 0x8000) != 0;
        if (needCtrl != ctrl || needShift != shift || needAlt != alt) return false;
        var key = spec.Split('+').Last();
        if (key.Length == 1)
        {
            return vkCode == (uint)char.ToUpperInvariant(key[0]);
        }
        return vkCode == NativeMethods.VK_L;
    }

    private static string Translate(NativeMethods.KBDLLHOOKSTRUCT info)
    {
        var state = new byte[256];
        NativeMethods.GetKeyboardState(state);
        var hwnd = NativeMethods.GetForegroundWindow();
        var thread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        var hkl = NativeMethods.GetKeyboardLayout(thread);
        var buffer = new StringBuilder(8);
        var rc = NativeMethods.ToUnicodeEx(info.vkCode, info.scanCode, state, buffer, buffer.Capacity, 0, hkl);
        return rc > 0 ? buffer.ToString() : "";
    }

    private static bool TryGetSelectedText(out string text)
    {
        text = "";
        try
        {
            var previous = Clipboard.ContainsText() ? Clipboard.GetText() : null;
            SendCtrl(0x43); // C
            Thread.Sleep(40);
            if (Clipboard.ContainsText())
            {
                text = Clipboard.GetText();
            }
            if (previous != null)
            {
                Clipboard.SetText(previous);
            }
            return !string.IsNullOrEmpty(text);
        }
        catch
        {
            return false;
        }
    }

    private static void SendCtrl(int vk)
    {
        // Best-effort selection copy for the manual hotkey.
        keybd_event(0x11, 0, 0, UIntPtr.Zero);
        keybd_event((byte)vk, 0, 0, UIntPtr.Zero);
        keybd_event((byte)vk, 0, 2, UIntPtr.Zero);
        keybd_event(0x11, 0, 2, UIntPtr.Zero);
    }

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
}
