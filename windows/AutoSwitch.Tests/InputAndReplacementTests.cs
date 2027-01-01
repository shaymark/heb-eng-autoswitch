using System.Runtime.InteropServices;
using System.Text.Json;
using AutoSwitch;
using Xunit;

namespace AutoSwitch.Tests;

public class InputAndReplacementTests
{
    [Fact]
    public void InputStructMatchesNativeX64Size()
    {
        Assert.Equal(8, IntPtr.Size);
        Assert.Equal(32, Marshal.SizeOf<NativeMethods.MOUSEINPUT>());
        Assert.Equal(24, Marshal.SizeOf<NativeMethods.KEYBDINPUT>());
        Assert.Equal(40, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    [Fact]
    public void CoreReplaceJsonKeepsDeleteAndInsert()
    {
        const string json = """{"type":"replace","delete":4,"insert":"שלום","layout":"he","original":"akuo"}""";
        var action = JsonSerializer.Deserialize<CoreAction>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        Assert.NotNull(action);
        Assert.Equal("replace", action!.type);
        Assert.Equal(4, action.delete);
        Assert.Equal("שלום", action.insert);
        Assert.Equal("he", action.layout);
        Assert.Equal("akuo", action.original);
    }

    [Fact]
    public void DocumentReplacementDeletesWrongWordThenInsertsConvertedText()
    {
        var document = "akuo";
        document = ApplyReplace(document, 4, "שלום");
        Assert.Equal("שלום", document);
    }

    [Fact]
    public void DocumentReplacementAtBoundaryKeepsTheSpace()
    {
        var document = "tbh ";
        document = ApplyReplace(document, 4, "אני ");
        Assert.Equal("אני ", document);
    }

    private static string ApplyReplace(string document, int delete, string insert)
    {
        var keep = Math.Max(0, document.Length - delete);
        return document[..keep] + insert;
    }
}
