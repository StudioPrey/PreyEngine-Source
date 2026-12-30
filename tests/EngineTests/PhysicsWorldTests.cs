using Microsoft.Xna.Framework;
using MyEngine.Core.ECS;
using MyEngine.Core.Physics;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class PhysicsWorldTests
{
    private const float Fixed = PhysicsWorld2D.FixedTimestep;

    private static GameObject AddBox(Scene scene, string name, Vector2 position, Vector2 size, BodyType2D? bodyType)
    {
        var go = scene.CreateGameObject(name);
        go.Transform.LocalPosition = position;
        go.AddComponent<BoxCollider2D>().Size = size;
        if (bodyType is { } type) go.AddComponent<Rigidbody2D>().BodyType = type;
        return go;
    }

    [Fact]
    public void Step_DynamicBodyFallsUnderGravity()
    {
        var scene = new Scene();
        var ball = AddBox(scene, "ball", Vector2.Zero, new Vector2(20f, 20f), BodyType2D.Dynamic);

        for (int i = 0; i < 30; i++) scene.Physics.Step(Fixed);

        Assert.InRange(ball.Transform.Position.Y, 100f, 140f);
        Assert.InRange(ball.GetComponent<Rigidbody2D>()!.LinearVelocity.Y, 400f, 500f);
        TestSupport.AssertNear(0f, ball.Transform.Position.X);
    }

    [Fact]
    public void Step_ResultDoesNotDependOnHowFrameTimeIsSliced()
    {
        var sixty = new Scene();
        var thirty = new Scene();
        var a = AddBox(sixty, "a", Vector2.Zero, new Vector2(20f, 20f), BodyType2D.Dynamic);
        var b = AddBox(thirty, "b", Vector2.Zero, new Vector2(20f, 20f), BodyType2D.Dynamic);

        for (int i = 0; i < 30; i++) sixty.Physics.Step(1f / 60f);
        for (int i = 0; i < 15; i++) thirty.Physics.Step(1f / 30f);

        TestSupport.AssertNear(a.Transform.Position, b.Transform.Position);
    }

    [Fact]
    public void Step_HugeFrameTimeIsCappedInsteadOfSimulatingTenSeconds()
    {
        var scene = new Scene();
        var ball = AddBox(scene, "ball", Vector2.Zero, new Vector2(20f, 20f), BodyType2D.Dynamic);

        scene.Physics.Step(10f);

        Assert.InRange(ball.GetComponent<Rigidbody2D>()!.LinearVelocity.Y, 0f, 980f * 0.2f);
    }

    [Fact]
    public void Step_BallLandsOnStaticFloorAndReportsTheCollision()
    {
        var scene = new Scene();
        AddBox(scene, "floor", new Vector2(0f, 100f), new Vector2(400f, 20f), BodyType2D.Static);
        var ball = AddBox(scene, "ball", Vector2.Zero, new Vector2(20f, 20f), BodyType2D.Dynamic);
        var probe = ball.AddComponent<ContactProbe>();

        for (int i = 0; i < 180; i++) scene.Physics.Step(Fixed);

        Assert.True(probe.CollisionEnters >= 1, "expected at least one OnCollisionEnter2D");
        Assert.InRange(ball.Transform.Position.Y, 60f, 85f);
    }

    [Fact]
    public void Step_TriggerReportsEnterWithoutBlockingTheBody()
    {
        var scene = new Scene();
        var zone = AddBox(scene, "zone", new Vector2(0f, 60f), new Vector2(100f, 20f), BodyType2D.Static);
        zone.GetComponent<BoxCollider2D>()!.IsTrigger = true;
        var ball = AddBox(scene, "ball", Vector2.Zero, new Vector2(20f, 20f), BodyType2D.Dynamic);
        var probe = ball.AddComponent<ContactProbe>();

        for (int i = 0; i < 90; i++) scene.Physics.Step(Fixed);

        Assert.True(probe.TriggerEnters >= 1, "expected OnTriggerEnter2D");
        Assert.True(ball.Transform.Position.Y > 150f, "a trigger must not stop the body");
    }

    [Fact]
    public void Raycast_HitsTheNearestFaceOfABox()
    {
        var scene = new Scene();
        AddBox(scene, "wall", new Vector2(100f, 0f), new Vector2(20f, 20f), BodyType2D.Static);

        bool hit = scene.Physics.Raycast(Vector2.Zero, Vector2.UnitX, out var result);

        Assert.True(hit);
        TestSupport.AssertNear(90f, result.Distance);
        TestSupport.AssertNear(new Vector2(90f, 0f), result.Point);
    }

    [Fact]
    public void Raycast_MissesWhenMaxDistanceIsShort()
    {
        var scene = new Scene();
        AddBox(scene, "wall", new Vector2(100f, 0f), new Vector2(20f, 20f), BodyType2D.Static);

        Assert.False(scene.Physics.Raycast(Vector2.Zero, Vector2.UnitX, out _, maxDistance: 50f));
    }
}
