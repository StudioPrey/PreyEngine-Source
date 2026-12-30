using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MyEngine.Core.ECS;
using MyEngine.Core.Rendering;
using MyEngine.Core.Scripting;
using Xunit;

// Engine statics (Time, SceneManager, RenderContext) are process-wide, so tests must not run in parallel.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MyEngine.Tests;

/// <summary>Shared assertions and probe types for the engine test suite. Everything here is headless:
/// no GraphicsDevice, window or audio device is ever created.</summary>
internal static class TestSupport
{
    /// <summary>Default tolerance for float comparisons, in world units or radians.</summary>
    public const float Tolerance = 1e-3f;

    /// <summary>Asserts two vectors are within <paramref name="tolerance"/> of each other.</summary>
    public static void AssertNear(Vector2 expected, Vector2 actual, float tolerance = Tolerance) =>
        Assert.True(Vector2.Distance(expected, actual) <= tolerance, $"expected {expected} but was {actual}");

    /// <summary>Asserts two floats are within <paramref name="tolerance"/> of each other.</summary>
    public static void AssertNear(float expected, float actual, float tolerance = Tolerance) =>
        Assert.True(MathF.Abs(expected - actual) <= tolerance, $"expected {expected} but was {actual}");

    /// <summary>Installs the counting renderer once per process (RenderContext ignores later calls), so
    /// SpriteRenderer.Draw can run without a GraphicsDevice.</summary>
    public static CountingRenderer InstallRenderer()
    {
        RenderContext.Initialize(null!, CountingRenderer.Shared);
        return CountingRenderer.Shared;
    }
}

/// <summary>An <see cref="IRenderer2D"/> that only counts calls. Preallocated state, so it adds no
/// allocation of its own to a measured frame.</summary>
public sealed class CountingRenderer : IRenderer2D
{
    /// <summary>The single instance handed to RenderContext.</summary>
    public static readonly CountingRenderer Shared = new();

    /// <summary>Number of untextured rectangles drawn so far.</summary>
    public int RectCount { get; private set; }

    /// <summary>Number of BeginScene calls so far.</summary>
    public int SceneCount { get; private set; }

    /// <inheritdoc />
    public void BeginScene(Matrix viewMatrix, SamplerState? samplerState = null) => SceneCount++;

    /// <inheritdoc />
    public void DrawSprite(Texture2D texture, Vector2 position, Rectangle? sourceRect, Color color,
        float rotation, Vector2 origin, Vector2 scale, SpriteEffects effects, float layerDepth) { }

    /// <inheritdoc />
    public void DrawFilledRect(Vector2 position, Color color, float rotation, Vector2 origin, Vector2 size,
        SpriteEffects effects, float layerDepth) => RectCount++;

    /// <inheritdoc />
    public void EndScene() { }
}

/// <summary>Counts every lifecycle hook the engine calls on a component.</summary>
public sealed class LifecycleProbe : Component
{
    public int Attached { get; private set; }
    public int Detached { get; private set; }
    public int AddedToScene { get; private set; }
    public int RemovedFromScene { get; private set; }

    public override void OnAttach() => Attached++;
    public override void OnDetach() => Detached++;
    public override void OnAddedToScene() => AddedToScene++;
    public override void OnRemovedFromScene() => RemovedFromScene++;
}

/// <summary>Counts Update calls; used to prove a component did or did not run in a frame.</summary>
public sealed class CounterProbe : Component
{
    public int Updates { get; private set; }
    public override void Update(float deltaTime) => Updates++;
}

/// <summary>A script that records its lifecycle calls into <see cref="Log"/>, tagged with <see cref="Tag"/>.</summary>
public sealed class RecordingScript : Script
{
    public List<string>? Log { get; set; }
    public string Tag { get; set; } = "";

    protected override void Awake() => Log?.Add(Tag + ".Awake");
    protected override void Start() => Log?.Add(Tag + ".Start");
    protected override void OnUpdate(float deltaTime) => Log?.Add(Tag + ".Update");
}

/// <summary>A script that destroys its own GameObject on its first update.</summary>
public sealed class SelfDestructScript : Script
{
    protected override void OnUpdate(float deltaTime) => DestroySelf();
}

/// <summary>A script that adds a <see cref="CounterProbe"/> to its own GameObject on its first update.</summary>
public sealed class ComponentAdderScript : Script
{
    private bool _added;

    protected override void OnUpdate(float deltaTime)
    {
        if (_added) return;
        _added = true;
        AddComponent<CounterProbe>();
    }
}

/// <summary>A script with an allocation-free update, used as the steady-state workload for the hot-path test.</summary>
public sealed class SpinScript : Script
{
    public float Accumulated { get; private set; }
    protected override void OnUpdate(float deltaTime) => Accumulated += deltaTime;
}

/// <summary>Counts collision and trigger callbacks from the physics world.</summary>
public sealed class ContactProbe : Component
{
    public int CollisionEnters { get; private set; }
    public int TriggerEnters { get; private set; }

    public override void OnCollisionEnter2D(MyEngine.Core.Physics.Collision2D collision) => CollisionEnters++;
    public override void OnTriggerEnter2D(MyEngine.Core.Physics.Collider2D other) => TriggerEnters++;
}

/// <summary>Counts FixedUpdate calls without allocating.</summary>
public sealed class FixedCounterScript : Script
{
    public int FixedUpdates { get; private set; }
    public float LastStep { get; private set; }

    protected override void FixedUpdate(float fixedDeltaTime)
    {
        FixedUpdates++;
        LastStep = fixedDeltaTime;
    }
}

/// <summary>Records every lifecycle callback, including the enable and destroy ones.</summary>
public sealed class LifecycleScript : Script
{
    public List<string> Log { get; } = new();

    protected override void Awake() => Log.Add("Awake");
    protected override void OnEnable() => Log.Add("OnEnable");
    protected override void Start() => Log.Add("Start");
    protected override void OnDisable() => Log.Add("OnDisable");
    protected override void OnDestroy() => Log.Add("OnDestroy");
}

/// <summary>Throws from the callback named in <see cref="ThrowIn"/>.</summary>
public sealed class ThrowingScript : Script
{
    public string ThrowIn { get; set; } = "";
    public int Starts { get; private set; }

    private void MaybeThrow(string callback)
    {
        if (ThrowIn == callback) throw new InvalidOperationException("thrown from " + callback);
    }

    protected override void Awake() => MaybeThrow("Awake");
    protected override void Start() { Starts++; MaybeThrow("Start"); }
    protected override void OnEnable() => MaybeThrow("OnEnable");
    protected override void OnUpdate(float deltaTime) => MaybeThrow("OnUpdate");
    protected override void FixedUpdate(float fixedDeltaTime) => MaybeThrow("FixedUpdate");
    protected override void LateUpdate(float deltaTime) => MaybeThrow("LateUpdate");
    protected override void OnDestroy() => MaybeThrow("OnDestroy");
    public override void OnCollisionEnter2D(MyEngine.Core.Physics.Collision2D collision) => MaybeThrow("OnCollisionEnter2D");
}
