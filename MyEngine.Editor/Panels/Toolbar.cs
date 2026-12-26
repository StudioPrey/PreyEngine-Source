using System.Numerics;
using ImGuiNET;

namespace MyEngine.Editor.Panels;

/// <summary>
/// The Editor's top strip below the main menu bar, organized into three zones so everything has one obvious place:
///
///   left   — what you do to the scene:        Save · Undo / Redo
///   center — running it:                       Play / Stop
///   right  — the project and what it is doing: status · Scripts · Build · Build Settings
///
/// Everything that acts on the scene view itself (Move/Rotate/Scale, World/Local, Grid, Colliders) lives in the
/// Viewport's own floating tool overlay instead — see ViewportToolsOverlay.
///
/// The toolbar only DRAWS buttons: saving, building and recompiling are carried out by EditorApp, which this
/// strip asks through the request flags on <see cref="EditorState"/> (the same pattern ScriptCompileRequested
/// already used). Buttons that make no sense right now are disabled rather than hidden, so the strip never
/// rearranges itself under the mouse — while Play Mode runs, everything that edits or builds is greyed out and
/// its tooltip says why.
///
/// The W/E/R gizmo-mode shortcuts are still polled from here: this strip is drawn every frame regardless of which
/// panel has focus, which is exactly what a global shortcut needs.
/// </summary>
public static class Toolbar
{
    private const float ButtonHeight = 26f;
    private const float GroupGap = 10f;
    private const float EdgePadding = 14f;

    private static readonly Vector2 IconButtonSize = new(ButtonHeight, ButtonHeight);

    private static readonly Vector4 PlayModeColor = new(1f, 0.8f, 0.3f, 1f);
    private static readonly Vector4 BusyColor = new(1f, 0.8f, 0.3f, 1f);

    public static void Draw(EditorState state)
    {
        EditorLayout.PinToolbar();
        ImGui.Begin("##Toolbar", EditorLayout.ToolbarFlags);

        float windowWidth = ImGui.GetWindowWidth();
        float rowY = ImGui.GetCursorPosY();

        // ---- left: scene actions
        DrawSaveButton(state);
        ImGui.SameLine();
        DrawUndoRedoButtons(state);

        // ---- center: play. Centered in the window unless the left group is already wider than that.
        ImGui.SameLine();
        float minStart = ImGui.GetCursorPosX() + GroupGap;
        ImGui.SetCursorPosX(MathF.Max(minStart, (windowWidth - IconButtonSize.X) * 0.5f));
        ImGui.SetCursorPosY(rowY);
        DrawPlayStop(state);

        // ---- right: project actions, laid out from the right edge so they stay put when the window resizes
        string status = GetStatusText(state, out Vector4? statusColor);
        float statusWidth = ImGui.CalcTextSize(status).X;
        float scriptsWidth = ButtonWidth("Scripts");
        float buildWidth = ButtonWidth("Build");
        float settingsWidth = ButtonWidth("Build Settings");
        float spacing = ImGui.GetStyle().ItemSpacing.X;

        float rightGroupWidth = scriptsWidth + spacing + buildWidth + spacing + settingsWidth;
        float rightStart = windowWidth - EdgePadding - rightGroupWidth;
        float statusStart = rightStart - GroupGap - statusWidth;

        // Everything to the right of Play must start after Play's right edge.
        float afterPlay = ImGui.GetItemRectMax().X - ImGui.GetWindowPos().X + GroupGap;

        // If the window is too narrow for everything, the status text is the first thing to give way.
        if (statusStart < afterPlay)
        {
            status = "";
        }

        if (status.Length > 0)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(statusStart);
            // Buttons are 26px tall; the text is shorter, so nudge it down to sit on the same visual center line.
            ImGui.SetCursorPosY(rowY + (ButtonHeight - ImGui.GetTextLineHeight()) * 0.5f);
            if (statusColor.HasValue) ImGui.TextColored(statusColor.Value, status);
            else ImGui.TextDisabled(status);
        }

        ImGui.SameLine();
        ImGui.SetCursorPosX(MathF.Max(afterPlay, rightStart));
        ImGui.SetCursorPosY(rowY);
        DrawProjectButtons(state, scriptsWidth, buildWidth, settingsWidth);

        if (!ImGui.GetIO().WantTextInput)
        {
            if (ImGui.IsKeyPressed(ImGuiKey.W)) state.Gizmo = GizmoMode.Move;
            if (ImGui.IsKeyPressed(ImGuiKey.E)) state.Gizmo = GizmoMode.Rotate;
            if (ImGui.IsKeyPressed(ImGuiKey.R)) state.Gizmo = GizmoMode.Scale;
        }

        ImGui.End();
    }

    // ---------------------------------------------------------------- left

    /// <summary>Save: lit up while the scene has unsaved changes, dimmed when there is nothing to save. A scene
    /// that was never saved always counts as having something to save.</summary>
    private static void DrawSaveButton(EditorState state)
    {
        bool playing = state.IsPlaying;
        bool neverSaved = state.CurrentScenePath == null;
        bool needsSave = state.IsDirty || neverSaved;

        ImGui.BeginDisabled(playing || !needsSave);
        if (TextButton("Save", ButtonWidth("Save"), highlighted: needsSave && !playing))
            state.RequestSave();
        ImGui.EndDisabled();

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(playing ? "Stop Play Mode to save the scene."
                : neverSaved ? "Save this new scene (Ctrl+S)"
                : state.IsDirty ? "Save the scene (Ctrl+S)"
                : "The scene has no unsaved changes.");
        }
    }

    private static void DrawUndoRedoButtons(EditorState state)
    {
        ImGui.BeginDisabled(!state.Undo.CanUndo);
        if (EditorIcons.Button("Undo", IconButtonSize, false, EditorIcons.Undo)) state.PerformUndo();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(state.Undo.NextUndoDescription != null ? $"Undo {state.Undo.NextUndoDescription} (Ctrl+Z)" : "Undo (Ctrl+Z)");
        ImGui.EndDisabled();

        ImGui.SameLine();

        ImGui.BeginDisabled(!state.Undo.CanRedo);
        if (EditorIcons.Button("Redo", IconButtonSize, false, EditorIcons.Redo)) state.PerformRedo();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(state.Undo.NextRedoDescription != null ? $"Redo {state.Undo.NextRedoDescription} (Ctrl+Y)" : "Redo (Ctrl+Y)");
        ImGui.EndDisabled();
    }

    // ---------------------------------------------------------------- center

    private static void DrawPlayStop(EditorState state)
    {
        bool playing = state.IsPlaying;

        // Entering Play Mode while a build or script compile is running would play a scene whose scripts are
        // about to change under it (or whose files are being copied), so Play waits; Stop is always available.
        bool blocked = !playing && (state.IsBuilding || state.IsCompilingScripts);

        ImGui.BeginDisabled(blocked);
        if (EditorIcons.Button("PlayStop", IconButtonSize, playing, playing ? EditorIcons.Stop : EditorIcons.Play))
            state.TogglePlay();
        ImGui.EndDisabled();

        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(playing ? "Stop"
                : state.IsBuilding ? "Play is unavailable while a build is running."
                : state.IsCompilingScripts ? "Play is unavailable while scripts are compiling."
                : "Play");
        }
    }

    // ---------------------------------------------------------------- right

    private static void DrawProjectButtons(EditorState state, float scriptsWidth, float buildWidth, float settingsWidth)
    {
        bool playing = state.IsPlaying;

        ImGui.BeginDisabled(state.IsCompilingScripts);
        if (TextButton("Scripts", scriptsWidth)) state.RequestScriptCompile();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(state.IsCompilingScripts ? "Scripts are compiling..." : "Recompile all scripts");

        ImGui.SameLine();

        bool buildBlocked = playing || state.IsBuilding || state.IsCompilingScripts;
        ImGui.BeginDisabled(buildBlocked);
        if (TextButton("Build", buildWidth)) state.RequestBuild();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.SetTooltip(playing ? "Stop Play Mode to build."
                : state.IsBuilding ? "A build is already running..."
                : state.IsCompilingScripts ? "Wait for the scripts to finish compiling."
                : state.IsDirty ? "Build the game. The open scene has unsaved changes: the build uses its last saved version."
                : "Build the game as a standalone executable");
        }

        ImGui.SameLine();

        // Opening the settings is harmless at any time (even mid-build: the build works from its own copy).
        if (TextButton("Build Settings", settingsWidth)) state.RequestBuildSettings();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("Game name, window, and the list of scenes in the build");
    }

    /// <summary>The right-aligned line saying what the Editor is busy with — or, when idle, which scene is open
    /// (with a trailing " *" for unsaved changes). Null color = the normal disabled-text color.</summary>
    private static string GetStatusText(EditorState state, out Vector4? color)
    {
        color = null;
        if (state.IsBuilding) { color = BusyColor; return "Building..."; }
        if (state.IsCompilingScripts) { color = BusyColor; return "Compiling scripts..."; }
        if (state.IsPlaying) { color = PlayModeColor; return "Play Mode"; }

        string sceneName = state.CurrentScenePath != null
            ? Path.GetFileNameWithoutExtension(state.CurrentScenePath)
            : state.EditScene.Name;
        return sceneName + (state.IsDirty ? " *" : "");
    }

    // ---------------------------------------------------------------- widgets

    /// <summary>Width of a text button: the label plus the theme's horizontal padding, with a little extra so a
    /// row of them doesn't look cramped.</summary>
    private static float ButtonWidth(string label) =>
        ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2f + 8f;

    /// <summary>A normal button at the toolbar's uniform height. <paramref name="highlighted"/> gives it the same
    /// "active" look the icon buttons use (e.g. Play while playing), for "this wants your attention".</summary>
    private static bool TextButton(string label, float width, bool highlighted = false)
    {
        if (highlighted) ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetStyle().Colors[(int)ImGuiCol.HeaderActive]);
        bool clicked = ImGui.Button(label, new Vector2(width, ButtonHeight));
        if (highlighted) ImGui.PopStyleColor();
        return clicked;
    }
}
