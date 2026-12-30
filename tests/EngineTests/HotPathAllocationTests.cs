using Microsoft.Xna.Framework;
using MyEngine.Core.Components;
using MyEngine.Core.Physics;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

/// <summary>Allocation regression guards for the per-frame hot path (Scene.Update and Scene.Draw).
/// Steady state means: warmed up, nothing created or destroyed, no physics contacts.</summary>
public class HotPathAllocationTests
{
    private const float Frame = 1f / 60f;
    private const int WarmupFrames = 60;
    private const int MeasuredFrames = 300;

    private static Scene BuildSteadyScene(int spriteCount, int scriptCount)
    {
        var scene = new Scene("Alloc");
        for (int i = 0; i < spriteCount; i++)
        {
            var go = scene.CreateGameObject("sprite");
            go.Transform.LocalPosition = new Vector2(i * 4f, i * 2f);
            go.AddComponent<SpriteRenderer>();
        }
        for (int i = 0; i < scriptCount; i++)
            scene.CreateGameObject("script").AddComponent<SpinScript>();
        return scene;
    }

    private static long MeasureBytes(Scene scene, Action<Scene> frame)
    {
        for (int i = 0; i < WarmupFrames; i++) frame(scene);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < MeasuredFrames; i++) frame(scene);
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(100, 50)]
    [InlineData(500, 200)]
    public void SceneUpdate_AllocatesNothingInSteadyState(int sprites, int scripts)
    {
        var scene = BuildSteadyScene(sprites, scripts);

        long bytes = MeasureBytes(scene, s => s.Update(Frame));

        Assert.Equal(0L, bytes);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(100, 50)]
    [InlineData(500, 200)]
    public void SceneDraw_AllocatesNothingInSteadyState(int sprites, int scripts)
    {
        TestSupport.InstallRenderer();
        var scene = BuildSteadyScene(sprites, scripts);

        long bytes = MeasureBytes(scene, s => s.Draw(Frame));

        Assert.Equal(0L, bytes);
    }

    [Fact]
    public void SceneUpdate_RestingContactAllocatesNothing()
    {
        var scene = new Scene("Contact");
        var floor = scene.CreateGameObject("floor");
        floor.Transform.LocalPosition = new Vector2(0f, 100f);
        floor.AddComponent<BoxCollider2D>().Size = new Vector2(400f, 20f);
        floor.AddComponent<Rigidbody2D>().BodyType = BodyType2D.Static;
        var ball = scene.CreateGameObject("ball");
        ball.AddComponent<BoxCollider2D>().Size = new Vector2(20f, 20f);
        ball.AddComponent<Rigidbody2D>();

        long bytes = MeasureBytes(scene, s => s.Update(Frame));

        Assert.Equal(0L, bytes);
    }

    [Fact]
    public void SceneDraw_WithCullingBoundsAllocatesNothingAndSkipsOffscreenSprites()
    {
        var renderer = TestSupport.InstallRenderer();
        var scene = BuildSteadyScene(200, 0);
        var view = AABB2D.FromCenterHalfExtents(new Vector2(20f, 10f), new Vector2(40f, 40f));

        int before = renderer.RectCount;
        scene.Draw(Frame, view);
        int drawnWhenCulled = renderer.RectCount - before;
        long bytes = MeasureBytes(scene, s => s.Draw(Frame, view));

        Assert.Equal(0L, bytes);
        Assert.InRange(drawnWhenCulled, 1, 199);
    }

    [Fact]
    public void SceneUpdateAndDraw_WithInterpolatedBodiesAndFixedUpdateAllocateNothing()
    {
        TestSupport.InstallRenderer();
        var scene = new Scene("Moving");
        for (int i = 0; i < 100; i++)
        {
            var go = scene.CreateGameObject("body");
            go.Transform.LocalPosition = new Vector2(i * 100f, 0f);
            go.AddComponent<SpriteRenderer>();
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<FixedCounterScript>();
        }

        // A half step each frame, so the draw really interpolates.
        long bytes = MeasureBytes(scene, s => { s.Update(Frame / 2f); s.Draw(Frame / 2f); });

        Assert.Equal(0L, bytes);
    }

    [Fact]
    public void SceneUpdate_ManyStackedContactsAllocateNothing()
    {
        var scene = new Scene("Pile");
        var floor = scene.CreateGameObject("floor");
        floor.Transform.LocalPosition = new Vector2(0f, 100f);
        floor.AddComponent<BoxCollider2D>().Size = new Vector2(4000f, 20f);
        for (int i = 0; i < 40; i++)
        {
            var go = scene.CreateGameObject("ball");
            go.Transform.LocalPosition = new Vector2(i % 10 * 24f, 60f - i / 10 * 24f);
            if (i % 2 == 0) go.AddComponent<BoxCollider2D>().Size = new Vector2(20f, 20f);
            else go.AddComponent<CircleCollider2D>().Radius = 10f;
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<ContactProbe>();
        }

        for (int i = 0; i < 600; i++) scene.Update(Frame); // let the pile settle so buffers reach full size
        long bytes = MeasureBytes(scene, s => s.Update(Frame));

        Assert.Equal(0L, bytes);
    }
}
