namespace MyEngine.Core.UI;

public interface IUiEventSink
{
    void PointerEntered(UiNode node);
    void PointerExited(UiNode node);
    void PointerDown(UiNode node);
    void PointerUp(UiNode node);
    void Clicked(UiNode node);
    /// <summary>Lost input, Reset, removal or disable cancels a press without generating a click.</summary>
    void PointerCancelled(UiNode node) { }
}

/// <summary>State machine for hover, press, release and pointer capture.</summary>
public sealed class UiEventRouter
{
    private UiNode? _hovered;
    private UiNode? _captured;
    private int _captureVersion;
    private int _resetVersion;
    private bool _updating;

    public UiNode? Hovered => _hovered;
    public UiNode? Captured => _captured;
    public bool IsPointerOverUi => _hovered != null;
    /// <summary>Includes dragging/releasing outside UI while captured; sampled for this update.</summary>
    public bool ConsumesPointer { get; private set; }

    public void Update(UiPointer pointer, IReadOnlyList<UiNode> drawOrder, IUiEventSink sink)
        => Update(pointer, UiOrdering.HitTestTopmost(drawOrder, pointer.Position), sink);

    /// <summary>Accepts a hit selected by a host across canvases with different viewport scales.</summary>
    public void Update(UiPointer pointer, UiNode? hit, IUiEventSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        if (_updating) throw new InvalidOperationException("UI input updates cannot be nested.");
        _updating = true;
        try
        {
            int resetVersion = _resetVersion;
            if (!Eligible(hit)) hit = null;
            ConsumesPointer = hit != null || _captured != null;
            if (_captured != null && !ValidCapture()) Cancel(sink);
            if (resetVersion != _resetVersion) return;

            if (!ReferenceEquals(hit, _hovered))
            {
                Exit(sink);
                if (resetVersion != _resetVersion) return;
                if (Eligible(hit))
                {
                    _hovered = hit;
                    hit!.IsHovered = true;
                    sink.PointerEntered(hit);
                }
            }
            if (resetVersion != _resetVersion) return;

            if (pointer.PrimaryPressed)
            {
                Cancel(sink);
                if (resetVersion != _resetVersion) return;
                if (Eligible(hit))
                {
                    _captured = hit;
                    _captureVersion = hit!.AttachmentVersion;
                    hit.IsPressed = true;
                    sink.PointerDown(hit);
                }
            }
            if (resetVersion != _resetVersion) return;
            if (_captured != null && !ValidCapture()) Cancel(sink);
            if (resetVersion != _resetVersion) return;

            if (pointer.PrimaryReleased && _captured != null)
            {
                var released = _captured;
                int attachmentVersion = _captureVersion;
                _captured = null;
                released.IsPressed = false;
                sink.PointerUp(released);
                // Up handlers may remove/disable the node or reset the entire system.
                if (resetVersion == _resetVersion && ReferenceEquals(released, hit)
                    && Eligible(released) && released.AttachmentVersion == attachmentVersion)
                    sink.Clicked(released);
            }
            else if (!pointer.PrimaryDown && !pointer.PrimaryPressed)
            {
                Cancel(sink);
            }
            if (resetVersion == _resetVersion && _hovered != null && !Eligible(_hovered)) Exit(sink);
        }
        finally { _updating = false; }
    }

    private static bool Eligible(UiNode? node)
        => node != null && node.Tree != null && node.ActiveInHierarchy && node.HitTestVisible && node.BlocksPointer;

    private bool ValidCapture() => Eligible(_captured) && _captured!.AttachmentVersion == _captureVersion;

    private void Cancel(IUiEventSink sink)
    {
        var captured = _captured;
        _captured = null;
        if (captured == null) return;
        captured.IsPressed = false;
        sink.PointerCancelled(captured);
    }

    private void Exit(IUiEventSink sink)
    {
        var hovered = _hovered;
        _hovered = null;
        if (hovered == null) return;
        hovered.IsHovered = false;
        sink.PointerExited(hovered);
    }

    public void Reset(IUiEventSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _resetVersion++;
        ConsumesPointer = false;
        Cancel(sink);
        Exit(sink);
    }
}
