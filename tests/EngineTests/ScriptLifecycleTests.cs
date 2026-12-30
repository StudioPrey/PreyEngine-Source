using MyEngine.Core.ECS;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class ScriptLifecycleTests
{
    private const float Frame = 1f / 60f;

    private static (Scene Scene, GameObject Object, LifecycleScript Script) Started()
    {
        var scene = new Scene();
        var go = scene.CreateGameObject("go");
        var script = go.AddComponent<LifecycleScript>();
        scene.Update(Frame);
        return (scene, go, script);
    }

    [Fact]
    public void OnEnable_RunsBetweenAwakeAndStart() =>
        Assert.Equal(new[] { "Awake", "OnEnable", "Start" }, Started().Script.Log);

    [Fact]
    public void EnabledToggle_DeliversOnDisableThenOnEnableOnce()
    {
        var (scene, _, script) = Started();
        script.Log.Clear();

        script.Enabled = false;
        scene.Update(Frame);
        scene.Update(Frame);
        script.Enabled = true;
        scene.Update(Frame);
        scene.Update(Frame);

        Assert.Equal(new[] { "OnDisable", "OnEnable" }, script.Log);
    }

    [Fact]
    public void DisablingAnAncestorDisablesTheScript()
    {
        var (scene, go, script) = Started();
        var parent = scene.CreateGameObject("parent");
        go.SetParent(parent, keepWorldPosition: false);
        script.Log.Clear();

        parent.Enabled = false;
        scene.Update(Frame);

        Assert.Equal(new[] { "OnDisable" }, script.Log);
    }

    [Fact]
    public void Destroy_CallsOnDisableThenOnDestroyOnce()
    {
        var (scene, go, script) = Started();
        script.Log.Clear();

        scene.Destroy(go);
        scene.Destroy(go);

        Assert.Equal(new[] { "OnDisable", "OnDestroy" }, script.Log);
    }

    [Fact]
    public void Unload_DestroysEveryStartedScript()
    {
        var (scene, _, script) = Started();
        script.Log.Clear();

        scene.Unload();

        Assert.Equal(new[] { "OnDisable", "OnDestroy" }, script.Log);
    }

    [Fact]
    public void Destroy_BeforeAwakeStillCallsOnDestroy()
    {
        var scene = new Scene();
        var go = scene.CreateGameObject("go");
        var script = go.AddComponent<LifecycleScript>();

        scene.Destroy(go);

        Assert.Equal(new[] { "OnDestroy" }, script.Log);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    public void FixedUpdate_RunsOncePerPhysicsStep(int stepsPerFrame, int expectedCalls)
    {
        var scene = new Scene();
        var script = scene.CreateGameObject("go").AddComponent<FixedCounterScript>();

        scene.Update(stepsPerFrame * Frame);

        Assert.Equal(expectedCalls, script.FixedUpdates);
        TestSupport.AssertNear(Frame, script.LastStep);
    }

    [Fact]
    public void FixedUpdate_DoesNotRunForDisabledScripts()
    {
        var scene = new Scene();
        var script = scene.CreateGameObject("go").AddComponent<FixedCounterScript>();
        script.Enabled = false;

        scene.Update(Frame);

        Assert.Equal(0, script.FixedUpdates);
    }
}
