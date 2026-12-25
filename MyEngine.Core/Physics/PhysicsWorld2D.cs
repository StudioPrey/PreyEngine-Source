using System.Buffers;
using Microsoft.Xna.Framework;
using MyEngine.Core.ECS;
using MyEngine.Core.Scripting;

namespace MyEngine.Core.Physics;

/// <summary>
/// One Scene's physics simulation — gravity, every registered Rigidbody2D/Collider2D, and the fixed-
/// timestep loop that steps them. Every Scene owns exactly one of these (see Scene.Physics), the same way
/// Godot gives each World2D its own physics space.
///
/// This class never simulates anything itself — it forwards to whichever <see cref="IPhysicsBackend2D"/>
/// it was built with (the built-in <see cref="ManagedPhysicsBackend2D"/> by default) and translates that
/// backend's raw events into the OnCollisionEnter2D/OnTriggerEnter2D/etc. callbacks components see. Coordinates
/// use this engine's screen-space convention: +Y points down, matching Godot 2D (and unlike Unity 2D/3D,
/// where +Y is up) — the default gravity below falls "down the screen".
/// </summary>
public sealed class PhysicsWorld2D
{
    /// <summary>Simulation steps happen at this fixed rate regardless of frame rate, same as Godot's
    /// default physics tick rate.</summary>
    public const float FixedTimestep = 1f / 60f;

    /// <summary>Caps how many fixed steps run in a single frame — protects against a "spiral of death"
    /// where a slow frame produces more physics work, which makes the next frame slower still. Time beyond
    /// this many steps' worth is simply dropped rather than simulated in a burst.</summary>
    private const int MaxStepsPerFrame = 4;

    private readonly IPhysicsBackend2D _backend;
    private float _accumulator;
    private readonly List<Rigidbody2D> _bodies = new();

    /// <summary>Called once before every fixed step, with <see cref="FixedTimestep"/>. The owning Scene uses it
    /// to run scripts' OnFixedUpdate.</summary>
    internal Action<float>? BeforeFixedStep;

    /// <summary>How far, from 0 to 1, the current frame is between the last two fixed steps.</summary>
    public float InterpolationAlpha => Math.Clamp(_accumulator / FixedTimestep, 0f, 1f);

    /// <summary>World gravity, applied every step to every Dynamic body (scaled by that body's own
    /// GravityScale). Defaults to a modest downward pull matching Godot 2D's own default.</summary>
    public Vector2 Gravity { get; set; } = new(0f, 980f);

    public PhysicsWorld2D() : this(new ManagedPhysicsBackend2D()) { }

    /// <summary>Accepts a custom backend — this is the extension point for swapping in a native physics
    /// engine (Bullet, PhysX, ...) later without changing anything else in Core or the Editor.</summary>
    public PhysicsWorld2D(IPhysicsBackend2D backend) => _backend = backend;

    internal void RegisterBody(Rigidbody2D body)
    {
        body.HasPose = false;
        body.PreviousPosition = body.Transform.Position;
        body.PreviousRotation = body.Transform.Rotation;
        _bodies.Add(body);
        _backend.RegisterBody(body);
    }

    internal void UnregisterBody(Rigidbody2D body)
    {
        _bodies.Remove(body);
        _backend.UnregisterBody(body);
    }

    internal void RegisterCollider(Collider2D collider) => _backend.RegisterCollider(collider);
    internal void UnregisterCollider(Collider2D collider) => _backend.UnregisterCollider(collider);

    /// <summary>Dispatches any events already sitting in the queue (e.g. an Exit event UnregisterCollider
    /// added after this frame's Step already ran and returned) without running any further fixed-timestep
    /// simulation — unlike Step, this never advances _accumulator or calls _backend.Step. Call this before
    /// discarding a Scene/PhysicsWorld2D outright (see Scene.Teardown), so a Collider2D/Rigidbody2D that
    /// was destroyed mid-contact still gets its OnCollisionExit2D/OnTriggerExit2D delivered instead of the
    /// event silently disappearing along with the rest of the torn-down scene. Safe to call at any time,
    /// any number of times — ConsumeEvents already no-ops when nothing is pending, which is the common
    /// case (a normal Step already drains the queue every time one runs).</summary>
    public void FlushPendingEvents() => DispatchEvents();

    /// <summary>Advances the simulation by <paramref name="frameDeltaTime"/> seconds' worth of frame time,
    /// internally broken into zero or more FixedTimestep-sized steps via an accumulator — the standard
    /// "decouple physics from frame rate" pattern both Unity's FixedUpdate and Godot's _physics_process
    /// are built on. Called once per frame from Scene.Update, before any component's regular Update.</summary>
    public void Step(float frameDeltaTime)
    {
        _accumulator += frameDeltaTime;
        int steps = 0;

        while (_accumulator >= FixedTimestep && steps < MaxStepsPerFrame)
        {
            // Captured before OnFixedUpdate, so a body moved from there is interpolated too.
            CapturePreviousPoses();
            BeforeFixedStep?.Invoke(FixedTimestep);
            _backend.Step(FixedTimestep, Gravity);
            CaptureSimulatedPoses();
            DispatchEvents();
            _accumulator -= FixedTimestep;
            steps++;
        }

        if (steps == MaxStepsPerFrame)
            _accumulator = 0f; // dragged too far behind — drop the remainder instead of ever catching up in one burst
    }

    private void DispatchEvents()
    {
        int count = _backend.PendingEventCount;
        if (count == 0) return;

        // A rented copy: a handler may destroy objects, which queues new events and can flush them re-entrantly.
        var events = ArrayPool<PhysicsEvent2D>.Shared.Rent(count);
        try
        {
            count = _backend.DrainEvents(events);
            for (int i = 0; i < count; i++)
                Dispatch(events[i]);
        }
        finally
        {
            ArrayPool<PhysicsEvent2D>.Shared.Return(events, clearArray: true);
        }
    }

    private static void Dispatch(in PhysicsEvent2D evt)
    {
        switch (evt.Kind)
        {
            case PhysicsEventKind.CollisionEnter:
                DispatchCollision(evt, "OnCollisionEnter2D", static (c, collision) => c.OnCollisionEnter2D(collision));
                break;
            case PhysicsEventKind.CollisionStay:
                DispatchCollision(evt, "OnCollisionStay2D", static (c, collision) => c.OnCollisionStay2D(collision));
                break;
            case PhysicsEventKind.CollisionExit:
                DispatchCollision(evt, "OnCollisionExit2D", static (c, collision) => c.OnCollisionExit2D(collision));
                break;
            case PhysicsEventKind.TriggerEnter:
                DispatchTrigger(evt, "OnTriggerEnter2D", static (c, other) => c.OnTriggerEnter2D(other));
                break;
            case PhysicsEventKind.TriggerStay:
                DispatchTrigger(evt, "OnTriggerStay2D", static (c, other) => c.OnTriggerStay2D(other));
                break;
            case PhysicsEventKind.TriggerExit:
                DispatchTrigger(evt, "OnTriggerExit2D", static (c, other) => c.OnTriggerExit2D(other));
                break;
        }
    }

    private static void DispatchCollision(in PhysicsEvent2D evt, string callback, Action<Component, Collision2D> invoke)
    {
        var fromA = new Collision2D(evt.ColliderB, evt.Normal, evt.ContactPoint, evt.RelativeVelocity);
        NotifyAllComponents(evt.ColliderA.Owner, fromA, callback, invoke);

        var fromB = new Collision2D(evt.ColliderA, -evt.Normal, evt.ContactPoint, -evt.RelativeVelocity);
        NotifyAllComponents(evt.ColliderB.Owner, fromB, callback, invoke);
    }

    private static void DispatchTrigger(in PhysicsEvent2D evt, string callback, Action<Component, Collider2D> invoke)
    {
        NotifyAllComponents(evt.ColliderA.Owner, evt.ColliderB, callback, invoke);
        NotifyAllComponents(evt.ColliderB.Owner, evt.ColliderA, callback, invoke);
    }

    private static void NotifyAllComponents<TPayload>(GameObject owner, TPayload payload, string callback, Action<Component, TPayload> invoke)
    {
        // Matches Unity's behavior of delivering collision messages to every component on the GameObject,
        // not just a single designated "physics listener" — a Script, an audio-on-impact component, etc.
        // can all react independently. Iterated over a snapshot, so a handler adding/removing components
        // mid-callback (e.g. AddComponent, DestroySelf) can't invalidate this enumeration. The copy is rented from a pool instead of allocated: with a pile of touching bodies this runs twice per
        // touching pair per physics step (CollisionStay), and one throwaway array each time was most of what
        // was left of the step's garbage.
        var components = owner.Components;
        int count = components.Count;
        var snapshot = ArrayPool<Component>.Shared.Rent(count);
        try
        {
            for (int i = 0; i < count; i++) snapshot[i] = components[i];
            for (int i = 0; i < count; i++)
            {
                var component = snapshot[i];
                if (!component.Enabled) continue;
                try
                {
                    invoke(component, payload);
                }
                catch (Exception exception) when (component is Script)
                {
                    ((Script)component).Fault(callback, exception);
                }
            }
        }
        finally
        {
            Array.Clear(snapshot, 0, count);
            ArrayPool<Component>.Shared.Return(snapshot);
        }
    }

    // ---------------------------------------------------------------- render interpolation

    /// <summary>The pose to draw <paramref name="body"/> at this frame, blended between the last two fixed steps.
    /// False when it should be drawn where it is: not interpolating, never stepped, or moved by hand since the
    /// last step (a teleport must not be smeared across frames).</summary>
    public bool TryGetRenderPose(Rigidbody2D body, out Vector2 position, out float rotation)
    {
        position = default;
        rotation = 0f;
        if (!body.Interpolate || !body.HasPose) return false;
        if (body.Transform.Position != body.SimulatedPosition || body.Transform.Rotation != body.SimulatedRotation)
            return false;

        float alpha = InterpolationAlpha;
        position = Vector2.Lerp(body.PreviousPosition, body.SimulatedPosition, alpha);
        rotation = body.PreviousRotation + (body.SimulatedRotation - body.PreviousRotation) * alpha;
        return true;
    }

    /// <summary>Temporarily moves interpolating bodies to their render pose. Always pair with
    /// <see cref="RestoreSimulationPoses"/> in a finally block.</summary>
    internal void ApplyRenderPoses()
    {
        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            if (body.PoseApplied || !TryGetRenderPose(body, out var position, out var rotation)) continue;

            body.SavedLocalPosition = body.Transform.LocalPosition;
            body.SavedLocalRotation = body.Transform.LocalRotation;
            body.PoseApplied = true;
            body.Transform.Position = position;
            body.Transform.Rotation = rotation;
        }
    }

    /// <summary>Puts every body moved by <see cref="ApplyRenderPoses"/> back exactly where the simulation left it.</summary>
    internal void RestoreSimulationPoses()
    {
        // Reverse order, so a child body is restored before the parent it was positioned against.
        for (int i = _bodies.Count - 1; i >= 0; i--)
        {
            var body = _bodies[i];
            if (!body.PoseApplied) continue;

            body.PoseApplied = false;
            body.Transform.LocalPosition = body.SavedLocalPosition;
            body.Transform.LocalRotation = body.SavedLocalRotation;
        }
    }

    private void CapturePreviousPoses()
    {
        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            if (!body.Interpolate || body.BodyType == BodyType2D.Static) continue;
            body.PreviousPosition = body.Transform.Position;
            body.PreviousRotation = body.Transform.Rotation;
        }
    }

    private void CaptureSimulatedPoses()
    {
        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            body.HasPose = body.Interpolate && body.BodyType != BodyType2D.Static;
            if (!body.HasPose) continue;
            body.SimulatedPosition = body.Transform.Position;
            body.SimulatedRotation = body.Transform.Rotation;
        }
    }

    // ---------------------------------------------------------------- queries

    /// <summary>Casts a ray and returns the closest hit, if any. Triggers are ignored by default, matching
    /// Unity's default raycast behavior. (The `out` parameter has to come before the optional ones here —
    /// C# doesn't allow a required parameter after an optional one — which is also exactly the order
    /// Unity's own Physics.Raycast(origin, direction, out hitInfo, maxDistance, ...) uses.)</summary>
    public bool Raycast(Vector2 origin, Vector2 direction, out RaycastHit2D hit, float maxDistance = float.MaxValue, bool includeTriggers = false)
        => _backend.Raycast(origin, direction, maxDistance, includeTriggers, out hit);

    /// <summary>Casts a ray and returns every hit along it, nearest first.</summary>
    public IReadOnlyList<RaycastHit2D> RaycastAll(Vector2 origin, Vector2 direction, float maxDistance = float.MaxValue, bool includeTriggers = false)
        => _backend.RaycastAll(origin, direction, maxDistance, includeTriggers);

    /// <summary>Every collider whose shape contains <paramref name="point"/>.</summary>
    public IReadOnlyList<Collider2D> OverlapPoint(Vector2 point, bool includeTriggers = true)
        => _backend.OverlapPoint(point, includeTriggers);

    /// <summary>Every collider overlapping a circle at <paramref name="center"/> — handy for "what's near
    /// this position" gameplay checks (explosion radius, pickup range, ...).</summary>
    public IReadOnlyList<Collider2D> OverlapCircle(Vector2 center, float radius, bool includeTriggers = true)
        => _backend.OverlapCircle(center, radius, includeTriggers);
}
