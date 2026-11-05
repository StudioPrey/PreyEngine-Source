using MyEngine.Core.ECS;
using MyEngine.Core.SceneSystem;

namespace MyEngine.Core.UI;

/// <summary>One canvas's prepared frame. Buffers are owned by the adapter and reused each frame.</summary>
public sealed class UiCanvasFrame
{
    public UiCanvas Canvas { get; }
    public UiViewport Viewport { get; internal set; }
    public UiTree Tree { get; } = new();
    public UiDrawList DrawList { get; } = new();
    internal bool Seen;
    internal int RootCount;
    internal UiCanvasFrame(UiCanvas canvas) => Canvas = canvas;
}

/// <summary>
/// Opt-in scene-to-UI adapter. Each viewport owns its own instance; no static scene, renderer or input
/// state. Prepare is also usable for a noninteractive preview. Update samples window-space input once.
/// Disabled rectangles prune their UI subtree. Objects without a rectangle are transparent hierarchy
/// groups. Nested canvases start a new screen-space layout/clip boundary and inherit ancestor activation.
/// </summary>
public sealed class UiSceneAdapter : IDisposable, IUiEventSink
{
    private sealed class Entry
    {
        internal readonly UiRect Rect;
        internal readonly UiNode Node;
        internal bool Seen;
        internal int ChildCount;
        internal Entry(UiRect rect) { Rect = rect; Node = new UiNode(rect.Owner.Id); }
    }

    private readonly Scene _scene;
    private readonly Dictionary<UiRect, Entry> _entries = new();
    private readonly Dictionary<UiNode, Entry> _byNode = new();
    private readonly Dictionary<UiCanvas, UiCanvasFrame> _canvasFrames = new();
    private readonly List<UiCanvasFrame> _frames = new();
    private readonly List<Entry> _removed = new();
    private readonly List<UiCanvas> _removedCanvases = new();
    private readonly UiEventRouter _router = new();
    private UiButton? _pressedButton;
    private bool _disposed;
    private bool _updating;
    private bool _consumesPointer;

    public IReadOnlyList<UiCanvasFrame> Frames => _frames;
    public bool ConsumesPointer => _consumesPointer;
    public UiNode? Hovered => _router.Hovered;
    public UiNode? Captured => _router.Captured;

    public UiSceneAdapter(Scene scene) => _scene = scene ?? throw new ArgumentNullException(nameof(scene));

    /// <summary>Safe area is in viewport-local pixels. Layout and draw commands use canvas units.</summary>
    public void Prepare(UiVec2 windowOrigin, UiVec2 pixelSize, UiRectF? safeAreaPixels = null)
    {
        ThrowIfUnavailable();
        PrepareCore(windowOrigin, pixelSize, safeAreaPixels);
    }

    public void Update(UiVec2 windowOrigin, UiVec2 pixelSize, UiPointer windowPointer, UiRectF? safeAreaPixels = null)
    {
        ThrowIfUnavailable();
        _updating = true;
        try
        {
            bool hadCapture = _router.Captured != null;
            PrepareCore(windowOrigin, pixelSize, safeAreaPixels);
            UiNode? hit = null;
            for (int i = _frames.Count - 1; i >= 0 && hit == null; i--)
            {
                var frame = _frames[i];
                hit = UiOrdering.HitTestTopmost(frame.Tree.VisitOrder, frame.Viewport.WindowToCanvas(windowPointer.Position));
            }
            _router.Update(windowPointer, hit, this);
            bool consumed = hadCapture || _router.ConsumesPointer;
            if (_router.Captured == null) _pressedButton = null;
            // Click callbacks can destroy objects, reparent controls, or open a different canvas.
            // Reflect those changes before producing the frame the host will draw.
            if (!_disposed) PrepareCore(windowOrigin, pixelSize, safeAreaPixels);
            _consumesPointer = consumed;
        }
        finally { _updating = false; }
    }

    public UiNode? GetNode(UiRect rect) => _entries.TryGetValue(rect, out var entry) ? entry.Node : null;

    /// <summary>Editor selection uses the same prepared order and clipping without generating events.</summary>
    public UiRect? HitTest(UiVec2 viewportPoint, bool includeNonRaycastTargets = false)
    {
        for (int i = _frames.Count - 1; i >= 0; i--)
        {
            var frame = _frames[i];
            if (includeNonRaycastTargets)
            {
                var point = frame.Viewport.WindowToCanvas(viewportPoint);
                for (int index = frame.Tree.VisitOrder.Count - 1; index >= 0; index--)
                {
                    var candidate = frame.Tree.VisitOrder[index];
                    if (candidate.ComputedRect.Contains(point) && candidate.ComputedClipRect.Contains(point)
                        && _byNode.TryGetValue(candidate, out var candidateEntry)
                        && candidateEntry.Rect.Owner.GetComponent<UiCanvas>() == null)
                        return candidateEntry.Rect;
                }
                continue;
            }
            var node = UiOrdering.HitTestTopmost(frame.Tree.VisitOrder, frame.Viewport.WindowToCanvas(viewportPoint));
            if (node != null && _byNode.TryGetValue(node, out var entry)) return entry.Rect;
        }
        return null;
    }

    public void Render(IUiRenderer renderer)
    {
        ThrowIfUnavailable();
        ArgumentNullException.ThrowIfNull(renderer);
        for (int i = 0; i < _frames.Count; i++)
        {
            var frame = _frames[i];
            renderer.Render(frame.Viewport, frame.DrawList.Commands);
        }
    }

    private void PrepareCore(UiVec2 origin, UiVec2 pixels, UiRectF? safeAreaPixels)
    {
        // Validate host geometry even if the scene currently contains no canvases.
        UiViewport.Create(origin, pixels, pixels, UiScaleMode.ConstantPixel, safeArea: safeAreaPixels);
        foreach (var entry in _entries.Values) { entry.Seen = false; entry.ChildCount = 0; }
        foreach (var frame in _canvasFrames.Values) { frame.Seen = false; frame.RootCount = 0; }
        _frames.Clear();
        for (int i = 0; i < _scene.GameObjects.Count; i++)
        {
            var go = _scene.GameObjects[i];
            var canvas = go.GetComponent<UiCanvas>();
            if (canvas == null || !canvas.Enabled || !go.ActiveInHierarchy || !AncestorsEnabled(go)) continue;
            if (!_canvasFrames.TryGetValue(canvas, out var frame))
            {
                frame = new UiCanvasFrame(canvas);
                _canvasFrames.Add(canvas, frame);
            }
            frame.Seen = true;
            var viewport = UiViewport.Create(origin, pixels, canvas.ReferenceResolution, canvas.ScaleMode, canvas.MatchWidthOrHeight);
            if (safeAreaPixels is { } safe)
                viewport = new UiViewport(origin, pixels, canvas.ReferenceResolution, viewport.Scale,
                    new UiRectF(safe.X / viewport.Scale, safe.Y / viewport.Scale, safe.Width / viewport.Scale, safe.Height / viewport.Scale));
            frame.Viewport = viewport;
            frame.Tree.SortOrder = canvas.SortOrder;
            _frames.Add(frame);
            Visit(go, frame, null);
        }

        _removed.Clear();
        foreach (var entry in _entries.Values) if (!entry.Seen) _removed.Add(entry);
        for (int i = 0; i < _removed.Count; i++)
        {
            var entry = _removed[i];
            entry.Node.Detach();
            _entries.Remove(entry.Rect);
            _byNode.Remove(entry.Node);
        }
        _removed.Clear();
        _removedCanvases.Clear();
        foreach (var pair in _canvasFrames) if (!pair.Value.Seen) _removedCanvases.Add(pair.Key);
        for (int i = 0; i < _removedCanvases.Count; i++) _canvasFrames.Remove(_removedCanvases[i]);
        _removedCanvases.Clear();

        _frames.Sort(CompareFrames);
        for (int i = 0; i < _frames.Count; i++)
        {
            var frame = _frames[i];
            frame.Tree.Rebuild(frame.Canvas.UseSafeArea ? frame.Viewport.SafeArea : frame.Viewport.CanvasRect);
        }

        // Component removal/replacement or disabling during a press must not create a later click.
        if ((_pressedButton != null && (!ButtonAvailable(_pressedButton) || ResolveButton(_router.Captured) != _pressedButton))
            || (_router.Captured is { } captured && (!_byNode.ContainsKey(captured) || !captured.ActiveInHierarchy
                || !captured.HitTestVisible || !captured.BlocksPointer)))
            ResetInput();
        if (_router.Hovered is { } hovered && (!_byNode.ContainsKey(hovered) || !hovered.HitTestVisible || !hovered.BlocksPointer)) ResetInput();
        BuildDrawLists();
    }

    private static int CompareFrames(UiCanvasFrame a, UiCanvasFrame b)
    {
        int order = a.Canvas.SortOrder.CompareTo(b.Canvas.SortOrder);
        return order != 0 ? order : a.Canvas.Owner.Id.CompareTo(b.Canvas.Owner.Id);
    }

    private static bool AncestorsEnabled(GameObject go)
    {
        for (var parent = go.Parent; parent != null; parent = parent.Parent)
            if (parent.GetComponent<UiCanvas>() is { Enabled: false } || parent.GetComponent<UiRect>() is { Enabled: false }) return false;
        return true;
    }

    private void Visit(GameObject go, UiCanvasFrame frame, Entry? parent)
    {
        if (!ReferenceEquals(go.Scene, _scene) || !go.ActiveInHierarchy) return;
        if (!ReferenceEquals(go, frame.Canvas.Owner) && go.GetComponent<UiCanvas>() != null) return;
        var rect = go.GetComponent<UiRect>();
        if (rect != null)
        {
            if (!rect.Enabled) return;
            if (!_entries.TryGetValue(rect, out var entry))
            {
                entry = new Entry(rect);
                _entries.Add(rect, entry);
                _byNode.Add(entry.Node, entry);
            }
            entry.Seen = true;
            var node = entry.Node;
            node.Layout = rect.Layout;
            node.Active = true;
            node.ClipChildren = rect.ClipChildren;
            node.HitTestVisible = rect.RaycastTarget;
            node.BlocksPointer = rect.BlocksPointer;
            if (parent == null)
            {
                frame.Tree.AddRoot(node);
                frame.Tree.SetRootIndex(node, frame.RootCount++);
            }
            else
            {
                parent.Node.AddChild(node);
                parent.Node.SetChildIndex(node, parent.ChildCount++);
            }
            parent = entry;
        }
        for (int i = 0; i < go.Transform.Children.Count; i++) Visit(go.Transform.Children[i].Owner, frame, parent);
    }

    private void BuildDrawLists()
    {
        for (int i = 0; i < _frames.Count; i++)
        {
            var frame = _frames[i];
            frame.DrawList.Clear();
            for (int j = 0; j < frame.Tree.VisitOrder.Count; j++)
            {
                var node = frame.Tree.VisitOrder[j];
                var entry = _byNode[node];
                var image = entry.Rect.Owner.GetComponent<UiImage>();
                if (image == null || !image.Enabled || node.ComputedRect.Intersect(node.ComputedClipRect).IsEmpty) continue;
                var color = image.Color;
                var button = entry.Rect.Owner.GetComponent<UiButton>();
                if (button is { Enabled: true })
                {
                    var tint = !button.Interactable ? button.DisabledTint
                        : node.IsPressed ? button.PressedTint : node.IsHovered ? button.HoverTint : UiColor.White;
                    color = new UiColor((byte)(color.R * tint.R / 255), (byte)(color.G * tint.G / 255),
                        (byte)(color.B * tint.B / 255), (byte)(color.A * tint.A / 255));
                }
                frame.DrawList.AddFilledRect(node.ComputedRect, color, node.ComputedClipRect);
            }
        }
    }

    private UiButton? ResolveButton(UiNode? node)
        => node != null && _byNode.TryGetValue(node, out var entry) ? entry.Rect.Owner.GetComponent<UiButton>() : null;

    private bool ButtonAvailable(UiButton button)
        => button.Enabled && button.Interactable && button.Owner.ActiveInHierarchy
            && ReferenceEquals(button.Owner.Scene, _scene) && ReferenceEquals(button.Owner.GetComponent<UiButton>(), button);

    void IUiEventSink.PointerEntered(UiNode node) { }
    void IUiEventSink.PointerExited(UiNode node) { }
    void IUiEventSink.PointerDown(UiNode node)
    {
        var button = ResolveButton(node);
        _pressedButton = button != null && ButtonAvailable(button) ? button : null;
    }
    void IUiEventSink.PointerUp(UiNode node) { }
    void IUiEventSink.PointerCancelled(UiNode node) => _pressedButton = null;
    void IUiEventSink.Clicked(UiNode node)
    {
        var button = _pressedButton;
        _pressedButton = null;
        if (button != null && ReferenceEquals(ResolveButton(node), button) && ButtonAvailable(button)) button.RaiseClick();
    }

    /// <summary>Call on focus loss or before handing input to another viewport.</summary>
    public void ResetInput() { _pressedButton = null; _router.Reset(this); _consumesPointer = false; }

    public void Dispose()
    {
        if (_disposed) return;
        ResetInput();
        foreach (var entry in _entries.Values) entry.Node.Detach();
        _entries.Clear();
        _byNode.Clear();
        _canvasFrames.Clear();
        _frames.Clear();
        _disposed = true;
    }

    private void ThrowIfUnavailable()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_updating) throw new InvalidOperationException("Cannot prepare, render or update recursively from a UI callback.");
    }
}
