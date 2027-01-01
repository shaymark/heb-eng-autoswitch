using System.Runtime.InteropServices;
using System.Text.Json;

namespace AutoSwitch;

internal sealed class CoreAction
{
    public string type { get; set; } = "none";
    public int delete { get; set; }
    public string? insert { get; set; }
    public string? layout { get; set; }
    public string? original { get; set; }
}

internal sealed class CoreNative : IReplaceEngine, IDisposable
{
    private IntPtr _engine;

    public CoreNative()
    {
        _engine = Native.autoswitch_engine_new();
        ApplySettings();
    }

    public void ApplySettings()
    {
        if (_engine == IntPtr.Zero) return;
        Native.autoswitch_engine_set_enabled(_engine, SettingsStore.Current.Enabled ? 1 : 0);
        Native.autoswitch_engine_set_sensitivity(_engine, SettingsStore.Current.Sensitivity);
    }

    public void SetLayout(string layout)
    {
        if (_engine == IntPtr.Zero) return;
        Native.autoswitch_engine_set_layout(_engine, layout == "he" ? 1 : 0);
    }

    public void Reset()
    {
        if (_engine == IntPtr.Zero) return;
        Native.autoswitch_engine_reset(_engine);
    }

    public CoreAction OnChar(string text)
    {
        if (_engine == IntPtr.Zero) return new CoreAction();
        return Decode(Native.autoswitch_engine_on_char(_engine, text));
    }

    public void DisarmUndo()
    {
        if (_engine == IntPtr.Zero) return;
        Native.autoswitch_engine_disarm_undo(_engine);
    }

    public CoreAction OnBackspace()
    {
        if (_engine == IntPtr.Zero) return new CoreAction();
        return Decode(Native.autoswitch_engine_on_backspace(_engine));
    }

    public CoreAction ConvertLast()
    {
        if (_engine == IntPtr.Zero) return new CoreAction();
        return Decode(Native.autoswitch_engine_convert_last(_engine));
    }

    public CoreAction ConvertSelection(string text, string layout)
    {
        return Decode(Native.autoswitch_convert_selection(text, layout == "he" ? 1 : 0));
    }

    public void Dispose()
    {
        if (_engine != IntPtr.Zero)
        {
            Native.autoswitch_engine_free(_engine);
            _engine = IntPtr.Zero;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static CoreAction Decode(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero) return new CoreAction();
        try
        {
            var json = Marshal.PtrToStringUTF8(ptr) ?? "{\"type\":\"none\"}";
            return JsonSerializer.Deserialize<CoreAction>(json, JsonOptions) ?? new CoreAction();
        }
        finally
        {
            Native.autoswitch_string_free(ptr);
        }
    }

    private static class Native
    {
        private const string Dll = "autoswitch_core";

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr autoswitch_engine_new();

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_engine_free(IntPtr engine);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_engine_set_enabled(IntPtr engine, int enabled);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_engine_set_sensitivity(IntPtr engine, int sensitivity);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_engine_set_layout(IntPtr engine, int layout);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_engine_reset(IntPtr engine);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
        public static extern IntPtr autoswitch_engine_on_char(IntPtr engine, [MarshalAs(UnmanagedType.LPUTF8Str)] string utf8);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_engine_disarm_undo(IntPtr engine);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr autoswitch_engine_on_backspace(IntPtr engine);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr autoswitch_engine_convert_last(IntPtr engine);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern IntPtr autoswitch_convert_selection([MarshalAs(UnmanagedType.LPUTF8Str)] string text, int layout);

        [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
        public static extern void autoswitch_string_free(IntPtr s);
    }
}
