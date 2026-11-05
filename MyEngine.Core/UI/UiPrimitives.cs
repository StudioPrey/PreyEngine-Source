namespace MyEngine.Core.UI;

/// <summary>Small renderer-independent two-dimensional vector used by the UI core.</summary>
public readonly struct UiVec2 : IEquatable<UiVec2>
{
    public float X { get; }
    public float Y { get; }

    public UiVec2(float x, float y) { X = x; Y = y; }

    public static UiVec2 Zero => new(0f, 0f);
    public static UiVec2 One => new(1f, 1f);
    public static UiVec2 operator +(UiVec2 a, UiVec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static UiVec2 operator -(UiVec2 a, UiVec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static UiVec2 operator *(UiVec2 value, float scalar) => new(value.X * scalar, value.Y * scalar);
    public static UiVec2 Min(UiVec2 a, UiVec2 b) => new(MathF.Min(a.X, b.X), MathF.Min(a.Y, b.Y));
    public static UiVec2 Max(UiVec2 a, UiVec2 b) => new(MathF.Max(a.X, b.X), MathF.Max(a.Y, b.Y));

    public bool Equals(UiVec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
    public override bool Equals(object? obj) => obj is UiVec2 other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X}, {Y})";
}

/// <summary>Axis-aligned rectangle in UI canvas units.</summary>
public readonly struct UiRectF : IEquatable<UiRectF>
{
    public float X { get; }
    public float Y { get; }
    public float Width { get; }
    public float Height { get; }
    public float Right => X + Width;
    public float Bottom => Y + Height;

    public UiRectF(float x, float y, float width, float height)
    {
        X = x; Y = y; Width = width; Height = height;
    }

    public bool IsEmpty => Width <= 0f || Height <= 0f;
    public bool Contains(UiVec2 point) => !IsEmpty && point.X >= X && point.X < Right && point.Y >= Y && point.Y < Bottom;

    public UiRectF Intersect(UiRectF other)
    {
        float left = MathF.Max(X, other.X);
        float top = MathF.Max(Y, other.Y);
        float right = MathF.Min(Right, other.Right);
        float bottom = MathF.Min(Bottom, other.Bottom);
        return right <= left || bottom <= top ? new UiRectF(left, top, 0f, 0f) : new UiRectF(left, top, right - left, bottom - top);
    }

    public bool Equals(UiRectF other) => X.Equals(other.X) && Y.Equals(other.Y) && Width.Equals(other.Width) && Height.Equals(other.Height);
    public override bool Equals(object? obj) => obj is UiRectF other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);
    public override string ToString() => $"({X}, {Y}, {Width}, {Height})";
}

/// <summary>Renderer-independent RGBA color.</summary>
public readonly struct UiColor : IEquatable<UiColor>
{
    public byte R { get; }
    public byte G { get; }
    public byte B { get; }
    public byte A { get; }

    public UiColor(byte r, byte g, byte b, byte a = 255) { R = r; G = g; B = b; A = a; }
    public static UiColor White => new(255, 255, 255);
    public static UiColor Transparent => new(0, 0, 0, 0);
    public bool Equals(UiColor other) => R == other.R && G == other.G && B == other.B && A == other.A;
    public override bool Equals(object? obj) => obj is UiColor other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(R, G, B, A);
}

public enum UiScaleMode { ConstantPixel, ScaleWithScreen }
public enum UiPointerButton { Primary, Secondary, Tertiary }

/// <summary>All information required to convert window coordinates into reference-canvas coordinates.</summary>
public readonly struct UiViewport
{
    public UiVec2 WindowOrigin { get; }
    public UiVec2 PixelSize { get; }
    public UiVec2 ReferenceResolution { get; }
    public float Scale { get; }
    public UiRectF SafeArea { get; }
    public UiRectF CanvasRect => new(0, 0, PixelSize.X / Scale, PixelSize.Y / Scale);

    public UiViewport(UiVec2 windowOrigin, UiVec2 pixelSize, UiVec2 referenceResolution, float scale, UiRectF safeArea)
    {
        ValidateSize(pixelSize, nameof(pixelSize));
        ValidateSize(referenceResolution, nameof(referenceResolution));
        if (!float.IsFinite(windowOrigin.X) || !float.IsFinite(windowOrigin.Y))
            throw new ArgumentOutOfRangeException(nameof(windowOrigin));
        if (!float.IsFinite(scale) || scale <= 0 || !float.IsFinite(pixelSize.X / scale) || !float.IsFinite(pixelSize.Y / scale))
            throw new ArgumentOutOfRangeException(nameof(scale));
        if (!float.IsFinite(safeArea.X) || !float.IsFinite(safeArea.Y)
            || !float.IsFinite(safeArea.Width) || !float.IsFinite(safeArea.Height)
            || safeArea.Width < 0 || safeArea.Height < 0)
            throw new ArgumentOutOfRangeException(nameof(safeArea));
        WindowOrigin = windowOrigin;
        PixelSize = pixelSize;
        ReferenceResolution = referenceResolution;
        Scale = scale;
        SafeArea = safeArea.Intersect(new UiRectF(0, 0, pixelSize.X / scale, pixelSize.Y / scale));
    }

    public UiVec2 WindowToCanvas(UiVec2 windowPoint)
        => new((windowPoint.X - WindowOrigin.X) / Scale, (windowPoint.Y - WindowOrigin.Y) / Scale);

    public UiVec2 CanvasToWindow(UiVec2 canvasPoint)
        => WindowOrigin + canvasPoint * Scale;

    public static UiViewport Create(UiVec2 windowOrigin, UiVec2 pixelSize, UiVec2 referenceResolution,
        UiScaleMode scaleMode, float matchWidthOrHeight = 0.5f, UiRectF? safeArea = null)
    {
        ValidateSize(referenceResolution, nameof(referenceResolution));
        ValidateSize(pixelSize, nameof(pixelSize));
        if (!float.IsFinite(matchWidthOrHeight)) throw new ArgumentOutOfRangeException(nameof(matchWidthOrHeight));

        float scale = scaleMode switch
        {
            UiScaleMode.ConstantPixel => 1f,
            UiScaleMode.ScaleWithScreen =>
                MathF.Exp(
                    MathF.Log(pixelSize.X / referenceResolution.X) * (1f - Math.Clamp(matchWidthOrHeight, 0f, 1f)) +
                    MathF.Log(pixelSize.Y / referenceResolution.Y) * Math.Clamp(matchWidthOrHeight, 0f, 1f)),
            _ => throw new ArgumentOutOfRangeException(nameof(scaleMode)),
        };

        var defaultSafeArea = new UiRectF(0f, 0f, pixelSize.X / scale, pixelSize.Y / scale);
        return new UiViewport(windowOrigin, pixelSize, referenceResolution, scale, safeArea ?? defaultSafeArea);
    }

    private static void ValidateSize(UiVec2 size, string parameter)
    {
        if (!float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
            throw new ArgumentOutOfRangeException(parameter, "Size must be finite and positive.");
    }
}

/// <summary>Pointer sample already mapped into reference-canvas coordinates by the host.</summary>
public readonly struct UiPointer
{
    public UiVec2 Position { get; }
    public bool PrimaryDown { get; }
    public bool PrimaryPressed { get; }
    public bool PrimaryReleased { get; }

    public UiPointer(UiVec2 position, bool primaryDown, bool primaryPressed, bool primaryReleased)
    {
        Position = position;
        PrimaryDown = primaryDown;
        PrimaryPressed = primaryPressed;
        PrimaryReleased = primaryReleased;
    }
}
