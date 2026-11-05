namespace MyEngine.Core.UI;

/// <summary>
/// Separate from world rendering. Commands must be drawn in submission order, with each clip rectangle
/// mapped through the supplied viewport. The host calls this outside its world SpriteBatch pass.
/// Implementations must restore graphics state and must not retain the reusable command span.
/// </summary>
public interface IUiRenderer
{
    void Render(in UiViewport viewport, ReadOnlySpan<UiDrawCommand> commands);
}
