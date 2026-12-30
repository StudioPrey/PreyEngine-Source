using Microsoft.Xna.Framework;
using MyEngine.Core.Physics;
using MyEngine.Core.SceneSystem;
using MyEngine.Core.Scripting;
using Xunit;

namespace MyEngine.Tests;

public class ScriptErrorTests
{
    private const float Frame = 1f / 60f;

    private static (Scene Scene, ThrowingScript Script, List<ScriptError> Errors) Build(string throwIn)
    {
        var scene = new Scene();
        var errors = new List<ScriptError>();
        scene.ScriptFaulted += errors.Add;
        var script = scene.CreateGameObject("bad").AddComponent<ThrowingScript>();
        script.ThrowIn = throwIn;
        return (scene, script, errors);
    }

    [Theory]
    [InlineData("Awake")]
    [InlineData("Start")]
    [InlineData("OnEnable")]
    [InlineData("OnUpdate")]
    [InlineData("FixedUpdate")]
    [InlineData("LateUpdate")]
    public void ThrowingCallback_IsReportedOnceAndOnlyThatScriptStops(string callback)
    {
        var (scene, script, errors) = Build(callback);
        var healthy = scene.CreateGameObject("good").AddComponent<CounterProbe>();

        for (int i = 0; i < 3; i++) scene.Update(Frame);

        Assert.Equal(callback, Assert.Single(errors).Callback);
        Assert.False(script.Enabled);
        Assert.Equal(3, healthy.Updates);
    }

    [Fact]
    public void ThrowingAwake_PostponesStartUntilReEnabled()
    {
        var (scene, script, _) = Build("Awake");
        scene.Update(Frame);
        scene.Update(Frame);
        Assert.Equal(0, script.Starts);

        script.Enabled = true;
        scene.Update(Frame);

        Assert.Equal(1, script.Starts);
    }

    [Fact]
    public void ThrowingOnDestroy_DoesNotStopTheDestroy()
    {
        var (scene, script, errors) = Build("OnDestroy");
        scene.Update(Frame);

        scene.Destroy(script.Owner);

        Assert.Empty(scene.GameObjects);
        Assert.Equal("OnDestroy", Assert.Single(errors).Callback);
    }

    [Fact]
    public void ThrowingCollisionCallback_DoesNotStopThePhysicsStep()
    {
        var (scene, script, errors) = Build("OnCollisionEnter2D");
        script.Owner.AddComponent<BoxCollider2D>().Size = new Vector2(20f, 20f);
        script.Owner.AddComponent<Rigidbody2D>();
        var floor = scene.CreateGameObject("floor");
        floor.Transform.LocalPosition = new Vector2(0f, 60f);
        floor.AddComponent<BoxCollider2D>().Size = new Vector2(200f, 20f);

        for (int i = 0; i < 90; i++) scene.Update(Frame);

        Assert.Equal("OnCollisionEnter2D", Assert.Single(errors).Callback);
        Assert.InRange(script.Owner.Transform.Position.Y, 30f, 45f);
    }
}
