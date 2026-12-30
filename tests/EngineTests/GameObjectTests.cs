using MyEngine.Core.ECS;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class GameObjectTests
{
    [Fact]
    public void RemoveComponent_RefusesToRemoveTheTransform()
    {
        var go = new Scene().CreateGameObject("go");

        Assert.False(go.RemoveComponent(go.Transform));
        Assert.Single(go.Components);
    }

    [Fact]
    public void Update_ScriptDestroyingItsOwnerMidLoopDoesNotThrowOrRunLaterComponents()
    {
        var scene = new Scene();
        var go = scene.CreateGameObject("go");
        go.AddComponent<SelfDestructScript>();
        var later = go.AddComponent<CounterProbe>();

        scene.Update(1f / 60f);

        Assert.Empty(scene.GameObjects);
        Assert.Equal(0, later.Updates);
    }

    [Fact]
    public void Update_ComponentAddedMidLoopFirstRunsNextFrame()
    {
        var scene = new Scene();
        var go = scene.CreateGameObject("go");
        go.AddComponent<ComponentAdderScript>();

        scene.Update(1f / 60f);
        var added = go.GetComponent<CounterProbe>();
        Assert.NotNull(added);
        Assert.Equal(0, added!.Updates);

        scene.Update(1f / 60f);
        Assert.Equal(1, added.Updates);
    }

    [Fact]
    public void Update_SkipsComponentsOfObjectsUnderADisabledAncestor()
    {
        var scene = new Scene();
        var parent = scene.CreateGameObject("parent");
        var child = scene.CreateGameObject("child");
        child.SetParent(parent, keepWorldPosition: false);
        var counter = child.AddComponent<CounterProbe>();
        parent.Enabled = false;

        scene.Update(1f / 60f);
        Assert.False(child.ActiveInHierarchy);
        Assert.Equal(0, counter.Updates);

        parent.Enabled = true;
        scene.Update(1f / 60f);
        Assert.Equal(1, counter.Updates);
    }

    [Fact]
    public void Update_SkipsDisabledComponents()
    {
        var scene = new Scene();
        var counter = scene.CreateGameObject("go").AddComponent<CounterProbe>();
        counter.Enabled = false;

        scene.Update(1f / 60f);

        Assert.Equal(0, counter.Updates);
    }
}
