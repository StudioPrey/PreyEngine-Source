namespace MyEngine.Core.UI;

public enum UiDrawCommandKind { FilledRect }

public readonly struct UiDrawCommand
{
    public UiDrawCommandKind Kind { get; }
    public UiRectF Rect { get; }
    public UiColor Color { get; }
    public UiRectF ClipRect { get; }
    public bool HasClipRect { get; }

    public UiDrawCommand(UiDrawCommandKind kind, UiRectF rect, UiColor color, UiRectF clipRect, bool hasClipRect)
    {
        Kind = kind; Rect = rect; Color = color; ClipRect = clipRect; HasClipRect = hasClipRect;
    }
}

/// <summary>Reusable ordered command buffer. Growth is explicit; Clear is allocation-free.</summary>
public sealed class UiDrawList
{
    private UiDrawCommand[] _commands;
    public int Count { get; private set; }
    public ReadOnlySpan<UiDrawCommand> Commands => _commands.AsSpan(0, Count);

    public UiDrawList(int initialCapacity = 64)
    {
        if (initialCapacity < 1) throw new ArgumentOutOfRangeException(nameof(initialCapacity));
        _commands = new UiDrawCommand[initialCapacity];
    }

    public void Clear() => Count = 0;

    public void AddFilledRect(UiRectF rect, UiColor color, UiRectF? clipRect = null)
    {
        if (Count == _commands.Length) Array.Resize(ref _commands, _commands.Length * 2);
        _commands[Count++] = new UiDrawCommand(UiDrawCommandKind.FilledRect, rect, color, clipRect ?? default, clipRect.HasValue);
    }
}
