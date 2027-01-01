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
    private IntPtr _mouseHook;
    private IntPtr _foreground;
    private readonly NativeMethods.LowLevelKeyboardProc _mouseProc;
    private string _replayLayout = "en";

    public KeyboardHook(CoreNative core)
    {
        _core = core;
        _pipeline = new TypingPipeline(core);
        _proc = HookCallback;
        _mouseProc = MouseCallback;
        // Injection runs on this timer, never inside the hook callback.
        // The key-up that releases the trigger has to reach Windows first;
        // injecting while that key is still down turns every packet into it.
        _applyTimer = new System.Windows.Forms.Timer { Interval = 15 };
        _applyTimer.Tick += (_, _) => FlushIfReady();
    }

    public void Start()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        using var module = process.MainModule;
        var handle = NativeMethods.GetModuleHandle(module?.ModuleName);
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, handle, 0);
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, handle, 0);
    }

    public void PerformManualConvert()
    {
        if (FocusGuard.ShouldIgnoreTyping()) return;
        var layout = LayoutSwitcher.CurrentLayout() ?? "en";
        _core.SetLayout(layout);
        var action = _core.ConvertLast();
        if (action.type is "replace" or "undo")
        {
            var keys = _pipeline.History.TakeLast(Math.Max(action.delete, 0)).ToArray();
            ApplyNow(new PendingReplacement { Action = action, Keys = keys, LayoutBefore = layout });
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
        if (_mouseHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // A click ends the multi-word window. Never block the mouse hook.
        if (nCode >= 0 && (wParam == (IntPtr)NativeMethods.WM_LBUTTONDOWN
            || wParam == (IntPtr)NativeMethods.WM_RBUTTONDOWN
            || wParam == (IntPtr)NativeMethods.WM_MBUTTONDOWN))
        {
            _core.Reset();
            _pipeline.ResetHolds();
        }
        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode < 0)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var isDown = wParam == NativeMethods.WM_KEYDOWN || wParam == NativeMethods.WM_SYSKEYDOWN;
        var isUp = wParam == NativeMethods.WM_KEYUP || wParam == NativeMethods.WM_SYSKEYUP;
        if (!isDown && !isUp)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var info = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        // Our own SendInput events, and any other injected event, must not
        // enter the buffer or start another detection pass.
        var injected = info.dwExtraInfo == NativeMethods.InjectMagic
            || (info.flags & NativeMethods.LLKHF_INJECTED) != 0;
        if (injected)
        {
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var shift = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
        var stroke = new KeyStroke
        {
            Vk = info.vkCode,
            Scan = info.scanCode,
            Shift = shift,
            Extended = (info.flags & NativeMethods.LLKHF_EXTENDED) != 0,
            Text = isDown ? Translate(info) : "",
            Injected = false
        };

        if (isUp)
        {
            var up = _pipeline.OnKeyUp(stroke);
            if (_pipeline.HasPendingReplacement)
            {
                _applyTimer.Stop();
                _applyTimer.Start();
            }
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
            _pipeline.ResetHolds();
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground != _foreground)
        {
            _foreground = foreground;
            _core.Reset();
            _pipeline.ResetHolds();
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
            _pipeline.ResetHolds();
            return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        var decision = _pipeline.OnKeyDown(stroke, layout);
        if (decision.Replacement != null || _pipeline.IsBusy)
        {
            _applyTimer.Stop();
            _applyTimer.Start();
        }

        return decision.Swallow ? (IntPtr)1 : NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void FlushIfReady()
    {
        if (AnyPhysicalKeyDown())
        {
            _applyTimer.Stop();
            _applyTimer.Start();
            return;
        }

        if (!_pipeline.TryTakeReplacement(out var pending))
        {
            if (_pipeline.HasPendingReplacement || _pipeline.AnyKeyDown)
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
        ApplyNow(pending);
        ReplayQueuedKeys();
        _pipeline.EndReplacement();
    }

    private void ApplyNow(PendingReplacement pending)
    {
        TextInjector.Apply(pending.Action, pending.Keys, pending.LayoutBefore);
        _pipeline.FinishReplacement(pending);
        if (!string.IsNullOrEmpty(pending.Action.layout))
        {
            _core.SetLayout(pending.Action.layout);
            _replayLayout = pending.Action.layout;
        }
    }

    private void ReplayQueuedKeys()
    {
        var replay = _pipeline.TakeReplay();
        if (replay.Count == 0) return;

        // Queued keys must be typed only after the foreground thread has
        // actually switched. Scancodes sent earlier follow the old layout.
        var layout = _replayLayout;
        if (!LayoutSwitcher.SelectAndConfirm(layout))
        {
            layout = LayoutSwitcher.CurrentLayout() ?? layout;
        }
        foreach (var stroke in replay)
        {
            if (stroke.Vk == NativeMethods.VK_BACK)
            {
                // Pressed during the replacement window. Apply it to the
                // corrected text instead of undoing the conversion.
                _core.DisarmUndo();
                TextInjector.Backspace();
                _core.OnBackspace();
                continue;
            }

            var record = KeyRecord.From(stroke);
            var text = LayoutMap.FromVirtualKey(record.Vk, layout, record.Shift);
            if (string.IsNullOrEmpty(text)) text = stroke.Text;
            if (string.IsNullOrEmpty(text)) continue;

            TextInjector.TypeKeys([record], layout);
            _pipeline.Remember(record);
            var follow = _core.OnChar(text);
            if (follow.type is "replace" or "undo")
            {
                // The replayed key may finish a longer word. Use the same key
                // snapshot the normal replacement path uses.
                ApplyNow(new PendingReplacement
                {
                    Action = follow,
                    Keys = _pipeline.KeysFor(follow),
                    LayoutBefore = layout
                });
                layout = follow.layout ?? _replayLayout;
            }
        }
    }

    private static bool AnyPhysicalKeyDown()
    {
        // Letters, digits, space, and backspace. A key whose up event has not
        // yet been delivered still reads as down here.
        for (var vk = 0x08; vk <= 0x5A; vk++)
        {
            if (vk is NativeMethods.VK_SHIFT or NativeMethods.VK_CONTROL or NativeMethods.VK_MENU) continue;
            if ((NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0) return true;
        }
        return (NativeMethods.GetAsyncKeyState(0x20) & 0x8000) != 0;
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
