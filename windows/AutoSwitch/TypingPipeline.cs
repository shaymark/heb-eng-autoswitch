namespace AutoSwitch;

internal interface IReplaceEngine
{
    void SetLayout(string layout);
    CoreAction OnChar(string text);
    CoreAction OnBackspace();
    void Reset();
}

/// <summary>Immutable physical key captured at the moment it was typed.</summary>
internal sealed class KeyRecord
{
    public uint Vk { get; }
    public uint Scan { get; }
    public bool Shift { get; }
    public bool Extended { get; }
    public string Text { get; }
    public bool Repeat { get; }

    public KeyRecord(uint vk, uint scan, bool shift, bool extended, string text, bool repeat = false)
    {
        Vk = vk;
        Scan = scan;
        Shift = shift;
        Extended = extended;
        Text = text;
        Repeat = repeat;
    }

    public static KeyRecord From(KeyStroke stroke, bool repeat = false) =>
        new(stroke.Vk, stroke.Scan, stroke.Shift, stroke.Extended, stroke.Text, repeat || stroke.Repeat);
}

internal sealed class KeyStroke
{
    public uint Vk { get; init; }
    public uint Scan { get; init; }
    public bool Shift { get; init; }
    public bool Extended { get; init; }
    public bool Repeat { get; init; }
    public string Text { get; init; } = "";
    public bool Injected { get; init; }
}

internal sealed class PipelineDecision
{
    public bool Swallow { get; init; }
    public CoreAction? Replacement { get; init; }
}

internal sealed class PendingReplacement
{
    public CoreAction Action { get; init; } = new();
    public KeyRecord[] Keys { get; init; } = [];
    public string LayoutBefore { get; init; } = "en";
}

/// <summary>
/// Decides on key-down and snapshots the physical keys. Injection is a
/// separate step that must run only after every key-up has been delivered.
/// Keys that arrive while a replacement is pending or in progress are queued
/// and replayed afterwards.
/// </summary>
internal sealed class TypingPipeline
{
    private readonly IReplaceEngine _engine;
    private readonly HashSet<uint> _keysDown = new();
    private readonly HashSet<uint> _swallowed = new();
    private readonly List<KeyStroke> _replay = new();
    private readonly List<KeyRecord> _history = new();
    private PendingReplacement? _pending;
    private bool _busy;

    public TypingPipeline(IReplaceEngine engine)
    {
        _engine = engine;
    }

    public bool HasPendingReplacement => _pending != null;
    public bool IsBusy => _busy || _pending != null;
    public bool AnyKeyDown => _keysDown.Count > 0;
    public IReadOnlyList<KeyStroke> ReplayQueue => _replay;
    public IReadOnlyList<KeyRecord> History => _history;

    public PipelineDecision OnKeyDown(KeyStroke stroke, string layout)
    {
        if (stroke.Injected)
        {
            return new PipelineDecision { Swallow = false };
        }

        var repeat = !_keysDown.Add(stroke.Vk);

        if (_pending != null || _busy)
        {
            _swallowed.Add(stroke.Vk);
            // Auto-repeat while a replacement is armed must not land and must
            // not be replayed. A real Backspace is queued and applied after
            // the replacement, against the corrected text.
            if (!repeat || stroke.Vk == NativeMethods.VK_BACK)
            {
                _replay.Add(Clone(stroke, repeat));
            }
            return new PipelineDecision { Swallow = true };
        }

        _engine.SetLayout(layout);

        if (stroke.Vk == NativeMethods.VK_BACK)
        {
            if (_history.Count > 0) _history.RemoveAt(_history.Count - 1);
            var undo = Snapshot(_engine.OnBackspace());
            if (undo.type == "undo")
            {
                Arm(undo, layout);
                return new PipelineDecision { Swallow = true, Replacement = undo };
            }
            return new PipelineDecision { Swallow = false };
        }

        if (string.IsNullOrEmpty(stroke.Text))
        {
            return new PipelineDecision { Swallow = false };
        }

        _history.Add(KeyRecord.From(stroke, repeat));
        var action = Snapshot(_engine.OnChar(stroke.Text));
        if (action.type is "replace" or "undo")
        {
            Arm(action, layout);
            // The triggering character must land so the delete count matches
            // the field. Injection waits until this key is up AND delivered.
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

    public bool TryTakeReplacement(out PendingReplacement pending)
    {
        pending = new PendingReplacement();
        if (_pending == null || _keysDown.Count > 0 || _busy)
        {
            return false;
        }

        pending = _pending;
        _pending = null;
        _busy = true;
        return true;
    }

    public void FinishReplacement(PendingReplacement pending)
    {
        var action = pending.Action;
        var drop = Math.Min(Math.Max(action.delete, 0), _history.Count);
        if (drop > 0) _history.RemoveRange(_history.Count - drop, drop);

        // The same physical keys now produce the converted text. Keep them
        // when the engine still holds the token (mid-word).
        if (action.type is "replace" or "undo")
        {
            var consumedBoundary = action.type == "replace"
                ? action.delete == (action.original?.Length ?? -1) + 1
                : pending.Keys.Length > 0 && IsBoundary(pending.Keys[^1].Text)
                    && action.delete == pending.Keys.Length
                    && (action.insert?.Length ?? 0) == pending.Keys.Length;
            if (!consumedBoundary)
            {
                _history.AddRange(pending.Keys.Select(k => new KeyRecord(k.Vk, k.Scan, k.Shift, k.Extended, k.Text, k.Repeat)));
            }
            else
            {
                // Boundary ended the token; the engine buffer is empty.
                _history.Clear();
            }
        }
    }

    public void EndReplacement() => _busy = false;

    public void Remember(KeyRecord record) => _history.Add(record);

    private static bool IsBoundary(string text) =>
        text is " " or "\t" or "\n" or "." or "," or ";" or ":" or "!" or "?";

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
        _history.Clear();
        _pending = null;
        _busy = false;
    }

    /// <summary>Physical keys that should be replayed for this replacement.</summary>
    public KeyRecord[] KeysFor(CoreAction action)
    {
        var take = Math.Min(Math.Max(action.delete, 0), _history.Count);
        // Repeat key-downs are deleted with the word but not replayed, so the
        // corrected text does not gain an extra copy of that letter.
        return _history.Skip(_history.Count - take)
            .Where(k => !k.Repeat)
            .Select(k => new KeyRecord(k.Vk, k.Scan, k.Shift, k.Extended, k.Text))
            .ToArray();
    }

    private void Arm(CoreAction action, string layout)
    {
        var snapshot = Snapshot(action);
        var take = Math.Min(Math.Max(snapshot.delete, 0), _history.Count);
        var keys = KeysFor(snapshot);
        if (keys.Length != take && !string.IsNullOrEmpty(snapshot.layout))
        {
            var planned = InputEvents.Predict(keys, snapshot.layout);
            if (planned.Length == keys.Length) snapshot.insert = planned;
        }
        _pending = new PendingReplacement
        {
            Action = snapshot,
            Keys = keys,
            LayoutBefore = layout
        };
    }

    private static KeyStroke Clone(KeyStroke stroke, bool repeat) => new()
    {
        Vk = stroke.Vk,
        Scan = stroke.Scan,
        Shift = stroke.Shift,
        Extended = stroke.Extended,
        Repeat = repeat || stroke.Repeat,
        Text = stroke.Text,
        Injected = false
    };

    private static CoreAction Snapshot(CoreAction action) => new()
    {
        type = action.type,
        delete = action.delete,
        insert = action.insert,
        layout = action.layout,
        original = action.original
    };
}
