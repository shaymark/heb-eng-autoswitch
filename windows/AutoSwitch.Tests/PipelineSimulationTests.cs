using AutoSwitch;
using Xunit;

namespace AutoSwitch.Tests;

public class PipelineSimulationTests
{
    private const string Sentence =
        "שלום מה שלומך היום hello how are you today שלום מה שלומך היום hello how are you today";

    [Theory]
    [InlineData("en")]
    [InlineData("he")]
    public void FastSentenceWithRolloverEndsAsTheIntendedText(string startLayout)
    {
        var sim = new PipelineSimulator(startLayout);
        sim.TypeIntended(Sentence, rollover: true, autoRepeatEvery: 0);
        Assert.Equal(Sentence, sim.Field.Text);
        Assert.False(sim.InjectedWhileKeyHeld);
        Assert.DoesNotContain("llllo", sim.Field.Text);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("he")]
    public void FastSentenceWithRolloverAndAutoRepeatEndsAsTheIntendedText(string startLayout)
    {
        var sim = new PipelineSimulator(startLayout);
        sim.TypeIntended(Sentence, rollover: true, autoRepeatEvery: 7);
        Assert.Equal(Sentence, sim.Field.Text);
        Assert.False(sim.InjectedWhileKeyHeld);
        Assert.DoesNotContain("llllo", sim.Field.Text);
    }

    [Theory]
    [InlineData("he")]
    [InlineData("en")]
    public void FastHelloIsReplacedWithTheOriginalLetters(string startLayout)
    {
        var sim = new PipelineSimulator(startLayout);
        sim.TypeIntended("hello", rollover: true, autoRepeatEvery: 0);
        Assert.Equal("hello", sim.Field.Text);
        Assert.DoesNotContain("llllo", sim.Field.Text);
        Assert.False(sim.InjectedWhileKeyHeld);
    }

    [Fact]
    public void HelloKeepsDistinctLettersWhenTheNextKeyOverlapsThePreviousRelease()
    {
        var sim = new PipelineSimulator("he");
        sim.TypeIntended("hello", rollover: true, autoRepeatEvery: 3);
        Assert.Equal("hello", sim.Field.Text);
        Assert.DoesNotContain("llllo", sim.Field.Text);
        Assert.DoesNotContain("helllo", sim.Field.Text);
    }

    [Fact]
    public void BackspaceDuringReplacementIsAppliedToTheCorrectedText()
    {
        var sim = new PipelineSimulator("he");
        var typed = 0;
        foreach (var ch in "hello")
        {
            typed++;
            sim.TypeIntended(ch.ToString(), rollover: false, autoRepeatEvery: 0, flush: false);
            if (sim.Pipeline.HasPendingReplacement) break;
        }
        Assert.True(sim.Pipeline.HasPendingReplacement);
        sim.Backspace();
        sim.FlushPending();
        Assert.Equal("hello"[..(typed - 1)], sim.Field.Text);
    }

    [Fact]
    public void ReplacementSnapshotIsNotRewrittenByTheKeyHeldDuringInjection()
    {
        var sim = new PipelineSimulator("he");
        sim.TypeIntended("what", rollover: true, autoRepeatEvery: 0);
        Assert.Equal("what", sim.Field.Text);
        Assert.DoesNotContain("tttt", sim.Field.Text);
    }

    [Fact]
    public void InjectingBeforeTheTriggerKeyUpIsDeliveredRepeatsThatKey()
    {
        // v0.1.3 waited until the pipeline saw the key-up, then injected from
        // inside the hook, before Windows delivered that key-up. The key still
        // read as down, so "hell" became "llll" and the following "o" made "llllo".
        var field = new VirtualTextField("he");
        foreach (var typed in "יקךך")
        {
            field.DeliverDown(typed, 'l');
            if (typed != 'ך' || field.Text.Length < 4) field.DeliverUp();
        }
        Assert.True(field.KeyIsDown);
        for (var i = 0; i < 4; i++) field.Backspace();
        field.InjectUnicode("hell", keyStillDown: true);
        field.DeliverUp();
        field.Layout = "en";
        field.DeliverDown('o', 'o');
        field.DeliverUp();
        Assert.Equal("llllo", field.Text);
    }

    [Fact]
    public void InjectedEventsAreIgnoredAndDoNotEnterTheBuffer()
    {
        var engine = new RecordingEngine();
        var pipeline = new TypingPipeline(engine);
        var injected = new KeyStroke { Vk = 0x4C, Scan = 0x26, Text = "l", Injected = true };
        var decision = pipeline.OnKeyDown(injected, "en");
        Assert.False(decision.Swallow);
        Assert.Empty(pipeline.History);
        Assert.Equal(0, engine.Chars);
        pipeline.OnKeyUp(injected);
        Assert.False(pipeline.AnyKeyDown);
    }

    [Fact]
    public void DecisionSnapshotStaysFixedWhenLaterKeysArrive()
    {
        var sim = new PipelineSimulator("he");
        foreach (var ch in "hello")
        {
            sim.TypeIntended(ch.ToString(), rollover: false, autoRepeatEvery: 0, flush: false);
            if (sim.Pipeline.HasPendingReplacement) break;
        }
        Assert.True(sim.Pipeline.HasPendingReplacement);
        var before = sim.LastArmedKeys.Select(k => k.Vk).ToArray();
        Assert.NotEmpty(before);
        sim.PressWithoutFlush('x');
        Assert.Equal(before, sim.LastArmedKeys.Select(k => k.Vk).ToArray());
        Assert.NotEmpty(sim.Pipeline.ReplayQueue);
    }

    [Fact]
    public void ScancodeBatchForHelloUsesDistinctScansAndDownUpPairs()
    {
        var keys = "hello".Select(ch =>
        {
            var vk = VkFor(ch);
            return new KeyRecord(vk, LayoutMap.ScanForVirtualKey(vk), false, false, ch.ToString());
        }).ToArray();

        var events = InputEvents.ForScancodeReplacement(keys.Length, keys);
        Assert.Equal(keys.Length * 2 + keys.Length * 2, events.Length);

        var replay = events.Skip(keys.Length * 2).ToArray();
        var scans = new List<ushort>();
        for (var i = 0; i < replay.Length; i += 2)
        {
            Assert.Equal(NativeMethods.KEYEVENTF_SCANCODE, replay[i].dwFlags);
            Assert.Equal(NativeMethods.KEYEVENTF_SCANCODE | NativeMethods.KEYEVENTF_KEYUP, replay[i + 1].dwFlags);
            Assert.Equal(replay[i].wScan, replay[i + 1].wScan);
            Assert.Equal(NativeMethods.InjectMagic, replay[i].dwExtraInfo);
            scans.Add(replay[i].wScan);
        }

        Assert.Equal(keys.Select(k => (ushort)k.Scan).ToArray(), scans);
        Assert.Equal(4, scans.Distinct().Count()); // h, e, l, o — the two l scans match
        Assert.Equal("hello", InputEvents.Predict(keys, "en"));
        Assert.Equal("יקךךם", InputEvents.Predict(keys, "he"));
    }

    private static uint VkFor(char intended)
    {
        for (uint vk = 0x08; vk <= 0xDE; vk++)
        {
            if (LayoutMap.FromVirtualKey(vk, "en", false) == intended.ToString()) return vk;
        }
        return intended;
    }
}

internal sealed class RecordingEngine : IReplaceEngine
{
    public int Chars { get; private set; }
    public void SetLayout(string layout) { }
    public CoreAction OnChar(string text) { Chars++; return new CoreAction(); }
    public CoreAction OnBackspace() => new();
    public void Reset() { }
}

internal sealed class PipelineSimulator
{
    private readonly CoreNative _engine;
    public TypingPipeline Pipeline { get; }
    public VirtualTextField Field { get; }
    private readonly HashSet<uint> _fieldDown = new();
    public bool InjectedWhileKeyHeld { get; private set; }
    public KeyRecord[] LastArmedKeys { get; private set; } = [];
    public string ExpectedText { get; private set; } = "";

    public PipelineSimulator(string startLayout)
    {
        _engine = new CoreNative();
        Pipeline = new TypingPipeline(_engine);
        Field = new VirtualTextField(startLayout);
        _engine.SetLayout(startLayout);
    }

    public void TypeIntended(string text, bool rollover, int autoRepeatEvery, bool flush = true)
    {
        var pendingUps = new Queue<KeyStroke>();
        var n = 0;
        foreach (var intended in text)
        {
            n++;
            var stroke = StrokeFor(intended, Field.Layout);
            // The same physical key cannot go down again until it has come up.
            // "hello" needs that release between the two l presses; otherwise
            // the second l looks like auto-repeat.
            if (rollover && pendingUps.Count > 0 && pendingUps.Peek().Vk == stroke.Vk)
            {
                Release(pendingUps.Dequeue());
                if (flush) FlushAfterDelivery();
                // The flush may have switched the layout. Translate the key
                // again so a following press is not delivered as the old layout.
                stroke = StrokeFor(intended, Field.Layout);
            }
            Press(stroke);
            if (autoRepeatEvery > 0 && n % autoRepeatEvery == 0)
            {
                // Second key-down before key-up. If a replacement is already
                // armed, the pipeline swallows the repeat. If the repeat lands
                // and arms the replacement, the replacement deletes that extra
                // letter and does not type it back. Otherwise erase it so the
                // intended sentence stays unchanged.
                var landed = Press(stroke);
                if (landed && !Pipeline.HasPendingReplacement) Backspace();
            }

            var up = new KeyStroke { Vk = stroke.Vk, Scan = stroke.Scan, Shift = stroke.Shift, Injected = false };
            if (rollover)
            {
                pendingUps.Enqueue(up);
                if (pendingUps.Count > 1)
                {
                    Release(pendingUps.Dequeue());
                    if (flush) FlushAfterDelivery();
                }
            }
            else
            {
                Release(up);
                if (flush) FlushAfterDelivery();
            }
        }

        while (pendingUps.Count > 0)
        {
            Release(pendingUps.Dequeue());
            if (flush) FlushAfterDelivery();
        }
    }

    public void PressWithoutFlush(char intended)
    {
        Press(StrokeFor(intended, Field.Layout));
    }

    public void FlushPending() => FlushAfterDelivery();

    public void Backspace()
    {
        var stroke = new KeyStroke { Vk = NativeMethods.VK_BACK, Scan = 0x0E, Text = "", Injected = false };
        var decision = Pipeline.OnKeyDown(stroke, Field.Layout);
        if (!decision.Swallow) Field.Backspace();
        Pipeline.OnKeyUp(stroke);
        if (decision.Swallow && Pipeline.HasPendingReplacement)
        {
            // Queued until the replacement finishes; Flush applies it.
        }
    }

    private bool Press(KeyStroke stroke)
    {
        var decision = Pipeline.OnKeyDown(stroke, Field.Layout);
        if (decision.Replacement != null)
        {
            LastArmedKeys = Pipeline.History.TakeLast(decision.Replacement.delete).ToArray();
        }
        if (!decision.Swallow && stroke.Text.Length > 0)
        {
            // Auto-repeat types another character but does not press the key again.
            if (!_fieldDown.Add(stroke.Vk))
            {
                Field.DeliverRepeat(stroke.Text[0]);
            }
            else
            {
                Field.DeliverDown(stroke.Text[0], stroke.Text[0]);
            }
            return true;
        }
        return false;
    }

    private void Release(KeyStroke up)
    {
        var decision = Pipeline.OnKeyUp(up);
        if (!decision.Swallow)
        {
            _fieldDown.Remove(up.Vk);
            Field.DeliverUp();
        }
    }

    private void FlushAfterDelivery()
    {
        if (Field.KeyIsDown)
        {
            // A rollover key is still physically down. Real injection waits.
            if (Pipeline.HasPendingReplacement) return;
        }

        if (!Pipeline.TryTakeReplacement(out var pending)) return;

        if (Field.KeyIsDown) InjectedWhileKeyHeld = true;

        Field.ApplyScancodeReplacement(pending);
        Pipeline.FinishReplacement(pending);
        if (!string.IsNullOrEmpty(pending.Action.layout))
        {
            Field.Layout = pending.Action.layout;
            _engine.SetLayout(pending.Action.layout);
        }

        // Replay only after the layout switch from the replacement is in effect.
        foreach (var stroke in Pipeline.TakeReplay())
        {
            if (stroke.Vk == NativeMethods.VK_BACK)
            {
                _engine.DisarmUndo();
                Field.Backspace();
                _engine.OnBackspace();
                continue;
            }

            var text = LayoutMap.FromVirtualKey(stroke.Vk, Field.Layout, stroke.Shift);
            if (string.IsNullOrEmpty(text)) text = stroke.Text;
            if (string.IsNullOrEmpty(text)) continue;
            Field.DeliverDown(text[0], text[0]);
            Field.DeliverUp();
            Pipeline.Remember(KeyRecord.From(stroke));
            var follow = _engine.OnChar(text);
            if (follow.type is "replace" or "undo")
            {
                var again = new PendingReplacement
                {
                    Action = follow,
                    Keys = [KeyRecord.From(stroke)],
                    LayoutBefore = Field.Layout
                };
                Field.ApplyScancodeReplacement(again);
                if (!string.IsNullOrEmpty(follow.layout))
                {
                    Field.Layout = follow.layout;
                    _engine.SetLayout(follow.layout);
                }
            }
        }

        Pipeline.EndReplacement();
    }

    private static KeyStroke StrokeFor(char intended, string layout)
    {
        var vk = VkForIntended(intended);
        var produced = LayoutMap.FromVirtualKey(vk, layout, false);
        if (string.IsNullOrEmpty(produced)) produced = intended.ToString();
        return new KeyStroke
        {
            Vk = vk,
            Scan = LayoutMap.ScanForVirtualKey(vk),
            Text = produced,
            Injected = false
        };
    }

    private static uint VkForIntended(char intended)
    {
        if (intended == ' ') return 0x20;
        var scriptLayout = intended <= 0x7f ? "en" : "he";
        for (uint vk = 0x08; vk <= 0xDE; vk++)
        {
            if (LayoutMap.FromVirtualKey(vk, scriptLayout, false) == intended.ToString()) return vk;
        }
        return intended;
    }
}

internal sealed class VirtualTextField
{
    private readonly List<char> _chars = new();
    private char _heldChar;
    private int _downCount;

    public string Layout { get; set; }
    public string Text => new(_chars.ToArray());
    public bool KeyIsDown => _downCount > 0;

    public VirtualTextField(string layout) => Layout = layout;

    public void DeliverDown(char produced, char held)
    {
        _heldChar = held == default ? produced : held;
        _downCount++;
        _chars.Add(produced);
    }

    public void DeliverRepeat(char produced)
    {
        _heldChar = produced;
        _chars.Add(produced);
    }

    public void DeliverUp()
    {
        if (_downCount > 0) _downCount--;
    }

    public void Backspace()
    {
        if (_chars.Count > 0) _chars.RemoveAt(_chars.Count - 1);
    }

    public void InjectUnicode(string text, bool keyStillDown)
    {
        foreach (var ch in text)
        {
            _chars.Add(keyStillDown ? _heldChar : ch);
        }
    }

    public void ApplyScancodeReplacement(PendingReplacement pending)
    {
        var action = pending.Action;
        // Layout switches first, then the original scans are replayed.
        if (!string.IsNullOrEmpty(action.layout)) Layout = action.layout;

        for (var i = 0; i < action.delete && _chars.Count > 0; i++)
        {
            _chars.RemoveAt(_chars.Count - 1);
        }

        if (pending.Keys.Length > 0 && pending.Keys.Length <= action.delete
            && InputEvents.Predict(pending.Keys, Layout) == (action.insert ?? ""))
        {
            foreach (var key in pending.Keys)
            {
                var produced = LayoutMap.FromVirtualKey(key.Vk, Layout, key.Shift);
                _chars.Add(string.IsNullOrEmpty(produced) ? '?' : produced[0]);
            }
            return;
        }

        InjectUnicode(action.insert ?? "", keyStillDown: KeyIsDown);
    }
}
