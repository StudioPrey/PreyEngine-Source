using Microsoft.Xna.Framework;
using MyEngine.Core.Components;
using MyEngine.Core.ECS;
using MyEngine.Core.Physics;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class InterpolationTests
{
    private const float Frame = 1f / 60f;

    /// <summary>A gravity-free body moving right at 600 units/s (10 units per step), left half a step past a step.</summary>
    private static (Scene Scene, GameObject Object, Rigidbody2D Body) Moving()
    {
        var scene = new Scene();
        var go = scene.CreateGameObject("mover");
        var body = go.AddComponent<Rigidbody2D>();
        body.GravityScale = 0f;
        body.LinearVelocity = new Vector2(600f, 0f);
        scene.Physics.Step(Frame);
        scene.Physics.Step(Frame * 1.5f);
        return (scene, go, body);
    }

    [Fact]
    public void RenderPose_BlendsTheLastTwoSteps()
    {
        var (scene, go, body) = Moving();

        Assert.True(scene.Physics.TryGetRenderPose(body, out var drawn, out _));

        TestSupport.AssertNear(0.5f, scene.Physics.InterpolationAlpha);
        TestSupport.AssertNear(new Vector2(go.Transform.Position.X - 5f, 0f), drawn);
    }

    [Fact]
    public void RenderPose_IsOffAfterATeleport()
    {
        var (scene, go, body) = Moving();

        go.Transform.Position = new Vector2(500f, 500f);

        Assert.False(scene.Physics.TryGetRenderPose(body, out _, out _));
    }

    [Fact]
    public void RenderPose_IsOffWhenInterpolationIsDisabled()
    {
        var (scene, _, body) = Moving();

        body.Interpolate = false;

        Assert.False(scene.Physics.TryGetRenderPose(body, out _, out _));
    }

    [Fact]
    public void Draw_ShowsTheBlendedPoseAndRestoresTheSimulatedOne()
    {
        TestSupport.InstallRenderer();
        var (scene, go, _) = Moving();
        var witness = go.AddComponent<DrawPositionProbe>();
        var simulated = go.Transform.LocalPosition;

        scene.Draw(Frame);

        TestSupport.AssertNear(new Vector2(simulated.X - 5f, 0f), witness.SeenDuringDraw);
        Assert.True(go.Transform.LocalPosition == simulated, "the simulated position must be restored exactly");
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void CameraFollow_DoesNotDependOnFrameRate(int framesPerSecond)
    {
        var scene = new Scene();
        var target = scene.CreateGameObject("target");
        target.Transform.LocalPosition = new Vector2(100f, 0f);
        var camera = scene.CreateGameObject("camera").AddComponent<Camera2D>();
        camera.FollowTarget = target;
        camera.FollowSmoothing = 0.1f;

        for (int i = 0; i < framesPerSecond; i++) scene.Update(1f / framesPerSecond);

        float afterOneSecond = 100f * (1f - MathF.Pow(0.9f, 60f));
        TestSupport.AssertNear(afterOneSecond, camera.Transform.Position.X, 0.05f);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Interpolate_SurvivesSerialization(bool interpolate)
    {
        var scene = new Scene();
        var go = scene.CreateGameObject("go");
        go.AddComponent<Rigidbody2D>().Interpolate = interpolate;

        var loaded = SceneSerializer.FromData(SceneSerializer.ToData(scene));

        Assert.Equal(interpolate, loaded.FindById(go.Id)!.GetComponent<Rigidbody2D>()!.Interpolate);
    }

    /// <summary>Records where its object is while the scene is being drawn.</summary>
    public sealed class DrawPositionProbe : Component
    {
        public Vector2 SeenDuringDraw { get; private set; }
        public override void Draw(float deltaTime) => SeenDuringDraw = Transform.Position;
    }
}
