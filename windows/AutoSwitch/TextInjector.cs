using System.Runtime.InteropServices;

namespace AutoSwitch;

internal sealed class InjectResult
{
    public string Mode { get; init; } = "";
    public bool LayoutConfirmed { get; init; }
    public uint Sent { get; init; }
    public int Expected { get; init; }
    public int LastError { get; init; }
    public bool Ok => Sent == Expected && Expected >= 0;
}

internal static class TextInjector
{
    public static InjectResult Apply(CoreAction action, IReadOnlyList<KeyRecord> keys, string layoutBefore)
    {
        if (action.type is not ("replace" or "undo"))
        {
            return new InjectResult { Mode = "none", Expected = 0, Sent = 0 };
        }

        var insert = action.insert ?? "";
        var target = string.IsNullOrEmpty(action.layout) ? layoutBefore : action.layout;
        var predicted = keys.Count > 0 ? InputEvents.Predict(keys, target) : "";
        // keys may be shorter than delete when auto-repeat characters were
        // removed from the field but are not replayed.
        var useScancodes = keys.Count > 0
            && keys.Count <= action.delete
            && predicted == insert
            && keys.All(k => (k.Scan != 0 ? k.Scan : LayoutMap.ScanForVirtualKey(k.Vk)) != 0);

        var layoutConfirmed = false;
        if (useScancodes)
        {
            layoutConfirmed = LayoutSwitcher.SelectAndConfirm(target);
            if (!layoutConfirmed)
            {
                useScancodes = false;
            }
        }

        NativeMethods.INPUT[] events;
        string mode;
        if (useScancodes)
        {
            mode = "scancode";
            events = InputEvents.ForScancodeReplacement(action.delete, keys);
        }
        else
        {
            mode = "unicode";
            events = InputEvents.ForReplacement(action.delete, insert);
        }

        var sent = Send(events, out var error);
        if (sent == 0 && events.Length > 0)
        {
            DebugLog.Write($"SendInput failed mode={mode} sent={sent}/{events.Length} error={error}; trying clipboard paste");
            if (PasteFallback(action.delete, insert))
            {
                mode += "+clipboard";
                sent = (uint)events.Length;
            }
        }

        if (!useScancodes && !string.IsNullOrEmpty(action.layout))
        {
            layoutConfirmed = LayoutSwitcher.SelectAndConfirm(action.layout);
        }

        DebugLog.Write(
            $"replace keys=[{string.Join(",", keys.Select(k => $"vk=0x{k.Vk:X}/scan=0x{k.Scan:X}/shift={(k.Shift ? 1 : 0)}/text={k.Text}"))}] " +
            $"direction={layoutBefore}->{target} planned={insert} mode={mode} layoutConfirmed={layoutConfirmed} " +
            $"inputs={InputEvents.Describe(events)} SendInput={sent}/{events.Length} error={error}");

        return new InjectResult
        {
            Mode = mode,
            LayoutConfirmed = layoutConfirmed,
            Sent = sent,
            Expected = events.Length,
            LastError = error
        };
    }

    public static bool TypeKeys(IReadOnlyList<KeyRecord> keys, string layout)
    {
        if (keys.Count == 0) return true;
        var predicted = InputEvents.Predict(keys, layout);
        // Scancodes follow whatever layout the foreground thread currently has.
        // If the switch is not confirmed, type the target-layout characters
        // instead of letting the old layout produce the wrong letters.
        var layoutReady = LayoutSwitcher.CurrentLayout() == layout
            || LayoutSwitcher.SelectAndConfirm(layout);
        if (layoutReady && predicted.Length == keys.Count && keys.All(k => LayoutMap.ScanForVirtualKey(k.Vk) != 0 || k.Scan != 0))
        {
            var events = InputEvents.ForScancodeReplay(keys);
            var sent = Send(events, out var error);
            DebugLog.Write($"replay keys={predicted} inputs={InputEvents.Describe(events)} SendInput={sent}/{events.Length} error={error}");
            if (sent == events.Length) return true;
        }

        return TypeText(predicted.Length > 0 ? predicted : string.Concat(keys.Select(k => k.Text)));
    }

    public static bool Backspace()
    {
        var events = InputEvents.ForReplacement(1, "");
        var sent = Send(events, out _);
        return sent == events.Length;
    }

    public static bool TypeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return true;
        var events = InputEvents.ForReplacement(0, text);
        var sent = Send(events, out _);
        return sent == events.Length;
    }

    public static uint Send(NativeMethods.INPUT[] events, out int error)
    {
        error = 0;
        if (events.Length == 0) return 0;
        var sent = NativeMethods.SendInput((uint)events.Length, events, Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != events.Length) error = Marshal.GetLastWin32Error();
        return sent;
    }

    /// <summary>
    /// Last resort when SendInput delivers nothing. Restores the previous
    /// clipboard text afterwards. Used only if the primary batch fails.
    /// </summary>
    private static bool PasteFallback(int deleteCount, string insert)
    {
        try
        {
            var backs = InputEvents.ForReplacement(deleteCount, "");
            if (backs.Length > 0 && Send(backs, out _) != backs.Length) return false;

            IDataObject? previous = null;
            try { previous = Clipboard.GetDataObject(); } catch { /* clipboard may be busy */ }
            Clipboard.SetText(insert);
            var paste = new[]
            {
                Key(NativeMethods.VK_CONTROL, keyUp: false),
                Key(0x56, keyUp: false),
                Key(0x56, keyUp: true),
                Key(NativeMethods.VK_CONTROL, keyUp: true)
            };
            var ok = Send(paste, out _) == paste.Length;
            try
            {
                if (previous != null) Clipboard.SetDataObject(previous, true);
                else Clipboard.Clear();
            }
            catch { /* best effort restore */ }
            return ok;
        }
        catch
        {
            return false;
        }
    }

    private static NativeMethods.INPUT Key(int vk, bool keyUp)
    {
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            wVk = (ushort)vk,
            wScan = 0,
            dwFlags = keyUp ? NativeMethods.KEYEVENTF_KEYUP : 0,
            dwExtraInfo = NativeMethods.InjectMagic
        };
    }
}
