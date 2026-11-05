using MyEngine.Core.ECS;
using MyEngine.Core.SceneSystem;
using MyEngine.Core.UI;
using MyEngine.Editor.UndoSystem;

namespace MyEngine.Editor;

public enum UiElementKind { Canvas, Panel, Image, Button }

public static class UiAuthoring
{
    public static UiCanvas? FindCanvas(GameObject? owner)
    {
        for (var current = owner; current != null; current = current.Parent)
            if (current.GetComponent<UiCanvas>() is { } canvas) return canvas;
        return null;
    }

    public static GameObject Create(Scene scene, UndoStack undo, Action<Scene> resolveAssets,
        UiElementKind kind, GameObject? parent = null)
    {
        if (parent != null && !ReferenceEquals(parent.Scene, scene))
            throw new ArgumentException("Parent must belong to the edited scene.", nameof(parent));
        GameObject? createdCanvas = null;
        if (kind != UiElementKind.Canvas)
        {
            if (parent == null)
                parent = scene.GameObjects.FirstOrDefault(owner => owner.ActiveInHierarchy
                    && owner.GetComponent<UiCanvas>() is { Enabled: true });
            if (FindCanvas(parent) == null)
            {
                createdCanvas = CreateCanvas(scene, parent);
                parent = createdCanvas;
            }
        }

        GameObject element;
        if (kind == UiElementKind.Canvas) element = CreateCanvas(scene, parent);
        else
        {
            element = scene.CreateGameObject("UI " + kind);
            element.SetParent(parent, keepWorldPosition: false);
            var rect = element.AddComponent<UiRect>();
            var halfSize = kind == UiElementKind.Panel ? new UiVec2(200, 120) : new UiVec2(100, 32);
            rect.Layout = new(new(0.5f, 0.5f), new(0.5f, 0.5f), new(0.5f, 0.5f), halfSize * -1, halfSize);
            element.AddComponent<UiImage>().Color = kind == UiElementKind.Panel
                ? new UiColor(40, 48, 64, 220) : new UiColor(80, 145, 230);
            if (kind == UiElementKind.Button) element.AddComponent<UiButton>();
        }
        undo.Push(CreateDeleteGameObjectCommand.ForCreate("Create UI " + kind, scene, resolveAssets, createdCanvas ?? element));
        return element;
    }

    private static GameObject CreateCanvas(Scene scene, GameObject? parent)
    {
        var owner = scene.CreateGameObject("UI Canvas");
        owner.SetParent(parent, keepWorldPosition: false);
        owner.AddComponent<UiCanvas>();
        owner.AddComponent<UiRect>().RaycastTarget = false;
        return owner;
    }

    public static Action<TValue> Setter<TComponent, TValue>(TComponent component, Action<TComponent, TValue> apply)
        where TComponent : Component
    {
        var scene = component.Owner.Scene ?? throw new InvalidOperationException("Component must belong to a scene.");
        var ownerId = component.Owner.Id;
        return value =>
        {
            if (scene.FindById(ownerId)?.GetComponent<TComponent>() is { } current) apply(current, value);
        };
    }

    public static void AddComponent(GameObject owner, UndoStack undo, Type componentType)
    {
        if (componentType != typeof(UiCanvas) && componentType != typeof(UiRect)
            && componentType != typeof(UiImage) && componentType != typeof(UiButton))
            throw new ArgumentException("Expected a UI component.", nameof(componentType));
        if (owner.Components.Any(component => component.GetType() == componentType)) return;
        var added = new List<Component>();
        if (componentType != typeof(UiRect) && owner.GetComponent<UiRect>() == null)
        {
            var rect = owner.AddComponent<UiRect>();
            rect.RaycastTarget = componentType != typeof(UiCanvas);
            added.Add(rect);
        }
        if (componentType == typeof(UiButton) && owner.GetComponent<UiImage>() == null)
            added.Add(owner.AddComponent<UiImage>());
        added.Add(owner.AddComponent(componentType));
        undo.Push(new UiComponentsCommand(owner, added, false));
    }

    public static void RemoveComponent(Component component, UndoStack undo)
    {
        var command = new UiComponentsCommand(component.Owner, new[] { component }, true);
        component.Owner.RemoveComponent(component);
        undo.Push(command);
    }

    private sealed class UiComponentsCommand : IEditorCommand
    {
        private readonly Scene _scene;
        private readonly Guid _ownerId;
        private readonly (Type Type, ComponentData Data)[] _components;
        private readonly bool _remove;
        public string Description { get; }

        internal UiComponentsCommand(GameObject owner, IEnumerable<Component> components, bool remove)
        {
            _scene = owner.Scene!;
            _ownerId = owner.Id;
            _remove = remove;
            _components = components.Select(component => (component.GetType(), SceneSerializer.ToComponentData(component)!)).ToArray();
            Description = (remove ? "Remove " : "Add ") + _components[^1].Type.Name;
        }

        public void Execute() => Apply(_remove);
        public void Undo() => Apply(!_remove);

        private void Apply(bool remove)
        {
            var owner = _scene.FindById(_ownerId);
            if (owner == null) return;
            if (remove)
            {
                foreach (var entry in _components.Reverse())
                    if (owner.Components.FirstOrDefault(component => component.GetType() == entry.Type) is { } existing)
                        owner.RemoveComponent(existing);
            }
            else
            {
                foreach (var entry in _components) SceneSerializer.ApplyComponentData(owner, entry.Data);
            }
        }
    }
}
