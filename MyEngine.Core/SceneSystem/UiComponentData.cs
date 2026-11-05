using MyEngine.Core.ECS;
using MyEngine.Core.UI;

namespace MyEngine.Core.SceneSystem;

// DTOs contain authored data only. Computed geometry, hover/capture, event delegates and renderer
// resources never enter Scene/Prefab/undo snapshots. Legacy uppercase UI discriminators stay inert.
public abstract class UiComponentData : ComponentData
{
    public bool Enabled { get; set; } = true;
}

public sealed class UiCanvasData : UiComponentData
{
    public int SortOrder { get; set; }
    public float ReferenceWidth { get; set; } = 1920;
    public float ReferenceHeight { get; set; } = 1080;
    public UiScaleMode ScaleMode { get; set; } = UiScaleMode.ScaleWithScreen;
    public float MatchWidthOrHeight { get; set; } = 0.5f;
    public bool UseSafeArea { get; set; }
}

public sealed class UiRectData : UiComponentData
{
    public float AnchorMinX { get; set; }
    public float AnchorMinY { get; set; }
    public float AnchorMaxX { get; set; } = 1;
    public float AnchorMaxY { get; set; } = 1;
    public float PivotX { get; set; } = 0.5f;
    public float PivotY { get; set; } = 0.5f;
    public float OffsetMinX { get; set; }
    public float OffsetMinY { get; set; }
    public float OffsetMaxX { get; set; }
    public float OffsetMaxY { get; set; }
    public bool ClipChildren { get; set; }
    public bool RaycastTarget { get; set; } = true;
    public bool BlocksPointer { get; set; } = true;
}

public sealed class UiColorData
{
    public byte R { get; set; } = 255;
    public byte G { get; set; } = 255;
    public byte B { get; set; } = 255;
    public byte A { get; set; } = 255;
    public UiColorData() { }
    public UiColorData(UiColor color) { R = color.R; G = color.G; B = color.B; A = color.A; }
    internal UiColor ToColor() => new(R, G, B, A);
}

public sealed class UiImageData : UiComponentData
{
    public UiColorData Color { get; set; } = new();
}

public sealed class UiButtonData : UiComponentData
{
    public bool Interactable { get; set; } = true;
    public UiColorData HoverTint { get; set; } = new(new UiColor(230, 230, 230));
    public UiColorData PressedTint { get; set; } = new(new UiColor(180, 180, 180));
    public UiColorData DisabledTint { get; set; } = new(new UiColor(128, 128, 128));
}

internal static class UiComponentSerialization
{
    internal static UiComponentData Capture(Component component)
    {
        UiComponentData result = component switch
        {
            UiCanvas canvas => new UiCanvasData
            {
                SortOrder = canvas.SortOrder, ReferenceWidth = canvas.ReferenceResolution.X,
                ReferenceHeight = canvas.ReferenceResolution.Y, ScaleMode = canvas.ScaleMode,
                MatchWidthOrHeight = canvas.MatchWidthOrHeight, UseSafeArea = canvas.UseSafeArea,
            },
            UiRect rect => new UiRectData
            {
                AnchorMinX = rect.Layout.AnchorMin.X, AnchorMinY = rect.Layout.AnchorMin.Y,
                AnchorMaxX = rect.Layout.AnchorMax.X, AnchorMaxY = rect.Layout.AnchorMax.Y,
                PivotX = rect.Layout.Pivot.X, PivotY = rect.Layout.Pivot.Y,
                OffsetMinX = rect.Layout.OffsetMin.X, OffsetMinY = rect.Layout.OffsetMin.Y,
                OffsetMaxX = rect.Layout.OffsetMax.X, OffsetMaxY = rect.Layout.OffsetMax.Y,
                ClipChildren = rect.ClipChildren, RaycastTarget = rect.RaycastTarget, BlocksPointer = rect.BlocksPointer,
            },
            UiImage image => new UiImageData { Color = new(image.Color) },
            UiButton button => new UiButtonData
            {
                Interactable = button.Interactable, HoverTint = new(button.HoverTint),
                PressedTint = new(button.PressedTint), DisabledTint = new(button.DisabledTint),
            },
            _ => throw new ArgumentException("Unsupported UI component.", nameof(component)),
        };
        result.Enabled = component.Enabled;
        return result;
    }

    internal static void Apply(GameObject go, UiComponentData data)
    {
        Component component;
        switch (data)
        {
            case UiCanvasData canvasData:
                var canvas = go.AddComponent<UiCanvas>();
                canvas.SortOrder = canvasData.SortOrder;
                canvas.ReferenceResolution = new(canvasData.ReferenceWidth, canvasData.ReferenceHeight);
                canvas.ScaleMode = canvasData.ScaleMode;
                canvas.MatchWidthOrHeight = canvasData.MatchWidthOrHeight;
                canvas.UseSafeArea = canvasData.UseSafeArea;
                component = canvas;
                break;
            case UiRectData rectData:
                var rect = go.AddComponent<UiRect>();
                rect.Layout = new(new(rectData.AnchorMinX, rectData.AnchorMinY), new(rectData.AnchorMaxX, rectData.AnchorMaxY),
                    new(rectData.PivotX, rectData.PivotY), new(rectData.OffsetMinX, rectData.OffsetMinY), new(rectData.OffsetMaxX, rectData.OffsetMaxY));
                rect.ClipChildren = rectData.ClipChildren;
                rect.RaycastTarget = rectData.RaycastTarget;
                rect.BlocksPointer = rectData.BlocksPointer;
                component = rect;
                break;
            case UiImageData imageData:
                var image = go.AddComponent<UiImage>();
                image.Color = imageData.Color.ToColor();
                component = image;
                break;
            case UiButtonData buttonData:
                var button = go.AddComponent<UiButton>();
                button.Interactable = buttonData.Interactable;
                button.HoverTint = buttonData.HoverTint.ToColor();
                button.PressedTint = buttonData.PressedTint.ToColor();
                button.DisabledTint = buttonData.DisabledTint.ToColor();
                component = button;
                break;
            default: throw new ArgumentException("Unsupported UI data.", nameof(data));
        }
        component.Enabled = data.Enabled;
    }

    internal static int? CaptureSiblingIndex(GameObject go)
    {
        var parent = go.Parent;
        if (parent == null) return null;
        bool uiHierarchy = false;
        for (var ancestor = parent; ancestor != null; ancestor = ancestor.Parent)
        {
            if (ancestor.GetComponent<UiCanvas>() == null && ancestor.GetComponent<UiRect>() == null) continue;
            uiHierarchy = true;
            break;
        }
        if (!uiHierarchy) return null;
        for (int i = 0; i < parent.Transform.Children.Count; i++)
            if (ReferenceEquals(parent.Transform.Children[i], go.Transform)) return i;
        return null;
    }

    internal static void RestoreSiblingOrder(IReadOnlyList<GameObjectData> objects, Dictionary<Guid, GameObject> lookup)
    {
        // Work only on parents with an explicit order; old scenes retain their existing parenting path.
        var parents = new HashSet<Guid>();
        for (int i = 0; i < objects.Count; i++)
            if (objects[i] is { ParentId: { } parentId, SiblingIndex: not null }) parents.Add(parentId);
        if (parents.Count == 0) return;
        var children = new List<(GameObjectData Data, int FileIndex)>();
        foreach (var parentId in parents)
        {
            if (!lookup.TryGetValue(parentId, out var parent)) continue;
            children.Clear();
            for (int i = 0; i < objects.Count; i++)
                if (objects[i].ParentId == parentId && ReferenceEquals(lookup[objects[i].Id].Parent, parent)) children.Add((objects[i], i));
            children.Sort(static (a, b) =>
            {
                int order = (a.Data.SiblingIndex ?? int.MaxValue).CompareTo(b.Data.SiblingIndex ?? int.MaxValue);
                return order != 0 ? order : a.FileIndex.CompareTo(b.FileIndex);
            });
            // Reattaching to the same parent appends the child, preserving local Transform values.
            foreach (var child in children) lookup[child.Data.Id].SetParent(parent, keepWorldPosition: false);
        }
    }
}
