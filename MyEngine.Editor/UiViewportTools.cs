using System.Numerics;
using ImGuiNET;
using MyEngine.Core.SceneSystem;
using MyEngine.Core.UI;
using MyEngine.Editor.Panels;
using MyEngine.Editor.UndoSystem;

namespace MyEngine.Editor;

public sealed class UiViewportTools
{
    private UiRect? _dragRect;
    private Scene? _dragScene;
    private UiLayoutSpec _startLayout;
    private UiVec2 _startMouse;
    private UiRectF _startBounds;
    private UiVec2 _startPixels;
    private UiVec2 _startSize;
    private float _startScale;
    private bool _resizing;
    private UiSceneView _startView;

    public void Cancel()
    {
        if (_dragRect != null && ReferenceEquals(_dragRect.Owner.Scene, _dragScene)
            && ReferenceEquals(_dragRect.Owner.GetComponent<UiRect>(), _dragRect))
            _dragRect.Layout = _startLayout;
        _dragRect = null;
        _dragScene = null;
    }

    public bool Update(EditorState state, UiSceneAdapter adapter, ViewportResult viewport, UiVec2 pixels, UiSceneView view, bool inputAvailable)
    {
        var bounds = new UiRectF(viewport.ImageScreenMin.X, viewport.ImageScreenMin.Y,
            viewport.ImageScreenMax.X - viewport.ImageScreenMin.X, viewport.ImageScreenMax.Y - viewport.ImageScreenMin.Y);
        if (state.IsPlaying || bounds.IsEmpty)
        {
            Cancel();
            return false;
        }
        if (!inputAvailable) Cancel();
        if (adapter.Frames.Count > 0)
        {
            var frameMin = ToScreen(view.ToTarget(UiVec2.Zero), bounds, pixels);
            var frameMax = ToScreen(view.ToTarget(view.LayoutPixels), bounds, pixels);
            var frameDrawList = viewport.DrawList;
            frameDrawList.PushClipRect(viewport.ImageScreenMin, viewport.ImageScreenMax, true);
            frameDrawList.AddRect(frameMin, frameMax, ImGui.ColorConvertFloat4ToU32(new Vector4(0.5f, 0.65f, 0.85f, 0.7f)));
            frameDrawList.PopClipRect();
        }
        var mouse = ImGui.GetMousePos();
        var targetPoint = view.FromTarget(UiPointerSession.MapToTarget(new(new(mouse.X, mouse.Y), false, false, false), bounds, pixels).Position);
        bool claimed = _dragRect != null;
        if (_dragRect != null)
        {
            if (!ReferenceEquals(state.ActiveScene, _dragScene) || state.Selected != _dragRect.Owner
                || !ReferenceEquals(_dragRect.Owner.Scene, _dragScene) || adapter.GetNode(_dragRect) == null
                || !_startBounds.Equals(bounds) || !_startPixels.Equals(pixels) || !_startView.Equals(view) || ImGui.IsKeyPressed(ImGuiKey.Escape))
            {
                Cancel();
                return true;
            }
            if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
            {
                if (!_startLayout.Equals(_dragRect.Layout))
                    state.Undo.Push(new PropertyChangeCommand<UiLayoutSpec>(_resizing ? "Resize UI" : "Move UI",
                        UiAuthoring.Setter<UiRect, UiLayoutSpec>(_dragRect, (current, value) => current.Layout = value), _startLayout, _dragRect.Layout));
                _dragRect = null;
                _dragScene = null;
            }
            else
            {
                var delta = (targetPoint - _startMouse) * (1f / _startScale);
                if (_resizing) delta = UiVec2.Max(delta, new(1 - _startSize.X, 1 - _startSize.Y));
                _dragRect.Layout = new(_startLayout.AnchorMin, _startLayout.AnchorMax, _startLayout.Pivot,
                    _resizing ? _startLayout.OffsetMin : _startLayout.OffsetMin + delta, _startLayout.OffsetMax + delta);
                adapter.Prepare(UiVec2.Zero, view.LayoutPixels);
            }
        }

        var selected = state.Selected?.GetComponent<UiRect>();
        var node = selected == null ? null : adapter.GetNode(selected);
        var frame = node == null ? null : FindFrame(adapter, node);
        bool handleHit = false;
        if (node != null && frame != null && state.Gizmo == GizmoMode.Scale)
        {
            var corner = ToScreen(view.ToTarget(frame.Viewport.CanvasToWindow(new(node.ComputedRect.Right, node.ComputedRect.Bottom))), bounds, pixels);
            handleHit = Vector2.DistanceSquared(mouse, corner) <= 64
                && node.ComputedClipRect.Contains(new(node.ComputedRect.Right - 0.01f, node.ComputedRect.Bottom - 0.01f));
        }

        if (inputAvailable && !claimed && viewport.IsHovered && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
        {
            var hit = handleHit ? selected : adapter.HitTest(targetPoint, includeNonRaycastTargets: true);
            if (hit != null)
            {
                claimed = true;
                state.SelectGameObject(hit.Owner);
                selected = hit;
                node = adapter.GetNode(hit);
                frame = node == null ? null : FindFrame(adapter, node);
                if (node != null && frame != null && (state.Gizmo == GizmoMode.Move || handleHit))
                {
                    _dragRect = hit;
                    _dragScene = state.ActiveScene;
                    _startLayout = hit.Layout;
                    _startMouse = targetPoint;
                    _startScale = frame.Viewport.Scale;
                    _startSize = new(node.ComputedRect.Width, node.ComputedRect.Height);
                    _startBounds = bounds;
                    _startPixels = pixels;
                    _startView = view;
                    _resizing = handleHit;
                }
            }
        }

        if (selected != null && node != null && frame != null)
        {
            var clipped = node.ComputedRect.Intersect(node.ComputedClipRect);
            if (!clipped.IsEmpty)
            {
                var minimum = ToScreen(view.ToTarget(frame.Viewport.CanvasToWindow(new(clipped.X, clipped.Y))), bounds, pixels);
                var maximum = ToScreen(view.ToTarget(frame.Viewport.CanvasToWindow(new(clipped.Right, clipped.Bottom))), bounds, pixels);
                uint color = ImGui.ColorConvertFloat4ToU32(new Vector4(1, 0.72f, 0.22f, 1));
                var drawList = viewport.DrawList;
                drawList.PushClipRect(viewport.ImageScreenMin, viewport.ImageScreenMax, true);
                drawList.AddRect(minimum, maximum, color, 0, ImDrawFlags.None, 2);
                if (state.Gizmo == GizmoMode.Scale && clipped.Right == node.ComputedRect.Right && clipped.Bottom == node.ComputedRect.Bottom)
                    drawList.AddRectFilled(maximum - new Vector2(5), maximum + new Vector2(5), color);
                drawList.PopClipRect();
            }
        }
        return claimed;
    }

    private static UiCanvasFrame? FindFrame(UiSceneAdapter adapter, UiNode node)
    {
        foreach (var frame in adapter.Frames)
            if (frame.Tree.VisitOrder.Contains(node)) return frame;
        return null;
    }

    private static Vector2 ToScreen(UiVec2 point, UiRectF bounds, UiVec2 pixels)
        => new(bounds.X + point.X * bounds.Width / pixels.X, bounds.Y + point.Y * bounds.Height / pixels.Y);
}
