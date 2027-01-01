using System.Runtime.InteropServices;

namespace AutoSwitch;

internal static class TextInjector
{
    public static bool Apply(CoreAction action)
    {
        if (action.type is not ("replace" or "undo")) return false;
        var events = InputEvents.ForReplacement(action.delete, action.insert ?? "");
        var sent = Send(events);
        if (!string.IsNullOrEmpty(action.layout))
        {
            LayoutSwitcher.Select(action.layout);
        }
        return sent;
    }

    public static bool TypeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return true;
        return Send(InputEvents.ForReplacement(0, text));
    }

    public static bool Send(NativeMethods.INPUT[] events)
    {
        if (events.Length == 0) return true;
        var sent = NativeMethods.SendInput((uint)events.Length, events, Marshal.SizeOf<NativeMethods.INPUT>());
        return sent == events.Length;
    }
}
