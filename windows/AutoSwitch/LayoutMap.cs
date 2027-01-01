namespace AutoSwitch;

internal static class LayoutMap
{
    // Unshifted US QWERTY for each virtual key. Hebrew is the same physical
    // keys under SI-1452, so the Hebrew table is derived from this one.
    private static readonly Dictionary<uint, char> English = new()
    {
        [0x51] = 'q', [0x57] = 'w', [0x45] = 'e', [0x52] = 'r', [0x54] = 't',
        [0x59] = 'y', [0x55] = 'u', [0x49] = 'i', [0x4F] = 'o', [0x50] = 'p',
        [0x41] = 'a', [0x53] = 's', [0x44] = 'd', [0x46] = 'f', [0x47] = 'g',
        [0x48] = 'h', [0x4A] = 'j', [0x4B] = 'k', [0x4C] = 'l',
        [0x5A] = 'z', [0x58] = 'x', [0x43] = 'c', [0x56] = 'v', [0x42] = 'b',
        [0x4E] = 'n', [0x4D] = 'm',
        [0xBA] = ';', [0xDE] = '\'', [0xBC] = ',', [0xBE] = '.', [0xBF] = '/',
        [0xDB] = '[', [0xDD] = ']', [0xC0] = '`', [0x20] = ' '
    };

    // SI-1452: the character a US key produces on the Hebrew layout.
    private static readonly Dictionary<char, char> EnToHe = new()
    {
        ['`'] = ';', ['q'] = '/', ['w'] = '\'', ['e'] = 'ק', ['r'] = 'ר',
        ['t'] = 'א', ['y'] = 'ט', ['u'] = 'ו', ['i'] = 'ן', ['o'] = 'ם',
        ['p'] = 'פ', ['['] = ']', [']'] = '[',
        ['a'] = 'ש', ['s'] = 'ד', ['d'] = 'ג', ['f'] = 'כ', ['g'] = 'ע',
        ['h'] = 'י', ['j'] = 'ח', ['k'] = 'ל', ['l'] = 'ך', [';'] = 'ף',
        ['\''] = ',', ['z'] = 'ז', ['x'] = 'ס', ['c'] = 'ב', ['v'] = 'ה',
        ['b'] = 'נ', ['n'] = 'מ', ['m'] = 'צ', [','] = 'ת', ['.'] = 'ץ',
        ['/'] = '.'
    };

    private static readonly Dictionary<uint, char> Hebrew = English.ToDictionary(
        pair => pair.Key,
        pair => EnToHe.TryGetValue(pair.Value, out var he) ? he : pair.Value);

    // Set-1 scan codes for the US physical keys. Replay uses these, not the
    // virtual-key code, so the foreground layout — not our process — produces
    // the character.
    private static readonly Dictionary<uint, uint> Scans = new()
    {
        [0x51] = 0x10, [0x57] = 0x11, [0x45] = 0x12, [0x52] = 0x13, [0x54] = 0x14,
        [0x59] = 0x15, [0x55] = 0x16, [0x49] = 0x17, [0x4F] = 0x18, [0x50] = 0x19,
        [0x41] = 0x1E, [0x53] = 0x1F, [0x44] = 0x20, [0x46] = 0x21, [0x47] = 0x22,
        [0x48] = 0x23, [0x4A] = 0x24, [0x4B] = 0x25, [0x4C] = 0x26,
        [0x5A] = 0x2C, [0x58] = 0x2D, [0x43] = 0x2E, [0x56] = 0x2F, [0x42] = 0x30,
        [0x4E] = 0x31, [0x4D] = 0x32,
        [0xBA] = 0x27, [0xDE] = 0x28, [0xBC] = 0x33, [0xBE] = 0x34, [0xBF] = 0x35,
        [0xDB] = 0x1A, [0xDD] = 0x1B, [0xC0] = 0x29, [0x20] = 0x39,
        [0x08] = 0x0E, [0x10] = 0x2A
    };

    public static uint ScanForVirtualKey(uint vk) => Scans.TryGetValue(vk, out var scan) ? scan : 0;

    public static string FromVirtualKey(uint vk, string layout, bool shift)
    {
        var table = layout == "he" ? Hebrew : English;
        if (!table.TryGetValue(vk, out var ch)) return "";
        if (layout != "he" && shift && char.IsLetter(ch))
        {
            ch = char.ToUpperInvariant(ch);
        }
        return ch.ToString();
    }
}
