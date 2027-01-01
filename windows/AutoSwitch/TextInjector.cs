using System.Runtime.InteropServices;

namespace AutoSwitch;

internal static class TextInjector
{
    public static void Apply(CoreAction action)
    {
        if (action.type is not ("replace" or "undo")) return;
        DeleteBackward(action.delete);
        TypeText(action.insert ?? "");
        if (!string.IsNullOrEmpty(action.layout))
        {
            LayoutSwitcher.Select(action.layout);
        }
    }

    public static void DeleteBackward(int count)
    {
        for (var i = 0; i < count; i++)
        {
            SendVk(NativeMethods.VK_BACK, false);
            SendVk(NativeMethods.VK_BACK, true);
        }
    }

    public static void TypeText(string text)
    {
        foreach (var ch in text)
        {
            SendUnicode(ch, false);
            SendUnicode(ch, true);
        }
    }

    private static void SendVk(int vk, bool up)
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
        NativeMethods.SendInput(1, [input], Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static void SendUnicode(char ch, bool up)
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
        NativeMethods.SendInput(1, [input], Marshal.SizeOf<NativeMethods.INPUT>());
    }
}
