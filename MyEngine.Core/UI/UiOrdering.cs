namespace MyEngine.Core.UI;

/// <summary>Shared ordering primitive. Both rendering and hit-testing consume this exact sequence.</summary>
public static class UiOrdering
{
    public static UiNode? HitTestTopmost(IReadOnlyList<UiNode> drawOrder, UiVec2 canvasPoint)
    {
        for (int i = drawOrder.Count - 1; i >= 0; i--)
        {
            var node = drawOrder[i];
            if (node.Tree != null && node.ActiveInHierarchy && node.HitTestVisible && node.BlocksPointer
                && node.ComputedRect.Contains(canvasPoint) && node.ComputedClipRect.Contains(canvasPoint))
                return node;
        }
        return null;
    }
}
