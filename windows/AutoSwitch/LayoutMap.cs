namespace AutoSwitch;

internal static class LayoutMap
{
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

    private static readonly Dictionary<uint, char> Hebrew = new()
    {
        [0x51] = '/', [0x57] = '\'', [0x45] = 'ק', [0x52] = 'ר', [0x54] = 'א',
        [0x59] = 'ט', [0x55] = 'ו', [0x49] = 'ן', [0x4F] = 'ם', [0x50] = 'פ',
        [0x41] = 'ש', [0x53] = 'ד', [0x44] = 'ג', [0x46] = 'כ', [0x47] = 'ע',
        [0x48] = 'י', [0x4A] = 'ח', [0x4B] = 'ל', [0x4C] = 'ך',
        [0x5A] = 'ז', [0x58] = 'ס', [0x43] = 'ב', [0x56] = 'ה', [0x42] = 'נ',
        [0x4E] = 'מ', [0x4D] = 'צ',
        [0xBA] = 'ף', [0xDE] = ',', [0xBC] = 'ת', [0xBE] = 'ץ', [0xBF] = '.',
        [0xDB] = ']', [0xDD] = '[', [0xC0] = ';', [0x20] = ' '
    };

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
