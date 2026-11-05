using MyEngine.Core.UI;

namespace MyEngine.Editor;

public readonly record struct UiSceneView(UiVec2 LayoutPixels, UiVec2 Origin, float Zoom)
{
    public static UiSceneView Screen(UiVec2 pixels) => new(pixels, UiVec2.Zero, 1);

    public static UiSceneView Scene(UiVec2 layoutPixels, UiVec2 targetPixels, UiVec2 cameraPosition, float zoom)
    {
        if (!float.IsFinite(zoom) || zoom <= 0) throw new ArgumentOutOfRangeException(nameof(zoom));
        return new(layoutPixels, targetPixels * 0.5f - (layoutPixels * 0.5f + cameraPosition) * zoom, zoom);
    }

    public UiVec2 ToTarget(UiVec2 point) => Origin + point * Zoom;
    public UiVec2 FromTarget(UiVec2 point) => (point - Origin) * (1f / Zoom);

    public UiViewport Project(in UiViewport viewport)
        => new(ToTarget(viewport.WindowOrigin), viewport.PixelSize * Zoom,
            viewport.ReferenceResolution, viewport.Scale * Zoom, viewport.SafeArea);
}

public sealed class UiSceneViewRenderer : IUiRenderer
{
    private readonly IUiRenderer _renderer;
    public UiSceneView View { get; set; }

    public UiSceneViewRenderer(IUiRenderer renderer) => _renderer = renderer;

    public void Render(in UiViewport viewport, ReadOnlySpan<UiDrawCommand> commands)
    {
        var projected = View.Project(viewport);
        _renderer.Render(projected, commands);
    }
}
