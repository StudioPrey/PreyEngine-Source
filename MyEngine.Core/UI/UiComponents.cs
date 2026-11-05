using MyEngine.Core.ECS;

namespace MyEngine.Core.UI;

/// <summary>Screen-space canvas. A host supplies its window origin and pixel size to UiSceneAdapter.</summary>
public sealed class UiCanvas : Component
{
    public int SortOrder { get; set; }
    public UiVec2 ReferenceResolution { get; set; } = new(1920, 1080);
    public UiScaleMode ScaleMode { get; set; } = UiScaleMode.ScaleWithScreen;
    public float MatchWidthOrHeight { get; set; } = 0.5f;
    public bool UseSafeArea { get; set; }
}

/// <summary>UI layout data; never writes to the GameObject's Transform.</summary>
public sealed class UiRect : Component
{
    public UiLayoutSpec Layout { get; set; } = UiLayoutSpec.StretchAll;
    public bool ClipChildren { get; set; }
    /// <summary>False allows this rectangle to be used purely for layout.</summary>
    public bool RaycastTarget { get; set; } = true;
    public bool BlocksPointer { get; set; } = true;
}

/// <summary>Solid UI graphic. Texture and asset binding will be added through the asset adapter.</summary>
public sealed class UiImage : Component
{
    public UiColor Color { get; set; } = UiColor.White;
}

/// <summary>Primary-pointer button behavior. Place UiRect and optionally UiImage on the same object.</summary>
public sealed class UiButton : Component
{
    public bool Interactable { get; set; } = true;
    public UiColor HoverTint { get; set; } = new(230, 230, 230);
    public UiColor PressedTint { get; set; } = new(180, 180, 180);
    public UiColor DisabledTint { get; set; } = new(128, 128, 128);
    public event Action? Clicked;
    internal void RaiseClick() => Clicked?.Invoke();
}
