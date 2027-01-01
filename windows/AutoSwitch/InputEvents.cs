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
}
