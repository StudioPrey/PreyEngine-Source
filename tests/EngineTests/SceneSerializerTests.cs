using System.Reflection;
using Microsoft.Xna.Framework;
using MyEngine.Core.Components;
using MyEngine.Core.ECS;
using MyEngine.Core.Physics;
using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class SceneSerializerTests
{
    private static Scene BuildSampleScene(out GameObject parent, out GameObject child)
    {
        var scene = new Scene("Sample");
        parent = scene.CreateGameObject("parent");
        parent.Transform.LocalPosition = new Vector2(10f, 20f);
        parent.Transform.LocalRotation = 0.5f;
        parent.Transform.LocalScale = new Vector2(2f, 3f);

        child = scene.CreateGameObject("child");
        child.SetParent(parent, keepWorldPosition: false);
        child.Transform.LocalPosition = new Vector2(4f, -6f);
        var sprite = child.AddComponent<SpriteRenderer>();
        sprite.SortingOrder = 7;
        sprite.Size = new Vector2(32f, 48f);

        var body = child.AddComponent<Rigidbody2D>();
        body.Mass = 3f;
        body.GravityScale = 0.25f;
        child.AddComponent<BoxCollider2D>().Size = new Vector2(30f, 40f);
        return scene;
    }

    private static void AssertSampleMatches(Scene loaded, GameObject parent, GameObject child)
    {
        var loadedParent = loaded.FindById(parent.Id);
        var loadedChild = loaded.FindById(child.Id);
        Assert.NotNull(loadedParent);
        Assert.NotNull(loadedChild);

        TestSupport.AssertNear(parent.Transform.LocalPosition, loadedParent!.Transform.LocalPosition);
        TestSupport.AssertNear(parent.Transform.LocalRotation, loadedParent.Transform.LocalRotation);
        TestSupport.AssertNear(parent.Transform.LocalScale, loadedParent.Transform.LocalScale);
        Assert.Same(loadedParent, loadedChild!.Parent);
        TestSupport.AssertNear(child.Transform.Position, loadedChild.Transform.Position);

        var sprite = loadedChild.GetComponent<SpriteRenderer>();
        Assert.Equal(7, sprite!.SortingOrder);
        TestSupport.AssertNear(new Vector2(32f, 48f), sprite.Size);
        var body = loadedChild.GetComponent<Rigidbody2D>();
        TestSupport.AssertNear(3f, body!.Mass);
        TestSupport.AssertNear(0.25f, body.GravityScale);
        TestSupport.AssertNear(new Vector2(30f, 40f), loadedChild.GetComponent<BoxCollider2D>()!.Size);
    }

    [Fact]
    public void RoundTrip_InMemoryKeepsHierarchyTransformsAndComponents()
    {
        var scene = BuildSampleScene(out var parent, out var child);

        var loaded = SceneSerializer.FromData(SceneSerializer.ToData(scene));

        AssertSampleMatches(loaded, parent, child);
        Assert.Equal("Sample", loaded.Name);
    }

    [Fact]
    public void RoundTrip_ThroughAFileKeepsHierarchyTransformsAndComponents()
    {
        var scene = BuildSampleScene(out var parent, out var child);
        var path = Path.Combine(Path.GetTempPath(), $"preyengine-test-{Guid.NewGuid():N}.scene");
        try
        {
            SceneSerializer.Save(scene, path);
            AssertSampleMatches(SceneSerializer.Load(path), parent, child);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Clone_PreservesIdsAndIsIndependentOfTheSource()
    {
        var scene = BuildSampleScene(out var parent, out _);

        var clone = SceneSerializer.Clone(scene);
        clone.FindById(parent.Id)!.Transform.LocalPosition = new Vector2(999f, 999f);

        TestSupport.AssertNear(new Vector2(10f, 20f), parent.Transform.LocalPosition);
        Assert.Equal(scene.GameObjects.Count, clone.GameObjects.Count);
    }

    [Fact]
    public void SceneData_DtosExposeOnlyPropertiesBecauseTheSerializerIgnoresFields()
    {
        var dtoTypes = typeof(SceneData).Assembly.GetTypes()
            .Where(t => t == typeof(SceneData) || t == typeof(GameObjectData) || typeof(ComponentData).IsAssignableFrom(t))
            .ToList();

        Assert.True(dtoTypes.Count > 3, "expected to discover the scene DTO types");
        foreach (var type in dtoTypes)
        {
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            Assert.True(fields.Length == 0, $"{type.Name} has public fields that would silently not be saved: " +
                string.Join(", ", fields.Select(f => f.Name)));
        }
    }
}
