using System.Numerics;
using ImGuiNET;
using MyEngine.Core.ECS;
using MyEngine.Core.UI;
using MyEngine.Editor.UndoSystem;

namespace MyEngine.Editor.Panels;

internal static class UiInspectorPanel
{
    private static readonly string[] ScaleModes = { "Constant Pixel", "Scale With Screen" };
    private static readonly (string Name, Type Type)[] Components =
    {
        ("Canvas", typeof(UiCanvas)), ("Rect", typeof(UiRect)),
        ("Image (solid color)", typeof(UiImage)), ("Button", typeof(UiButton)),
    };

    internal static void DrawAddMenu(GameObject owner, EditorState state)
    {
        if (!ImGui.BeginMenu("UI")) return;
        foreach (var entry in Components)
            if (ImGui.MenuItem(entry.Name, "", false, !owner.Components.Any(component => component.GetType() == entry.Type)))
                UiAuthoring.AddComponent(owner, state.Undo, entry.Type);
        ImGui.EndMenu();
    }

    internal static void DrawCreateMenu(EditorState state, GameObject? parent = null)
    {
        if (!ImGui.BeginMenu("UI")) return;
        foreach (var kind in Enum.GetValues<UiElementKind>())
        {
            if (!ImGui.MenuItem(kind.ToString())) continue;
            var created = UiAuthoring.Create(state.ActiveScene, state.Undo, state.Assets.ResolveSceneAssets, kind, parent);
            state.SelectGameObject(created);
        }
        ImGui.EndMenu();
    }

    internal static void Draw(Component component, EditorState state)
    {
        ImGui.PushID(component.GetType().Name);
        bool open = InspectorUi.Section(component switch
        {
            UiCanvas => "UI Canvas", UiRect => "UI Rect", UiImage => "UI Image", _ => "UI Button",
        });
        bool removed = false;
        if (ImGui.BeginPopupContextItem())
        {
            if (ImGui.MenuItem("Remove Component"))
            {
                UiAuthoring.RemoveComponent(component, state.Undo);
                removed = true;
            }
            ImGui.EndPopup();
        }
        if (open && !removed)
        {
            Action<bool> enabledSetter = component switch
            {
                UiCanvas canvas => UiAuthoring.Setter<UiCanvas, bool>(canvas, (current, value) => current.Enabled = value),
                UiRect rect => UiAuthoring.Setter<UiRect, bool>(rect, (current, value) => current.Enabled = value),
                UiImage image => UiAuthoring.Setter<UiImage, bool>(image, (current, value) => current.Enabled = value),
                UiButton button => UiAuthoring.Setter<UiButton, bool>(button, (current, value) => current.Enabled = value),
                _ => throw new InvalidOperationException(),
            };
            Toggle("Enabled", component.Enabled, enabledSetter, state.Undo);
            switch (component)
            {
                case UiCanvas canvas: DrawCanvas(canvas, state.Undo); break;
                case UiRect rect: DrawRect(rect, state.Undo); break;
                case UiImage image:
                    Color("Color", image.Color, UiAuthoring.Setter<UiImage, UiColor>(image, (current, value) => current.Color = value), state.Undo);
                    ImGui.TextDisabled("Solid color graphic");
                    break;
                case UiButton button:
                    Toggle("Interactable", button.Interactable, UiAuthoring.Setter<UiButton, bool>(button, (current, value) => current.Interactable = value), state.Undo);
                    Color("Hover Tint", button.HoverTint, UiAuthoring.Setter<UiButton, UiColor>(button, (current, value) => current.HoverTint = value), state.Undo);
                    Color("Pressed Tint", button.PressedTint, UiAuthoring.Setter<UiButton, UiColor>(button, (current, value) => current.PressedTint = value), state.Undo);
                    Color("Disabled Tint", button.DisabledTint, UiAuthoring.Setter<UiButton, UiColor>(button, (current, value) => current.DisabledTint = value), state.Undo);
                    ImGui.TextWrapped("Subscribe to Clicked from your script's lifecycle. Clicks run in Play Mode.");
                    break;
            }
            if (component is not UiCanvas && UiAuthoring.FindCanvas(component.Owner) == null)
                ImGui.TextWrapped("This object needs a UI Canvas on itself or an ancestor to appear.");
            if (component is UiImage or UiButton && component.Owner.GetComponent<UiRect>() == null)
            {
                ImGui.TextWrapped("A UI Rect is required for layout and input.");
                if (ImGui.Button("Add UI Rect")) UiAuthoring.AddComponent(component.Owner, state.Undo, typeof(UiRect));
            }
        }
        ImGui.PopID();
    }

    private static void DrawCanvas(UiCanvas canvas, UndoStack undo)
    {
        int order = canvas.SortOrder;
        InspectorUi.Label("Sort Order");
        var orderSetter = UiAuthoring.Setter<UiCanvas, int>(canvas, (current, value) => current.SortOrder = value);
        int oldOrder = order;
        if (ImGui.DragInt("##SortOrder", ref order)) orderSetter(order);
        ImGuiUndo.Track(undo, "UI Sort Order", oldOrder, canvas.SortOrder, orderSetter);

        var oldResolution = canvas.ReferenceResolution;
        var resolution = new Vector2(oldResolution.X, oldResolution.Y);
        var resolutionSetter = UiAuthoring.Setter<UiCanvas, UiVec2>(canvas, (current, value) => current.ReferenceResolution = value);
        InspectorUi.Label("Reference Size");
        if (ImGui.DragFloat2("##ReferenceSize", ref resolution, 1f, 1f, 16384f) && Finite(resolution))
            resolutionSetter(new(Math.Clamp(resolution.X, 1, 16384), Math.Clamp(resolution.Y, 1, 16384)));
        ImGuiUndo.Track(undo, "UI Reference Size", oldResolution, canvas.ReferenceResolution, resolutionSetter);

        int scaleMode = (int)canvas.ScaleMode;
        InspectorUi.Label("Scale Mode");
        if (ImGui.Combo("##ScaleMode", ref scaleMode, ScaleModes, ScaleModes.Length))
            Change(undo, "UI Scale Mode", canvas.ScaleMode, (UiScaleMode)scaleMode,
                UiAuthoring.Setter<UiCanvas, UiScaleMode>(canvas, (current, value) => current.ScaleMode = value));
        if (canvas.ScaleMode == UiScaleMode.ScaleWithScreen)
        {
            float before = canvas.MatchWidthOrHeight;
            float match = before;
            var setter = UiAuthoring.Setter<UiCanvas, float>(canvas, (current, value) => current.MatchWidthOrHeight = value);
            InspectorUi.Label("Match Width/Height");
            if (ImGui.SliderFloat("##Match", ref match, 0, 1) && float.IsFinite(match)) setter(Math.Clamp(match, 0, 1));
            ImGuiUndo.Track(undo, "UI Scale Match", before, canvas.MatchWidthOrHeight, setter);
        }
        Toggle("Use Safe Area", canvas.UseSafeArea, UiAuthoring.Setter<UiCanvas, bool>(canvas, (current, value) => current.UseSafeArea = value), undo);
    }

    private static void DrawRect(UiRect rect, UndoStack undo)
    {
        ImGui.TextWrapped("Screen-space layout: edit anchors and edge offsets here. World Transform does not position UI.");
        var setter = UiAuthoring.Setter<UiRect, UiLayoutSpec>(rect, (current, value) => current.Layout = value);
        if (ImGui.BeginCombo("Anchor Preset", "Choose..."))
        {
            string[] names = { "Top Left", "Top Center", "Top Right", "Middle Left", "Center", "Middle Right", "Bottom Left", "Bottom Center", "Bottom Right" };
            for (int index = 0; index < names.Length; index++)
            {
                if (!ImGui.Selectable(names[index])) continue;
                var anchor = new UiVec2(index % 3 * 0.5f, index / 3 * 0.5f);
                var minimum = new UiVec2(-200 * anchor.X, -64 * anchor.Y);
                Change(undo, "UI Anchor Preset", rect.Layout, new UiLayoutSpec(anchor, anchor, anchor, minimum, minimum + new UiVec2(200, 64)), setter);
            }
            if (ImGui.Selectable("Stretch All")) Change(undo, "UI Stretch", rect.Layout, UiLayoutSpec.StretchAll, setter);
            ImGui.EndCombo();
        }
        LayoutVector("Anchor Min", rect, layout => layout.AnchorMin,
            (layout, value) => new(value, layout.AnchorMax, layout.Pivot, layout.OffsetMin, layout.OffsetMax), setter, undo, true);
        LayoutVector("Anchor Max", rect, layout => layout.AnchorMax,
            (layout, value) => new(layout.AnchorMin, value, layout.Pivot, layout.OffsetMin, layout.OffsetMax), setter, undo, true);
        LayoutVector("Pivot", rect, layout => layout.Pivot,
            (layout, value) => new(layout.AnchorMin, layout.AnchorMax, value, layout.OffsetMin, layout.OffsetMax), setter, undo, true);
        LayoutVector("Offset Min", rect, layout => layout.OffsetMin,
            (layout, value) => new(layout.AnchorMin, layout.AnchorMax, layout.Pivot, value, layout.OffsetMax), setter, undo, false);
        LayoutVector("Offset Max", rect, layout => layout.OffsetMax,
            (layout, value) => new(layout.AnchorMin, layout.AnchorMax, layout.Pivot, layout.OffsetMin, value), setter, undo, false);
        Toggle("Clip Children", rect.ClipChildren, UiAuthoring.Setter<UiRect, bool>(rect, (current, value) => current.ClipChildren = value), undo);
        Toggle("Raycast Target", rect.RaycastTarget, UiAuthoring.Setter<UiRect, bool>(rect, (current, value) => current.RaycastTarget = value), undo);
        Toggle("Blocks Pointer", rect.BlocksPointer, UiAuthoring.Setter<UiRect, bool>(rect, (current, value) => current.BlocksPointer = value), undo);
        if (rect.Owner.Parent is { } parent)
        {
            int index = rect.Transform.GetSiblingIndex();
            var scene = rect.Owner.Scene!;
            var ownerId = rect.Owner.Id;
            Action<int> reorder = value => scene.FindById(ownerId)?.Transform.SetSiblingIndex(value);
            ImGui.BeginDisabled(index == 0);
            if (ImGui.Button("Send Backward")) Change(undo, "UI Order", index, index - 1, reorder);
            ImGui.EndDisabled();
            ImGui.SameLine();
            ImGui.BeginDisabled(index == parent.Transform.Children.Count - 1);
            if (ImGui.Button("Bring Forward")) Change(undo, "UI Order", index, index + 1, reorder);
            ImGui.EndDisabled();
        }
    }

    private static void LayoutVector(string label, UiRect rect, Func<UiLayoutSpec, UiVec2> get,
        Func<UiLayoutSpec, UiVec2, UiLayoutSpec> update, Action<UiLayoutSpec> setter, UndoStack undo, bool normalized)
    {
        var before = rect.Layout;
        var value = get(before);
        var vector = new Vector2(value.X, value.Y);
        InspectorUi.Label(label);
        if (ImGui.DragFloat2("##" + label, ref vector, normalized ? 0.01f : 1f) && Finite(vector))
        {
            vector = Vector2.Clamp(vector, new Vector2(normalized ? 0 : -1000000), new Vector2(normalized ? 1 : 1000000));
            setter(update(before, new(vector.X, vector.Y)));
        }
        ImGuiUndo.Track(undo, "UI " + label, before, rect.Layout, setter);
    }

    private static void Toggle(string label, bool before, Action<bool> setter, UndoStack undo)
    {
        bool value = before;
        InspectorUi.Label(label, false);
        if (ImGui.Checkbox("##" + label, ref value)) Change(undo, "UI " + label, before, value, setter);
    }

    private static void Color(string label, UiColor before, Action<UiColor> setter, UndoStack undo)
    {
        var value = new Vector4(before.R / 255f, before.G / 255f, before.B / 255f, before.A / 255f);
        var after = before;
        InspectorUi.Label(label);
        if (ImGui.ColorEdit4("##" + label, ref value))
        {
            byte Channel(float channel) => (byte)Math.Clamp((int)MathF.Round(channel * 255), 0, 255);
            after = new(Channel(value.X), Channel(value.Y), Channel(value.Z), Channel(value.W));
            setter(after);
        }
        ImGuiUndo.Track(undo, "UI " + label, before, after, setter);
    }

    private static bool Finite(Vector2 vector) => float.IsFinite(vector.X) && float.IsFinite(vector.Y);

    private static void Change<T>(UndoStack undo, string description, T before, T after, Action<T> setter)
    {
        if (EqualityComparer<T>.Default.Equals(before, after)) return;
        setter(after);
        undo.Push(new PropertyChangeCommand<T>(description, setter, before, after));
    }
}
