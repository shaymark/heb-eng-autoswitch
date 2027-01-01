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
        sim.TypeIntended(Sentence, rollover: true);
        Assert.Equal(Sentence, sim.Field.Text);
        Assert.False(sim.InjectedWhileKeyHeld);
    }

    [Fact]
    public void ReplacementSnapshotIsNotRewrittenByTheKeyHeldDuringInjection()
    {
        var sim = new PipelineSimulator("he");
        // "what" typed on the Hebrew layout is 'ישא. The last key is T / א.
        sim.TypeIntended("what", rollover: true);
        Assert.Equal("what", sim.Field.Text);
        Assert.DoesNotContain("tttt", sim.Field.Text);
    }

    [Fact]
    public void HeldKeyDuringUnicodeInjectionRepeatsThatKey()
    {
        var field = new VirtualTextField("he");
        field.KeyDown('א', 't');
        field.InjectUnicode("what", keysHeld: true);
        Assert.Equal("אtttt", field.Text);
    }
}

internal sealed class PipelineSimulator
{
    private readonly CoreNative _engine;
    private readonly TypingPipeline _pipeline;
    public VirtualTextField Field { get; }
    public bool InjectedWhileKeyHeld { get; private set; }

    public PipelineSimulator(string startLayout)
    {
        _engine = new CoreNative();
        _pipeline = new TypingPipeline(_engine);
        Field = new VirtualTextField(startLayout);
        _engine.SetLayout(startLayout);
    }

    public void TypeIntended(string text, bool rollover)
    {
        var pendingUps = new Queue<KeyStroke>();
        foreach (var intended in text)
        {
            var stroke = StrokeFor(intended, Field.Layout);
            var decision = _pipeline.OnKeyDown(stroke, Field.Layout);
            if (!decision.Swallow)
            {
                Field.KeyDown(stroke.Text[0], LayoutMap.FromVirtualKey(stroke.Vk, Field.Layout, false).FirstOrDefault());
            }

            var up = new KeyStroke { Vk = stroke.Vk, Scan = stroke.Scan, Injected = false };
            if (rollover)
            {
                pendingUps.Enqueue(up);
                if (pendingUps.Count > 1)
                {
                    Release(pendingUps.Dequeue());
                }
            }
            else
            {
                Release(up);
            }

            Flush();
        }

        while (pendingUps.Count > 0)
        {
            Release(pendingUps.Dequeue());
            Flush();
        }
    }

    private void Release(KeyStroke up)
    {
        var decision = _pipeline.OnKeyUp(up);
        if (!decision.Swallow)
        {
            Field.KeyUp(up.Vk);
        }
    }

    private void Flush()
    {
        if (!_pipeline.TryTakeReplacement(out var action))
        {
            return;
        }

        if (_pipeline.AnyKeyDown)
        {
            InjectedWhileKeyHeld = true;
        }

        Field.ApplyReplacement(action, keysHeld: _pipeline.AnyKeyDown);
        if (!string.IsNullOrEmpty(action.layout))
        {
            Field.Layout = action.layout;
            _engine.SetLayout(action.layout);
        }

        foreach (var stroke in _pipeline.TakeReplay())
        {
            var text = LayoutMap.FromVirtualKey(stroke.Vk, Field.Layout, false);
            if (string.IsNullOrEmpty(text))
            {
                text = stroke.Text;
            }
            if (string.IsNullOrEmpty(text)) continue;
            Field.KeyDown(text[0], text[0]);
            Field.KeyUp(stroke.Vk);
            var follow = _engine.OnChar(text);
            if (follow.type is "replace" or "undo")
            {
                Field.ApplyReplacement(follow, keysHeld: false);
                if (!string.IsNullOrEmpty(follow.layout))
                {
                    Field.Layout = follow.layout;
                    _engine.SetLayout(follow.layout);
                }
            }
        }
    }

    private static KeyStroke StrokeFor(char intended, string layout)
    {
        var vk = VkForIntended(intended);
        var produced = LayoutMap.FromVirtualKey(vk, layout, false);
        if (string.IsNullOrEmpty(produced))
        {
            produced = intended.ToString();
        }
        return new KeyStroke { Vk = vk, Scan = vk, Text = produced, Injected = false };
    }

    private static uint VkForIntended(char intended)
    {
        if (intended == ' ') return 0x20;
        // Find the physical key that produces this character on the layout
        // that matches the character's script.
        var scriptLayout = intended <= 0x7f ? "en" : "he";
        for (uint vk = 0x08; vk <= 0xDE; vk++)
        {
            if (LayoutMap.FromVirtualKey(vk, scriptLayout, false) == intended.ToString())
            {
                return vk;
            }
        }
        return intended;
    }
}

internal sealed class VirtualTextField
{
    private readonly List<char> _chars = new();
    private readonly HashSet<uint> _down = new();
    private char _heldChar;

    public string Layout { get; set; }
    public string Text => new(_chars.ToArray());

    public VirtualTextField(string layout)
    {
        Layout = layout;
    }

    public void KeyDown(char produced, char held)
    {
        _heldChar = held == default ? produced : held;
        _chars.Add(produced);
    }

    public void KeyUp(uint vk) => _down.Remove(vk);

    public void InjectUnicode(string text, bool keysHeld)
    {
        foreach (var ch in text)
        {
            _chars.Add(keysHeld ? _heldChar : ch);
        }
    }

    public void ApplyReplacement(CoreAction action, bool keysHeld)
    {
        for (var i = 0; i < action.delete && _chars.Count > 0; i++)
        {
            _chars.RemoveAt(_chars.Count - 1);
        }
        InjectUnicode(action.insert ?? "", keysHeld);
    }
}
