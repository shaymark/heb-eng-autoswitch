namespace AutoSwitch;

internal static class InputEvents
{
    public static NativeMethods.INPUT[] ForReplacement(int deleteCount, string insert)
    {
        var events = new List<NativeMethods.INPUT>(Math.Max(0, deleteCount) * 2 + insert.Length * 2);
        for (var i = 0; i < deleteCount; i++)
        {
            events.Add(Key(NativeMethods.VK_BACK, '\0', keyUp: false, unicode: false));
            events.Add(Key(NativeMethods.VK_BACK, '\0', keyUp: true, unicode: false));
        }
        foreach (var ch in insert)
        {
            events.Add(Key(0, ch, keyUp: false, unicode: true));
            events.Add(Key(0, ch, keyUp: true, unicode: true));
        }
        return events.ToArray();
    }

    /// <summary>
    /// One batch: backspaces, then the original physical keys as scan-code
    /// down/up pairs. The caller must already have switched the foreground
    /// layout, so these scans produce the intended characters.
    /// </summary>
    public static NativeMethods.INPUT[] ForScancodeReplacement(int deleteCount, IReadOnlyList<KeyRecord> keys)
    {
        var events = new List<NativeMethods.INPUT>(Math.Max(0, deleteCount) * 2 + keys.Count * 4 + 2);
        var backScan = LayoutMap.ScanForVirtualKey(NativeMethods.VK_BACK);
        for (var i = 0; i < deleteCount; i++)
        {
            events.Add(Scan(backScan, keyUp: false, extended: false));
            events.Add(Scan(backScan, keyUp: true, extended: false));
        }

        var shiftDown = false;
        var shiftScan = LayoutMap.ScanForVirtualKey(NativeMethods.VK_SHIFT);
        foreach (var key in keys)
        {
            if (key.Shift && !shiftDown)
            {
                events.Add(Scan(shiftScan, keyUp: false, extended: false));
                shiftDown = true;
            }
            else if (!key.Shift && shiftDown)
            {
                events.Add(Scan(shiftScan, keyUp: true, extended: false));
                shiftDown = false;
            }

            var scan = key.Scan != 0 ? key.Scan : LayoutMap.ScanForVirtualKey(key.Vk);
            events.Add(Scan(scan, keyUp: false, key.Extended));
            events.Add(Scan(scan, keyUp: true, key.Extended));
        }

        if (shiftDown)
        {
            events.Add(Scan(shiftScan, keyUp: true, extended: false));
        }

        return events.ToArray();
    }

    public static NativeMethods.INPUT[] ForScancodeReplay(IReadOnlyList<KeyRecord> keys)
        => ForScancodeReplacement(0, keys);

    public static string Predict(IReadOnlyList<KeyRecord> keys, string layout)
    {
        return string.Concat(keys.Select(k => LayoutMap.FromVirtualKey(k.Vk, layout, k.Shift)));
    }

    public static NativeMethods.INPUT Key(int vk, char scan, bool keyUp, bool unicode)
    {
        uint flags = 0;
        if (unicode) flags |= NativeMethods.KEYEVENTF_UNICODE;
        if (keyUp) flags |= NativeMethods.KEYEVENTF_KEYUP;
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            wVk = (ushort)vk,
            wScan = scan,
            dwFlags = flags,
            dwExtraInfo = NativeMethods.InjectMagic
        };
    }

    public static NativeMethods.INPUT Scan(uint scan, bool keyUp, bool extended)
    {
        uint flags = NativeMethods.KEYEVENTF_SCANCODE;
        if (keyUp) flags |= NativeMethods.KEYEVENTF_KEYUP;
        if (extended) flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;
        return new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            wVk = 0,
            wScan = (ushort)scan,
            dwFlags = flags,
            dwExtraInfo = NativeMethods.InjectMagic
        };
    }

    public static string Describe(NativeMethods.INPUT[] events)
    {
        return string.Join(" ", events.Select((e, i) =>
            $"#{i}:vk={e.wVk},scan=0x{e.wScan:X},flags=0x{e.dwFlags:X}"));
    }
}
