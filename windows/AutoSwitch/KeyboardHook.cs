using System.Runtime.InteropServices;
using System.Text;

namespace AutoSwitch;

internal sealed class KeyboardHook : IDisposable
{
    private readonly CoreNative _core;
    private readonly TypingPipeline _pipeline;
    private readonly NativeMethods.LowLevelKeyboardProc _proc;
    private readonly System.Windows.Forms.Timer _applyTimer;
    private IntPtr _hook;

    public KeyboardHook(CoreNative core)
    {
        _core = core;
        _pipeline = new TypingPipeline(core);
        _proc = HookCallback;
        _applyTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _applyTimer.Tick += (_, _) => FlushIfReady();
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
        var action = _core.ConvertLast();
        if (action.type is "replace" or "undo")
        {
            ApplyNow(action);
        }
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
        var injected = info.dwExtraInfo == NativeMethods.InjectMagic
            || (info.flags & NativeMethods.LLKHF_INJECTED) != 0;
        if (injected)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var stroke = new KeyStroke
        {
            Vk = info.vkCode,
            Scan = info.scanCode,
            Text = isDown ? Translate(info) : "",
            Injected = false
        };

        if (isUp)
        {
            var up = _pipeline.OnKeyUp(stroke);
            FlushIfReady();
            return up.Swallow ? (IntPtr)1 : NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        if (MatchesHotkey(info.vkCode))
        {
            PerformManualConvert();
            return (IntPtr)1;
        }

        if (IsModifierDown())
        {
            _core.Reset();
            _pipeline.ResetHolds();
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

        if (info.vkCode is NativeMethods.VK_LEFT or NativeMethods.VK_RIGHT or NativeMethods.VK_UP
            or NativeMethods.VK_DOWN or NativeMethods.VK_ESCAPE or NativeMethods.VK_DELETE)
        {
            _core.Reset();
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var decision = _pipeline.OnKeyDown(stroke, layout);
        if (decision.Replacement != null)
        {
            _applyTimer.Stop();
            _applyTimer.Start();
        }

        return decision.Swallow ? (IntPtr)1 : NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void FlushIfReady()
    {
        if (!_pipeline.TryTakeReplacement(out var action))
        {
            if (_pipeline.HasPendingReplacement)
            {
                _applyTimer.Stop();
                _applyTimer.Start();
            }
            else
            {
                _applyTimer.Stop();
            }
            return;
        }

        _applyTimer.Stop();
        ApplyNow(action);
        ReplayHeldKeys();
    }

    private void ApplyNow(CoreAction action)
    {
        TextInjector.Apply(action);
        if (!string.IsNullOrEmpty(action.layout))
        {
            _core.SetLayout(action.layout);
        }
    }

    private void ReplayHeldKeys()
    {
        var replay = _pipeline.TakeReplay();
        if (replay.Count == 0) return;

        var layout = LayoutSwitcher.CurrentLayout() ?? "en";
        foreach (var stroke in replay)
        {
            // Replay the physical key through the layout that is active AFTER
            // the replacement, not the character captured before the switch.
            var text = LayoutMap.FromVirtualKey(
                stroke.Vk,
                layout,
                shift: (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0);
            if (string.IsNullOrEmpty(text))
            {
                text = stroke.Text;
            }
            if (string.IsNullOrEmpty(text)) continue;

            TextInjector.TypeText(text);
            var follow = _core.OnChar(text);
            if (follow.type is "replace" or "undo")
            {
                ApplyNow(follow);
                layout = LayoutSwitcher.CurrentLayout() ?? follow.layout ?? layout;
            }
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
        var rc = NativeMethods.ToUnicodeEx(info.vkCode, info.scanCode, state, buffer, buffer.Capacity, 4, hkl);
        if (rc > 0)
        {
            return buffer.ToString();
        }

        return LayoutMap.FromVirtualKey(
            info.vkCode,
            LayoutSwitcher.CurrentLayout() ?? "en",
            shift: (state[NativeMethods.VK_SHIFT] & 0x80) != 0);
    }
}
