using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MyEngine.Core.UI;

namespace MyEngine.UI.MonoGame;

/// <summary>Ordered overlay pass. Owns its batch/resources; never changes the render target or viewport.
/// Call between host passes. Restores blend/depth/rasterizer/scissor/texture/sampler state it uses;
/// subsequent custom geometry passes must bind their own shader and vertex/index buffers.</summary>
public sealed class MonoGameUiRenderer : IUiRenderer, IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly Texture2D _pixel;
    private readonly RasterizerState _rasterizer = new() { CullMode = CullMode.None, ScissorTestEnable = true };
    private bool _disposed;

    public MonoGameUiRenderer(GraphicsDevice device)
    {
        _device = device;
        _batch = new SpriteBatch(device);
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData(new[] { Color.White });
    }

    public void Render(in UiViewport viewport, ReadOnlySpan<UiDrawCommand> commands)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (commands.IsEmpty) return;
        var oldBlend = _device.BlendState;
        var oldDepth = _device.DepthStencilState;
        var oldRasterizer = _device.RasterizerState;
        var oldScissor = _device.ScissorRectangle;
        var oldSampler = _device.SamplerStates[0];
        var oldTexture = _device.Textures[0];
        var deviceViewport = _device.Viewport;
        var targetBounds = new UiRectF(deviceViewport.X, deviceViewport.Y, deviceViewport.Width, deviceViewport.Height);
        bool begun = false;
        Rectangle currentClip = default;
        try
        {
            foreach (ref readonly var command in commands)
            {
                if (command.Kind != UiDrawCommandKind.FilledRect)
                    throw new NotSupportedException($"Unsupported UI draw command: {command.Kind}");
                if (command.Color.A == 0 || command.Rect.IsEmpty) continue;
                var clip = command.HasClipRect ? command.ClipRect.Intersect(viewport.CanvasRect) : viewport.CanvasRect;
                var clipOrigin = viewport.CanvasToWindow(new UiVec2(clip.X, clip.Y));
                var pixels = new UiRectF(clipOrigin.X, clipOrigin.Y, clip.Width * viewport.Scale, clip.Height * viewport.Scale).Intersect(targetBounds);
                if (pixels.IsEmpty) continue;
                int left = (int)MathF.Floor(pixels.X), top = (int)MathF.Floor(pixels.Y);
                var scissor = new Rectangle(left, top, (int)MathF.Ceiling(pixels.Right) - left, (int)MathF.Ceiling(pixels.Bottom) - top);
                if (!begun || !scissor.Equals(currentClip))
                {
                    // Flush before changing scissor: deferred sprites otherwise all use the final clip.
                    if (begun) { begun = false; _batch.End(); }
                    _device.ScissorRectangle = scissor;
                    _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                        DepthStencilState.None, _rasterizer);
                    begun = true;
                    currentClip = scissor;
                }
                var p = viewport.CanvasToWindow(new UiVec2(command.Rect.X, command.Rect.Y));
                var c = command.Color;
                var color = new Color((c.R * c.A + 127) / 255, (c.G * c.A + 127) / 255, (c.B * c.A + 127) / 255, c.A);
                _batch.Draw(_pixel, new Vector2(p.X - deviceViewport.X, p.Y - deviceViewport.Y), null, color,
                    0, Vector2.Zero, new Vector2(command.Rect.Width * viewport.Scale, command.Rect.Height * viewport.Scale), SpriteEffects.None, 0);
            }
        }
        finally
        {
            try { if (begun) _batch.End(); }
            finally
            {
                _device.BlendState = oldBlend;
                _device.DepthStencilState = oldDepth;
                _device.RasterizerState = oldRasterizer;
                _device.ScissorRectangle = oldScissor;
                _device.SamplerStates[0] = oldSampler;
                _device.Textures[0] = oldTexture;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _batch.Dispose();
        _pixel.Dispose();
        _rasterizer.Dispose();
        _disposed = true;
    }
}
