using MyEngine.Core.ECS;
using MyEngine.Core.SceneSystem;
using MyEngine.Core.Scripting;
using Xunit;

namespace MyEngine.Tests;

public class SceneTests
{
    private const float Frame = 1f / 60f;

    [Fact]
    public void Update_RunsEveryAwakeBeforeAnyStartThenUpdates()
    {
        var scene = new Scene();
        var log = new List<string>();
        foreach (var tag in new[] { "A", "B" })
        {
            var script = scene.CreateGameObject(tag).AddComponent<RecordingScript>();
            script.Log = log;
            script.Tag = tag;
        }

        scene.Update(Frame);

        Assert.Equal(new[] { "A.Awake", "B.Awake", "A.Start", "B.Start", "A.Update", "B.Update" }, log);
    }

    [Fact]
    public void Update_AwakeAndStartRunOnlyOnce()
    {
        var scene = new Scene();
        var log = new List<string>();
        var script = scene.CreateGameObject("go").AddComponent<RecordingScript>();
        script.Log = log;
        script.Tag = "S";

        for (int i = 0; i < 3; i++) scene.Update(Frame);

        Assert.Equal(1, log.Count(entry => entry == "S.Awake"));
        Assert.Equal(1, log.Count(entry => entry == "S.Start"));
        Assert.Equal(3, log.Count(entry => entry == "S.Update"));
    }

    [Fact]
    public void Update_DisabledScriptIsNotStartedUntilEnabled()
    {
        var scene = new Scene();
        var log = new List<string>();
        var script = scene.CreateGameObject("go").AddComponent<RecordingScript>();
        script.Log = log;
        script.Tag = "S";
        script.Enabled = false;

        scene.Update(Frame);
        Assert.Empty(log);

        script.Enabled = true;
        scene.Update(Frame);
        Assert.Equal(new[] { "S.Awake", "S.Start", "S.Update" }, log);
    }

    [Fact]
    public void Update_ObjectCreatedDuringUpdateFirstRunsNextFrame()
    {
        var scene = new Scene();
        var spawner = scene.CreateGameObject("spawner").AddComponent<SpawnerScript>();

        scene.Update(Frame);
        Assert.Equal(0, spawner.Spawned!.Updates);

        scene.Update(Frame);
        Assert.Equal(1, spawner.Spawned.Updates);
    }

    [Fact]
    public void Scene_FiresSceneHooksOncePerAddAndRemove()
    {
        var scene = new Scene();
        var go = new GameObject("loose");
        var probe = go.AddComponent<LifecycleProbe>();

        scene.AddExisting(go);
        Assert.Equal(1, probe.AddedToScene);
        Assert.Equal(0, probe.RemovedFromScene);

        scene.Destroy(go);
        Assert.Equal(1, probe.RemovedFromScene);
        Assert.Equal(1, probe.Detached);
        Assert.Empty(scene.GameObjects);
    }

    [Fact]
    public void Destroy_RemovesTheWholeSubtree()
    {
        var scene = new Scene();
        var parent = scene.CreateGameObject("parent");
        var child = scene.CreateGameObject("child");
        var grandchild = scene.CreateGameObject("grandchild");
        child.SetParent(parent, keepWorldPosition: false);
        grandchild.SetParent(child, keepWorldPosition: false);

        scene.Destroy(parent);

        Assert.Empty(scene.GameObjects);
    }

    [Fact]
    public void Find_ResolvesByNameAndById()
    {
        var scene = new Scene();
        var target = scene.CreateGameObject("target");
        scene.CreateGameObject("other");

        Assert.Same(target, scene.Find("target"));
        Assert.Same(target, scene.FindById(target.Id));
        Assert.Null(scene.Find("missing"));
        Assert.Null(scene.FindById(Guid.NewGuid()));
    }

    /// <summary>Creates a <see cref="CounterProbe"/> object on its first update.</summary>
    public sealed class SpawnerScript : Script
    {
        private bool _spawned;
        public CounterProbe? Spawned { get; private set; }

        protected override void OnUpdate(float deltaTime)
        {
            if (_spawned) return;
            _spawned = true;
            Spawned = Owner.Scene!.CreateGameObject("spawned").AddComponent<CounterProbe>();
        }
    }
}
