namespace MyEngine.Core.UI;

/// <summary>Host input ownership across focus changes and complete press/hold/release gestures.
/// Reset on scene replacement or entering/leaving Play. Input is rearmed after a neutral sample.</summary>
public sealed class UiPointerSession
{
    private bool _waitForRelease = true;
    private bool _uiGesture;
    private bool _gameGesture;

    public void Reset() { _waitForRelease = true; _uiGesture = false; _gameGesture = false; }

    /// <summary>Pointer coordinates and origin must refer to the same pixel space. allowNewPress gates
    /// clicks beginning outside an editor viewport; an existing capture can still release outside.</summary>
    public bool Update(UiSceneAdapter adapter, UiVec2 origin, UiVec2 pixels, UiPointer pointer,
        bool focused, bool allowNewPress = true)
    {
        if (!focused)
        {
            adapter.ResetInput();
            Reset();
            return true;
        }
        if (_waitForRelease)
        {
            adapter.ResetInput();
            if (!pointer.PrimaryDown && !pointer.PrimaryPressed && !pointer.PrimaryReleased) _waitForRelease = false;
            else return true;
        }
        if (pointer.PrimaryPressed && !allowNewPress)
        {
            adapter.ResetInput();
            Reset();
            return true;
        }
        // Gameplay owns gestures that began outside UI, including their release over a UI element.
        // UI receives hover updates but cannot capture/click halfway through that gesture.
        if (_gameGesture)
        {
            adapter.Update(origin, pixels, new UiPointer(pointer.Position, false, false, false));
            if (pointer.PrimaryReleased || !pointer.PrimaryDown) _gameGesture = false;
            return false;
        }
        adapter.Update(origin, pixels, pointer);
        if (pointer.PrimaryPressed)
        {
            _uiGesture = adapter.ConsumesPointer;
            _gameGesture = !_uiGesture;
        }
        bool consumed = _uiGesture || adapter.ConsumesPointer;
        if (pointer.PrimaryReleased || (!pointer.PrimaryDown && !pointer.PrimaryPressed)) _uiGesture = false;
        return consumed;
    }

    /// <summary>Maps window coordinates into render-target pixels, including image scaling/letterboxing.</summary>
    public static UiPointer MapToTarget(UiPointer windowPointer, UiRectF imageBounds, UiVec2 targetPixels)
    {
        if (imageBounds.IsEmpty) throw new ArgumentOutOfRangeException(nameof(imageBounds));
        var p = windowPointer.Position;
        return new UiPointer(new UiVec2((p.X - imageBounds.X) * targetPixels.X / imageBounds.Width,
            (p.Y - imageBounds.Y) * targetPixels.Y / imageBounds.Height),
            windowPointer.PrimaryDown, windowPointer.PrimaryPressed, windowPointer.PrimaryReleased);
    }
}
