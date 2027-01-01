using System.Runtime.InteropServices;
using System.Text;

namespace AutoSwitch;

internal sealed class KeyboardHook : IDisposable
{
    private readonly CoreNative _core;
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private readonly System.Windows.Forms.Timer _applyTimer;
    private readonly Queue<CoreAction> _pending = new();
    private readonly List<NativeMethods.INPUT> _replay = new();
    private IntPtr _hook;
    private bool _injecting;

    public KeyboardHook(CoreNative core)
    {
        _core = core;
        _proc = HookCallback;
        _applyTimer = new System.Windows.Forms.Timer { Interval = 25 };
        _applyTimer.Tick += (_, _) => FlushPending();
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
        QueueApply(_core.ConvertLast());
    }

    public void Dispose()
    {
        _applyTimer.Stop();
        _applyTimer.Dispose();
        if (_hook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var isDown = wParam == NativeMethods.WM_KEYDOWN || wParam == NativeMethods.WM_SYSKEYDOWN;
        var isUp = wParam == NativeMethods.WM_KEYUP || wParam == (IntPtr)0x0105;
        if (!isDown && !isUp)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        if (info.dwExtraInfo == NativeMethods.InjectMagic || (info.flags & NativeMethods.LLKHF_INJECTED) != 0)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        // Never block in the hook. While a replacement is in flight, swallow
        // user keys and replay them afterwards so they are not mixed into the
        // Backspace/retype sequence.
        if (_injecting || _pending.Count > 0)
        {
            if (isDown)
            {
                var replayText = Translate(info);
                if (!string.IsNullOrEmpty(replayText))
                {
                    foreach (var ch in replayText)
                    {
                        _replay.Add(InputEvents.Key(0, ch, keyUp: false, unicode: true));
                        _replay.Add(InputEvents.Key(0, ch, keyUp: true, unicode: true));
                    }
                }
            }
            return (IntPtr)1;
        }

        if (!isDown)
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
                QueueApply(action);
            }
        }

        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void QueueApply(CoreAction action)
    {
        if (action.type is not ("replace" or "undo")) return;
        _pending.Enqueue(action);
        _injecting = true;
        _applyTimer.Stop();
        _applyTimer.Start();
    }

    private void FlushPending()
    {
        _applyTimer.Stop();
        try
        {
            while (_pending.Count > 0)
            {
                var action = _pending.Dequeue();
                TextInjector.Apply(action);
                if (!string.IsNullOrEmpty(action.layout))
                {
                    _core.SetLayout(action.layout);
                }
            }

            if (_replay.Count > 0)
            {
                var replay = _replay.ToArray();
                _replay.Clear();
                TextInjector.Send(replay);
                foreach (var input in replay)
                {
                    if ((input.dwFlags & NativeMethods.KEYEVENTF_KEYUP) == 0 && input.wScan != 0)
                    {
                        _core.OnChar(char.ConvertFromUtf32(input.wScan));
                    }
                }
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
        for (var i = 0; i < 256; i++)
        {
            var async = NativeMethods.GetAsyncKeyState(i);
            if ((async & 0x8000) != 0) state[i] = 0x80;
            if ((async & 0x0001) != 0) state[i] |= 0x01;
        }

        var hwnd = NativeMethods.GetForegroundWindow();
        var thread = NativeMethods.GetWindowThreadProcessId(hwnd, out _);
        var hkl = NativeMethods.GetKeyboardLayout(thread);
        var buffer = new StringBuilder(8);
        // Flag 4: do not change the kernel keyboard state while translating.
        var rc = NativeMethods.ToUnicodeEx(info.vkCode, info.scanCode, state, buffer, buffer.Capacity, 4, hkl);
        if (rc > 0)
        {
            return buffer.ToString();
        }

        return LayoutMap.FromVirtualKey(info.vkCode, LayoutSwitcher.CurrentLayout() ?? "en", shift: (state[NativeMethods.VK_SHIFT] & 0x80) != 0);
    }
}
