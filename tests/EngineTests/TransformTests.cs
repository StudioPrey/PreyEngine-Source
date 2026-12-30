using Microsoft.Xna.Framework;
using MyEngine.Core.ECS;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class TransformTests
{
    private static (GameObject Parent, GameObject Child) MakePair(Scene scene)
    {
        var parent = scene.CreateGameObject("parent");
        var child = scene.CreateGameObject("child");
        child.SetParent(parent, keepWorldPosition: false);
        return (parent, child);
    }

    [Fact]
    public void Position_ChildFollowsParentTranslation()
    {
        var (parent, child) = MakePair(new Scene());
        parent.Transform.LocalPosition = new Vector2(100f, 50f);
        child.Transform.LocalPosition = new Vector2(10f, 0f);

        TestSupport.AssertNear(new Vector2(110f, 50f), child.Transform.Position);
    }

    [Fact]
    public void Position_ChildIsRotatedByParent()
    {
        var (parent, child) = MakePair(new Scene());
        parent.Transform.LocalPosition = new Vector2(100f, 50f);
        parent.Transform.LocalRotation = MathF.PI / 2f;
        child.Transform.LocalPosition = new Vector2(10f, 0f);

        TestSupport.AssertNear(new Vector2(100f, 60f), child.Transform.Position);
    }

    [Theory]
    [InlineData(1f, 300f, 200f)]
    [InlineData(2f, 300f, 100f)]
    [InlineData(4f, 300f, 50f)]
    public void Position_SettingWorldPositionInvertsThroughParentScale(float parentScale, float worldXY, float expectedLocalXY)
    {
        var (parent, child) = MakePair(new Scene());
        parent.Transform.LocalPosition = new Vector2(100f, 100f);
        parent.Transform.LocalScale = new Vector2(parentScale, parentScale);

        child.Transform.Position = new Vector2(worldXY, worldXY);

        TestSupport.AssertNear(new Vector2(expectedLocalXY, expectedLocalXY), child.Transform.LocalPosition);
    }

    [Fact]
    public void Position_ParentMoveInvalidatesCachedDescendants()
    {
        var scene = new Scene();
        var (parent, child) = MakePair(scene);
        var grandchild = scene.CreateGameObject("grandchild");
        grandchild.SetParent(child, keepWorldPosition: false);
        grandchild.Transform.LocalPosition = new Vector2(1f, 0f);
        TestSupport.AssertNear(new Vector2(1f, 0f), grandchild.Transform.Position); // primes any cache

        parent.Transform.LocalPosition = new Vector2(0f, 40f);

        TestSupport.AssertNear(new Vector2(1f, 40f), grandchild.Transform.Position);
    }

    [Fact]
    public void SetParent_KeepWorldPositionPreservesWorldPosition()
    {
        var scene = new Scene();
        var parent = scene.CreateGameObject("parent");
        var child = scene.CreateGameObject("child");
        parent.Transform.LocalPosition = new Vector2(100f, 100f);
        child.Transform.LocalPosition = new Vector2(50f, 50f);

        child.SetParent(parent, keepWorldPosition: true);

        TestSupport.AssertNear(new Vector2(50f, 50f), child.Transform.Position);
        TestSupport.AssertNear(new Vector2(-50f, -50f), child.Transform.LocalPosition);
    }

    [Fact]
    public void SetParent_RejectsCycles()
    {
        var scene = new Scene();
        var a = scene.CreateGameObject("a");
        var b = scene.CreateGameObject("b");
        b.SetParent(a, keepWorldPosition: false);

        a.SetParent(b, keepWorldPosition: false);
        a.SetParent(a, keepWorldPosition: false);

        Assert.Null(a.Parent);
        Assert.Same(a, b.Parent);
    }

    [Fact]
    public void SetParent_UnparentingKeepsWorldPosition()
    {
        var (parent, child) = MakePair(new Scene());
        parent.Transform.LocalPosition = new Vector2(100f, 100f);
        child.Transform.LocalPosition = new Vector2(10f, 0f);

        child.SetParent(null, keepWorldPosition: true);

        TestSupport.AssertNear(new Vector2(110f, 100f), child.Transform.Position);
    }

    [Fact]
    public void SetParent_KeepWorldPositionPreservesScaleBothWays()
    {
        var scene = new Scene();
        var parent = scene.CreateGameObject("parent");
        var child = scene.CreateGameObject("child");
        parent.Transform.LocalScale = new Vector2(2f, 4f);
        child.Transform.LocalScale = new Vector2(3f, 3f);

        child.SetParent(parent, keepWorldPosition: true);
        TestSupport.AssertNear(new Vector2(3f, 3f), child.Transform.Scale);

        child.SetParent(null, keepWorldPosition: true);
        TestSupport.AssertNear(new Vector2(3f, 3f), child.Transform.LocalScale);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(-5, 0)]
    [InlineData(99, 2)]
    public void SetSiblingIndex_MovesAndClamps(int requested, int expected)
    {
        var scene = new Scene();
        var parent = scene.CreateGameObject("parent");
        var first = scene.CreateGameObject("first");
        var second = scene.CreateGameObject("second");
        var third = scene.CreateGameObject("third");
        foreach (var go in new[] { first, second, third }) go.SetParent(parent, keepWorldPosition: false);

        second.Transform.SetSiblingIndex(requested);

        Assert.Equal(expected, second.Transform.GetSiblingIndex());
        Assert.Equal(3, parent.Transform.Children.Count);
    }

    [Fact]
    public void SetSiblingIndex_ReordersWithoutTouchingTheWorldMatrix()
    {
        var scene = new Scene();
        var parent = scene.CreateGameObject("parent");
        var a = scene.CreateGameObject("a");
        var b = scene.CreateGameObject("b");
        a.SetParent(parent, keepWorldPosition: false);
        b.SetParent(parent, keepWorldPosition: false);
        b.Transform.LocalPosition = new Vector2(7f, 9f);

        b.Transform.SetSiblingIndex(0);

        Assert.Same(b.Transform, parent.Transform.Children[0]);
        TestSupport.AssertNear(new Vector2(7f, 9f), b.Transform.Position);
    }

    [Fact]
    public void SiblingIndex_RootHasNoSiblingsAndIgnoresReorder()
    {
        var root = new Scene().CreateGameObject("root");

        root.Transform.SetSiblingIndex(5);

        Assert.Equal(0, root.Transform.GetSiblingIndex());
    }
}
