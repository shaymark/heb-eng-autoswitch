using System.Runtime.InteropServices;
using System.Text.Json;
using AutoSwitch;
using Xunit;

namespace AutoSwitch.Tests;

public class InputAndReplacementTests
{
    [Fact]
    public void InputStructMatchesNativeX64SizeAndOffsets()
    {
        Assert.Equal(8, IntPtr.Size);
        Assert.Equal(40, Marshal.SizeOf<NativeMethods.INPUT>());
        Assert.Equal(0, Marshal.OffsetOf<NativeMethods.INPUT>("type").ToInt32());
        Assert.Equal(8, Marshal.OffsetOf<NativeMethods.INPUT>("wVk").ToInt32());
        Assert.Equal(10, Marshal.OffsetOf<NativeMethods.INPUT>("wScan").ToInt32());
        Assert.Equal(12, Marshal.OffsetOf<NativeMethods.INPUT>("dwFlags").ToInt32());
        Assert.Equal(24, Marshal.OffsetOf<NativeMethods.INPUT>("dwExtraInfo").ToInt32());
    }

    [Theory]
    [InlineData("what")]
    [InlineData("hello")]
    [InlineData("שלום")]
    [InlineData("יקךךם")]
    public void ReplacementBatchKeepsADistinctCharacterInEveryUnicodeEvent(string insert)
    {
        var events = InputEvents.ForReplacement(insert.Length, insert);
        Assert.Equal(insert.Length * 4, events.Length);

        for (var i = 0; i < insert.Length; i++)
        {
            var down = events[insert.Length * 2 + i * 2];
            var up = events[insert.Length * 2 + i * 2 + 1];
            Assert.Equal(insert[i], (char)down.wScan);
            Assert.Equal(insert[i], (char)up.wScan);
            Assert.Equal(NativeMethods.KEYEVENTF_UNICODE, down.dwFlags);
            Assert.Equal(NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP, up.dwFlags);
            Assert.Equal(0, down.wVk);
            AssertNativeScan(down, insert[i], NativeMethods.KEYEVENTF_UNICODE);
            AssertNativeScan(up, insert[i], NativeMethods.KEYEVENTF_UNICODE | NativeMethods.KEYEVENTF_KEYUP);
        }

        var scans = events.Skip(insert.Length * 2).Where((_, idx) => idx % 2 == 0).Select(e => (char)e.wScan).ToArray();
        Assert.Equal(insert.ToCharArray(), scans);
        Assert.True(scans.Distinct().Count() > 1 || insert.Distinct().Count() == 1);
    }

    [Fact]
    public void WhatBatchDoesNotRepeatTheLastLetter()
    {
        var events = InputEvents.ForReplacement(4, "what");
        var typed = events.Skip(8).Where((_, idx) => idx % 2 == 0).Select(e => (char)e.wScan).ToArray();
        Assert.Equal(new[] { 'w', 'h', 'a', 't' }, typed);
        Assert.DoesNotContain('t', typed.Take(3));
    }

    [Fact]
    public void CoreReplaceJsonKeepsDeleteAndInsert()
    {
        const string json = """{"type":"replace","delete":4,"insert":"what","layout":"en","original":"'ישא"}""";
        var action = JsonSerializer.Deserialize<CoreAction>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        Assert.NotNull(action);
        Assert.Equal("replace", action!.type);
        Assert.Equal(4, action.delete);
        Assert.Equal("what", action.insert);
        Assert.Equal("'ישא", action.original);
    }

    [Fact]
    public void HebrewVirtualKeysForWhatMatchSi1452()
    {
        Assert.Equal("'", LayoutMap.FromVirtualKey(0x57, "he", shift: false));
        Assert.Equal("י", LayoutMap.FromVirtualKey(0x48, "he", shift: false));
        Assert.Equal("ש", LayoutMap.FromVirtualKey(0x41, "he", shift: false));
        Assert.Equal("א", LayoutMap.FromVirtualKey(0x54, "he", shift: false));
    }

    private static void AssertNativeScan(NativeMethods.INPUT input, char expected, uint flags)
    {
        var size = Marshal.SizeOf<NativeMethods.INPUT>();
        var ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(input, ptr, false);
            var bytes = new byte[size];
            Marshal.Copy(ptr, bytes, 0, size);
            Assert.Equal(expected, (char)BitConverter.ToUInt16(bytes, 10));
            Assert.Equal(flags, BitConverter.ToUInt32(bytes, 12));
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }
}
