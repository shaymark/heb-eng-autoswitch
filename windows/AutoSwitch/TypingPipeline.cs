namespace AutoSwitch;

internal interface IReplaceEngine
{
    void SetLayout(string layout);
    CoreAction OnChar(string text);
    CoreAction OnBackspace();
    void Reset();
}

internal sealed class KeyStroke
{
    public uint Vk { get; init; }
    public uint Scan { get; init; }
    public string Text { get; init; } = "";
    public bool Injected { get; init; }
}

internal sealed class PipelineDecision
{
    public bool Swallow { get; init; }
    public CoreAction? Replacement { get; init; }
}

/// <summary>
/// Deterministic hook pipeline: decide on key-down, but inject only after every
/// physical key is up. Injecting while a key is held makes Windows turn each
/// Unicode packet into that held key, which is the repeated-letter bug.
/// </summary>
internal sealed class TypingPipeline
{
    private readonly IReplaceEngine _engine;
    private readonly HashSet<uint> _keysDown = new();
    private readonly HashSet<uint> _swallowed = new();
    private readonly List<KeyStroke> _replay = new();
    private CoreAction? _pending;
    private uint? _triggerVk;

    public TypingPipeline(IReplaceEngine engine)
    {
        _engine = engine;
    }

    public bool HasPendingReplacement => _pending != null;
    public bool AnyKeyDown => _keysDown.Count > 0;
    public IReadOnlyList<KeyStroke> ReplayQueue => _replay;

    public PipelineDecision OnKeyDown(KeyStroke stroke, string layout)
    {
        if (stroke.Injected)
        {
            return new PipelineDecision { Swallow = false };
        }

        _keysDown.Add(stroke.Vk);

        if (_pending != null)
        {
            _swallowed.Add(stroke.Vk);
            _replay.Add(stroke);
            return new PipelineDecision { Swallow = true };
        }

        _engine.SetLayout(layout);

        if (stroke.Vk == NativeMethods.VK_BACK)
        {
            var undo = Snapshot(_engine.OnBackspace());
            if (undo.type == "undo")
            {
                Arm(undo, stroke.Vk);
                return new PipelineDecision { Swallow = true, Replacement = undo };
            }
            return new PipelineDecision { Swallow = false };
        }

        if (string.IsNullOrEmpty(stroke.Text))
        {
            return new PipelineDecision { Swallow = false };
        }

        var action = Snapshot(_engine.OnChar(stroke.Text));
        if (action.type is "replace" or "undo")
        {
            Arm(action, stroke.Vk);
            // Let the triggering character land so the delete count matches
            // the text field. Injection waits until this key comes back up.
            return new PipelineDecision { Swallow = false, Replacement = action };
        }

        return new PipelineDecision { Swallow = false };
    }

    public PipelineDecision OnKeyUp(KeyStroke stroke)
    {
        if (stroke.Injected)
        {
            return new PipelineDecision { Swallow = false };
        }

        _keysDown.Remove(stroke.Vk);
        if (_swallowed.Remove(stroke.Vk))
        {
            return new PipelineDecision { Swallow = true };
        }

        return new PipelineDecision { Swallow = false };
    }

    public bool TryTakeReplacement(out CoreAction action)
    {
        action = new CoreAction();
        if (_pending == null || _keysDown.Count > 0)
        {
            return false;
        }

        action = _pending;
        _pending = null;
        _triggerVk = null;
        return true;
    }

    public List<KeyStroke> TakeReplay()
    {
        var copy = _replay.ToList();
        _replay.Clear();
        return copy;
    }

    public void ResetHolds()
    {
        _keysDown.Clear();
        _swallowed.Clear();
        _replay.Clear();
        _pending = null;
        _triggerVk = null;
    }

    private void Arm(CoreAction action, uint triggerVk)
    {
        _pending = Snapshot(action);
        _triggerVk = triggerVk;
    }

    private static CoreAction Snapshot(CoreAction action) => new()
    {
        type = action.type,
        delete = action.delete,
        insert = action.insert,
        layout = action.layout,
        original = action.original
    };
}
