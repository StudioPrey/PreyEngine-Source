namespace MyEngine.Core.UI;

/// <summary>Serializable layout inputs. Computed rectangles are kept separately on UiNode.</summary>
public readonly struct UiLayoutSpec : IEquatable<UiLayoutSpec>
{
    public UiVec2 AnchorMin { get; }
    public UiVec2 AnchorMax { get; }
    /// <summary>Reference point for authoring position/size changes. OffsetMin/Max already define the edges;
    /// changing pivot alone does not move those edges.</summary>
    public UiVec2 Pivot { get; }
    public UiVec2 OffsetMin { get; }
    public UiVec2 OffsetMax { get; }

    public UiLayoutSpec(UiVec2 anchorMin, UiVec2 anchorMax, UiVec2 pivot, UiVec2 offsetMin, UiVec2 offsetMax)
    {
        AnchorMin = anchorMin; AnchorMax = anchorMax; Pivot = pivot; OffsetMin = offsetMin; OffsetMax = offsetMax;
    }

    public static UiLayoutSpec StretchAll => new(UiVec2.Zero, UiVec2.One, new UiVec2(0.5f, 0.5f), UiVec2.Zero, UiVec2.Zero);
    public bool Equals(UiLayoutSpec other) => AnchorMin.Equals(other.AnchorMin) && AnchorMax.Equals(other.AnchorMax)
        && Pivot.Equals(other.Pivot) && OffsetMin.Equals(other.OffsetMin) && OffsetMax.Equals(other.OffsetMax);
    public override bool Equals(object? obj) => obj is UiLayoutSpec other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(AnchorMin, AnchorMax, Pivot, OffsetMin, OffsetMax);
}

/// <summary>Pure anchor/edge-offset calculation. It has no engine or renderer dependencies.</summary>
public static class LayoutMath
{
    public static UiRectF Compute(UiRectF parent, UiLayoutSpec spec)
    {
        var anchorMin = new UiVec2(parent.X + parent.Width * spec.AnchorMin.X, parent.Y + parent.Height * spec.AnchorMin.Y);
        var anchorMax = new UiVec2(parent.X + parent.Width * spec.AnchorMax.X, parent.Y + parent.Height * spec.AnchorMax.Y);
        float left = anchorMin.X + spec.OffsetMin.X;
        float top = anchorMin.Y + spec.OffsetMin.Y;
        float right = anchorMax.X + spec.OffsetMax.X;
        float bottom = anchorMax.Y + spec.OffsetMax.Y;
        return new UiRectF(left, top, right - left, bottom - top);
    }
}
