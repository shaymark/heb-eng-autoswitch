using System.Runtime.InteropServices;

namespace AutoSwitch;

internal static class TextInjector
{
    public static bool Apply(CoreAction action)
    {
        if (action.type is not ("replace" or "undo")) return false;
        var deleted = DeleteBackward(action.delete);
        var typed = TypeText(action.insert ?? "");
        if (!string.IsNullOrEmpty(action.layout))
        {
            LayoutSwitcher.Select(action.layout);
        }
        return deleted && typed;
    }

    public static bool DeleteBackward(int count)
    {
        if (count <= 0) return true;
        var ok = true;
        for (var i = 0; i < count; i++)
        {
            ok &= SendVk(NativeMethods.VK_BACK, false);
            ok &= SendVk(NativeMethods.VK_BACK, true);
        }
        return ok;
    }

    public static bool TypeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return true;
        var ok = true;
        foreach (var ch in text)
        {
            // KEYEVENTF_UNICODE inserts the character itself, independent of
            // the active keyboard layout.
            ok &= SendUnicode(ch, false);
            ok &= SendUnicode(ch, true);
        }
        return ok;
    }

    private static bool SendVk(int vk, bool up)
    {
        var input = new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = (ushort)vk,
                    dwFlags = up ? NativeMethods.KEYEVENTF_KEYUP : 0,
                    dwExtraInfo = NativeMethods.InjectMagic
                }
            }
        };
        return Send(input);
    }

    private static bool SendUnicode(char ch, bool up)
    {
        var input = new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = 0,
                    wScan = ch,
                    dwFlags = NativeMethods.KEYEVENTF_UNICODE | (up ? NativeMethods.KEYEVENTF_KEYUP : 0),
                    dwExtraInfo = NativeMethods.InjectMagic
                }
            }
        };
        return Send(input);
    }

    private static bool Send(NativeMethods.INPUT input)
    {
        var sent = NativeMethods.SendInput(1, [input], Marshal.SizeOf<NativeMethods.INPUT>());
        return sent == 1;
    }
}
