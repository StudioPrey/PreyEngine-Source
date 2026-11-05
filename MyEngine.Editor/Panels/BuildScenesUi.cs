using System.Numerics;
using ImGuiNET;
using MyEngine.Editor.Build;

namespace MyEngine.Editor.Panels;

/// <summary>
/// The "Scenes in Build" part of the Build Settings window: the ordered list of scenes the exported game
/// contains. The first scene is the one the game starts in; the rest are reachable from scripts with
/// SceneManager.LoadScene / LoadNextScene (also while testing in Play Mode, which uses the same list).
///
/// Only drawing and list editing happen here — validation and the rules about what a valid list is live in
/// <see cref="BuildSceneList"/>, which the build itself uses too.
/// </summary>
public static class BuildScenesUi
{
    private const float RowButtonsWidth = 150f;
    private static readonly Vector4 BootColor = new(0.45f, 0.85f, 0.5f, 1f);
    private static readonly Vector4 ProblemColor = new(0.95f, 0.4f, 0.4f, 1f);

    public static void Draw(ProjectSettings settings, EditorState state)
    {
        settings.BuildScenes ??= new List<string>();
        var list = settings.BuildScenes;
        string assetsRoot = state.Assets.AssetsRoot;

        ImGui.Text("Scenes in Build");
        ImGui.SameLine();
        ImGui.TextDisabled(list.Count == 0 ? "(none: single-scene build)" : $"({list.Count})");

        // Edits are recorded while the rows are drawn and applied afterwards, so the list never changes under the loop.
        int moveIndex = -1, moveDelta = 0, removeIndex = -1;

        float rowHeight = ImGui.GetFrameHeightWithSpacing();
        float listHeight = MathF.Min(MathF.Max(rowHeight * 3f, rowHeight * list.Count + 8f), rowHeight * 8f);
        if (ImGui.BeginChild("##BuildScenesList", new Vector2(0f, listHeight), ImGuiChildFlags.Borders))
        {
            if (list.Count == 0)
            {
                ImGui.TextDisabled("No scenes listed. The build contains one scene:");
                ImGui.TextDisabled("the Boot Scene below, or else the scene open when you build.");
            }

            for (int i = 0; i < list.Count; i++)
            {
                ImGui.PushID(i);

                bool exists = BuildSceneList.Exists(assetsRoot, list[i]);
                ImGui.AlignTextToFramePadding();
                ImGui.TextDisabled(i.ToString());
                ImGui.SameLine(28f);

                if (exists) ImGui.TextUnformatted(list[i]);
                else ImGui.TextColored(ProblemColor, list[i] + "  (missing)");

                if (i == 0)
                {
                    ImGui.SameLine();
                    ImGui.TextColored(BootColor, "boot");
                }

                ImGui.SameLine(MathF.Max(120f, ImGui.GetWindowWidth() - RowButtonsWidth));
                ImGui.BeginDisabled(i == 0);
                if (ImGui.SmallButton("Up")) { moveIndex = i; moveDelta = -1; }
                ImGui.EndDisabled();
                ImGui.SameLine();
                ImGui.BeginDisabled(i == list.Count - 1);
                if (ImGui.SmallButton("Down")) { moveIndex = i; moveDelta = 1; }
                ImGui.EndDisabled();
                ImGui.SameLine();
                if (ImGui.SmallButton("Remove")) removeIndex = i;

                ImGui.PopID();
            }
        }
        ImGui.EndChild();

        if (moveIndex >= 0) BuildSceneList.Move(list, moveIndex, moveDelta);
        if (removeIndex >= 0 && removeIndex < list.Count) list.RemoveAt(removeIndex);

        DrawAddButtons(settings, state, assetsRoot);

        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled("The first scene is where the game starts. Scripts switch scenes with SceneManager.LoadScene(\"Name\"), " +
                           "LoadNextScene() or ReloadCurrentScene() — only scenes in this list can be loaded, in the exported game and in Play Mode.");
        ImGui.PopTextWrapPos();

        if (list.Count == 0)
        {
            ImGui.Spacing();
            string bootScene = settings.BootScenePath;
            if (ImGui.InputText("Boot Scene", ref bootScene, 260)) settings.BootScenePath = bootScene;
            ImGui.TextDisabled("Single-scene build only. Relative to Assets/, e.g. Scenes/Main.scene. Leave empty to use the open scene.");
        }
    }

    private static void DrawAddButtons(ProjectSettings settings, EditorState state, string assetsRoot)
    {
        var list = settings.BuildScenes;

        // "Add Open Scene": the scene currently in the editor — the most common thing to add.
        string? openEntry = state.CurrentScenePath != null ? BuildSceneList.ToListEntry(assetsRoot, state.CurrentScenePath) : null;
        bool openAlreadyListed = openEntry != null && list.Exists(e => string.Equals(SceneEntry(e), openEntry, StringComparison.OrdinalIgnoreCase));

        ImGui.BeginDisabled(openEntry == null || openAlreadyListed);
        if (ImGui.Button("Add Open Scene") && openEntry != null) list.Add(openEntry);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(openEntry == null ? "Save the open scene first so it can be added."
                : openAlreadyListed ? "The open scene is already in the list."
                : $"Add '{openEntry}'");
        }

        ImGui.SameLine();
        if (ImGui.Button("Add Scene...")) ImGui.OpenPopup("##AddBuildScene");

        if (ImGui.BeginPopup("##AddBuildScene"))
        {
            var candidates = BuildSceneList.FindProjectScenes(assetsRoot)
                .Where(scene => !list.Exists(e => string.Equals(SceneEntry(e), scene, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (candidates.Count == 0) ImGui.TextDisabled("Every scene in the project is already in the list.");
            foreach (var scene in candidates)
                if (ImGui.Selectable(scene)) list.Add(scene);
            ImGui.EndPopup();
        }

        ImGui.SameLine();
        if (ImGui.Button("Add All Scenes"))
        {
            foreach (var scene in BuildSceneList.FindProjectScenes(assetsRoot))
                if (!list.Exists(e => string.Equals(SceneEntry(e), scene, StringComparison.OrdinalIgnoreCase)))
                    list.Add(scene);
        }

        ImGui.SameLine();
        ImGui.BeginDisabled(list.Count == 0);
        if (ImGui.Button("Clear")) list.Clear();
        ImGui.EndDisabled();
    }

    /// <summary>Entries are compared in their normalized spelling, so a hand-edited "Assets\Scenes\Main.scene" still counts as "Scenes/Main.scene".</summary>
    private static string SceneEntry(string entry) => MyEngine.Core.SceneSystem.SceneManager.NormalizePath(entry);
}
