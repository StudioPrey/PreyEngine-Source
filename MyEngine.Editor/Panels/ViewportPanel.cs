using System.Numerics;
using ImGuiNET;

namespace MyEngine.Editor.Panels;

public readonly struct ViewportResult
{
    public Vector2 Size { get; init; }
    public Vector2 ImageScreenMin { get; init; }
    public Vector2 ImageScreenMax { get; init; }
    public bool IsHovered { get; init; }

    /// <summary>The Viewport window's own draw list, captured while it was still the current ImGui window
    /// (right before End()). Gizmos/camera icons/collider outlines are drawn from EditorApp *after*
    /// ViewportPanel.Draw() returns — i.e. outside this window's Begin/End — so they must be handed this
    /// draw list explicitly rather than calling ImGui.GetForegroundDrawList() themselves. The foreground
    /// list paints above every window in the app, popups and modals included, which used to make these
    /// overlays bleed on top of things like the Build popup; this draw list instead stays part of the
    /// Viewport window's own paint order, so anything opened above the Viewport correctly covers it.</summary>
    public ImDrawListPtr DrawList { get; init; }

    /// <summary>Relative asset path of a texture dropped this frame, or null.</summary>
    public string? DroppedTexturePath { get; init; }

    /// <summary>Relative asset path of a prefab dropped this frame, or null.</summary>
    public string? DroppedPrefabPath { get; init; }

    /// <summary>Relative asset path of an audio clip dropped this frame, or null.</summary>
    public string? DroppedAudioPath { get; init; }

    /// <summary>Screen-space mouse position at the moment of the drop (only meaningful if a drop happened).</summary>
    public Vector2 DropScreenPosition { get; init; }

    /// <summary>Full path of a scene tab the user clicked to switch to, or null.</summary>
    public string? RequestedSceneSwitch { get; init; }
}

public static class ViewportPanel
{
    // ------------------------------------------------------------------ pixel-exact presentation state

    /// <summary>Size of the scene render target as the app will have it THIS frame. EditorApp allocates the
    /// target at the start of every frame from the Size returned by the previous frame's Draw (truncated to
    /// int), so remembering what we returned last frame tells us exactly how big the texture we are about to
    /// show really is. 0 until the first frame has run.</summary>
    private static Vector2 _lastTargetSize;

    private enum DropKind { None, Sprite, Prefab, Audio }

    private const ImGuiDragDropFlags PreviewFlags =
        ImGuiDragDropFlags.AcceptBeforeDelivery | ImGuiDragDropFlags.AcceptNoDrawDefaultRect;

    public static ViewportResult Draw(EditorState state, IntPtr sceneTextureId)
    {
        EditorLayout.PinViewport();
        // No title bar of its own: the scene-tab strip right below IS this panel's header, the same way Phaser
        // Editor's scene tabs are the header of its scene editor. Zero padding (pushed only for Begin, so the
        // window keeps it — child windows and later widgets take the normal style) so the scene picture and
        // the tab strip run flush to the panel's edges instead of leaving a gray margin around the scene.
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.Begin("Scene", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | EditorLayout.PanelFlags);
        ImGui.PopStyleVar();

        var requestedSwitch = DrawSceneTabs(state);

        // ---- (1) Pixel-exact scene rectangle -------------------------------------------------------------
        // The render target is an integer-sized texture shown 1:1, and every overlay/picking routine maps
        // "target pixel == imageMin + pixel". A fractional size or origin breaks that by up to a pixel (soft
        // image, gizmo drifting off the sprite); so both are snapped to whole pixels here.
        var avail = Floor(ImGui.GetContentRegionAvail());
        avail = new Vector2(MathF.Max(avail.X, 1f), MathF.Max(avail.Y, 1f));

        var imageMin = Floor(ImGui.GetCursorScreenPos());
        var imageMax = imageMin + avail;

        // An invisible item owns the whole rectangle (hover + drop target). The picture itself is painted
        // with the draw list below, because it may legitimately be smaller than the rectangle for a frame.
        ImGui.SetCursorScreenPos(imageMin);
        ImGui.Dummy(avail);
        bool imageHovered = ImGui.IsItemHovered();

        var drawList = ImGui.GetWindowDrawList();
        DrawScenePicture(drawList, sceneTextureId, imageMin, avail);

        // ---- (2) Drag & drop with live feedback ----------------------------------------------------------
        string? droppedTexture = null;
        string? droppedPrefab = null;
        string? droppedAudio = null;
        var dropPos = Vector2.Zero;
        var previewKind = DropKind.None;

        // BeginDragDropTarget attaches to the most recently submitted item, which must still be the scene
        // rectangle above — not one of the overlay's buttons submitted below. Play Mode refuses drops: they
        // would otherwise create objects inside the running play clone.
        if (!state.IsPlaying && ImGui.BeginDragDropTarget())
        {
            bool delivered;
            if (Accept(DragDropPayloads.Texture, out delivered))
            {
                if (delivered) { droppedTexture = DragDropPayloads.CurrentPath; dropPos = ImGui.GetMousePos(); }
                else previewKind = DropKind.Sprite;
            }
            if (Accept(DragDropPayloads.Prefab, out delivered))
            {
                if (delivered) { droppedPrefab = DragDropPayloads.CurrentPath; dropPos = ImGui.GetMousePos(); }
                else previewKind = DropKind.Prefab;
            }
            if (Accept(DragDropPayloads.Audio, out delivered))
            {
                if (delivered) { droppedAudio = DragDropPayloads.CurrentPath; dropPos = ImGui.GetMousePos(); }
                else previewKind = DropKind.Audio;
            }
            ImGui.EndDragDropTarget();
        }

        // Drawn AFTER the drop target block above (see its comment).
        bool overOverlay = ViewportToolsOverlay.Draw(state, imageMin, imageMax);

        // "Hovering the scene" must exclude the tool palette floating over its corner, or a click on a tool
        // button would also fall through to ViewportSelector/GizmoSystem and select or deselect whatever
        // is behind it.
        bool hovered = imageHovered && !overOverlay;

        if (previewKind != DropKind.None && !overOverlay)
            DrawDropFeedback(drawList, imageMin, imageMax, previewKind);

        // ---- (3) Play Mode awareness ---------------------------------------------------------------------
        if (state.IsPlaying)
            DrawPlayModeFrame(drawList, imageMin, imageMax);

        ImGui.End();

        // What EditorApp will allocate for the next frame (it truncates to int; avail is already whole).
        _lastTargetSize = avail;

        return new ViewportResult
        {
            Size = avail,
            ImageScreenMin = imageMin,
            ImageScreenMax = imageMax,
            IsHovered = hovered,
            DrawList = drawList,
            DroppedTexturePath = droppedTexture,
            DroppedPrefabPath = droppedPrefab,
            DroppedAudioPath = droppedAudio,
            DropScreenPosition = dropPos,
            RequestedSceneSwitch = requestedSwitch,
        };
    }

    // ------------------------------------------------------------------ (1) scene picture

    /// <summary>Paints the scene texture 1:1 at the snapped origin. While the panel is being resized the
    /// texture is one frame behind the rectangle: instead of stretching it (which makes the whole scene
    /// swim and throws picking/gizmos off by several pixels) it is cropped or left top-left anchored with
    /// the uncovered strip filled by the panel background — target pixel N always sits exactly under
    /// screen pixel imageMin + N, so everything that maps through ImageScreenMin stays exact.</summary>
    private static void DrawScenePicture(ImDrawListPtr dl, IntPtr textureId, Vector2 min, Vector2 avail)
    {
        var target = _lastTargetSize.X >= 1f && _lastTargetSize.Y >= 1f ? _lastTargetSize : avail;
        var shown = Vector2.Min(avail, target);

        if (shown.X < avail.X || shown.Y < avail.Y)
        {
            uint bg = ImGui.ColorConvertFloat4ToU32(ImGui.GetStyle().Colors[(int)ImGuiCol.WindowBg]);
            dl.AddRectFilled(min, min + avail, bg);
        }

        if (textureId != IntPtr.Zero)
            dl.AddImage(textureId, min, min + shown, Vector2.Zero, shown / target);
    }

    private static Vector2 Floor(Vector2 v) => new(MathF.Floor(v.X), MathF.Floor(v.Y));

    // ------------------------------------------------------------------ (2) drop feedback

    private static unsafe bool Accept(string payloadType, out bool delivered)
    {
        delivered = false;
        var payload = ImGui.AcceptDragDropPayload(payloadType, PreviewFlags);
        if (payload.NativePtr == null) return false;
        delivered = payload.IsDelivery();
        return true;
    }

    /// <summary>While an asset is dragged over the scene: an accent frame, a crosshair at the exact spot the
    /// object will be created, and a short label — so the drop point is never a guess.</summary>
    private static void DrawDropFeedback(ImDrawListPtr dl, Vector2 min, Vector2 max, DropKind kind)
    {
        uint accent = ImGui.ColorConvertFloat4ToU32(ImGui.GetStyle().Colors[(int)ImGuiCol.CheckMark]);
        uint tint = ImGui.ColorConvertFloat4ToU32(ImGui.GetStyle().Colors[(int)ImGuiCol.CheckMark] with { W = 0.07f });
        uint shadow = ImGui.ColorConvertFloat4ToU32(new Vector4(0f, 0f, 0f, 0.75f));

        dl.PushClipRect(min, max, true);

        dl.AddRectFilled(min, max, tint);
        dl.AddRect(min + new Vector2(1f, 1f), max - new Vector2(1f, 1f), accent, 0f, ImDrawFlags.None, 2f);

        var m = ImGui.GetMousePos();
        m = new Vector2(MathF.Round(m.X), MathF.Round(m.Y));
        if (m.X >= min.X && m.X <= max.X && m.Y >= min.Y && m.Y <= max.Y)
        {
            const float arm = 9f, gap = 3f;
            foreach (var (c, t) in new[] { (shadow, 3f), (accent, 1f) })
            {
                dl.AddLine(new Vector2(m.X - arm, m.Y), new Vector2(m.X - gap, m.Y), c, t);
                dl.AddLine(new Vector2(m.X + gap, m.Y), new Vector2(m.X + arm, m.Y), c, t);
                dl.AddLine(new Vector2(m.X, m.Y - arm), new Vector2(m.X, m.Y - gap), c, t);
                dl.AddLine(new Vector2(m.X, m.Y + gap), new Vector2(m.X, m.Y + arm), c, t);
            }

            string name = DragDropPayloads.CurrentPath != null
                ? System.IO.Path.GetFileNameWithoutExtension(DragDropPayloads.CurrentPath)
                : "";
            string verb = kind switch
            {
                DropKind.Sprite => "Add sprite",
                DropKind.Prefab => "Instantiate",
                _ => "Add audio source",
            };
            string text = name.Length > 0 ? $"{verb}: {name}" : verb;

            var size = ImGui.CalcTextSize(text);
            var pad = new Vector2(6f, 3f);
            var pos = new Vector2(m.X + 14f, m.Y + 14f);
            // keep the label fully inside the scene rectangle, flipping to the other side of the cursor
            if (pos.X + size.X + pad.X * 2f > max.X) pos.X = m.X - 14f - size.X - pad.X * 2f;
            if (pos.Y + size.Y + pad.Y * 2f > max.Y) pos.Y = m.Y - 14f - size.Y - pad.Y * 2f;

            dl.AddRectFilled(pos, pos + size + pad * 2f, shadow);
            dl.AddText(pos + pad, accent, text);
        }

        dl.PopClipRect();
    }

    // ------------------------------------------------------------------ (3) play mode frame

    /// <summary>A green frame plus a "PLAYING" badge around the scene while Play Mode runs, the same cue
    /// other engines use, so nobody edits (or wonders why nothing sticks) while the play clone is live.
    /// Purely visual: it takes no input, and it is skipped for rectangles too small to hold the badge.</summary>
    private static void DrawPlayModeFrame(ImDrawListPtr dl, Vector2 min, Vector2 max)
    {
        uint green = ImGui.ColorConvertFloat4ToU32(new Vector4(0.30f, 0.78f, 0.45f, 1f));
        uint badgeFill = ImGui.ColorConvertFloat4ToU32(new Vector4(0.30f, 0.78f, 0.45f, 0.92f));
        uint badgeText = ImGui.ColorConvertFloat4ToU32(new Vector4(0.05f, 0.10f, 0.06f, 1f));

        dl.PushClipRect(min, max, true);
        dl.AddRect(min + new Vector2(1f, 1f), max - new Vector2(1f, 1f), green, 0f, ImDrawFlags.None, 2f);

        const string label = "PLAYING";
        var size = ImGui.CalcTextSize(label);
        var pad = new Vector2(8f, 3f);
        var plateSize = size + pad * 2f;
        if (max.X - min.X > plateSize.X + 24f && max.Y - min.Y > plateSize.Y + 24f)
        {
            var plateMin = new Vector2(max.X - 10f - plateSize.X, min.Y + 10f);
            dl.AddRectFilled(plateMin, plateMin + plateSize, badgeFill);
            dl.AddText(plateMin + pad, badgeText, label);
        }

        dl.PopClipRect();
    }

    // ------------------------------------------------------------------ scene tabs

    private const float TabStripHeight = 30f;

    /// <summary>The strip of scenes opened this session, drawn as flat editor tabs (like Phaser Editor's scene
    /// tabs) for quick manual switching: the active one is raised to the panel's lighter color with an amber
    /// underline, a "*" marks unsaved changes to it, and right-click → Close Tab removes a tab from the strip
    /// (this only removes the tab — it never touches the file, and never unloads the open scene).
    /// While Play Mode runs the whole strip is disabled: loading another scene then would replace the edit
    /// scene (and wipe the undo history) underneath the running play clone.</summary>
    private static string? DrawSceneTabs(EditorState state)
    {
        if (state.SceneTabs.Count == 0) return null;

        string? requestedSwitch = null;
        SceneTab? tabToClose = null;
        bool locked = state.IsPlaying;

        var style = ImGui.GetStyle();
        var raised = style.Colors[(int)ImGuiCol.FrameBg];
        var hover = style.Colors[(int)ImGuiCol.FrameBgHovered];
        var flat = new Vector4(raised.X, raised.Y, raised.Z, 0f);
        uint accent = ImGui.ColorConvertFloat4ToU32(style.Colors[(int)ImGuiCol.CheckMark]);

        ImGui.BeginChild("SceneTabs", new Vector2(0, TabStripHeight), ImGuiChildFlags.None, ImGuiWindowFlags.HorizontalScrollbar);
        for (int idx = 0; idx < state.SceneTabs.Count; idx++)
        {
            var tab = state.SceneTabs[idx];
            bool active = tab.Path == state.CurrentScenePath;
            if (idx > 0) ImGui.SameLine(0f, 2f);

            ImGui.PushID(idx);
            ImGui.PushStyleColor(ImGuiCol.Button, active ? raised : flat);
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hover);
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, hover);

            if (locked) ImGui.BeginDisabled();

            string label = active && state.IsDirty ? tab.Name + " *" : tab.Name;
            if (ImGui.Button(label) && !active && !locked) requestedSwitch = tab.Path;

            if (locked) ImGui.EndDisabled();
            ImGui.PopStyleColor(3);

            if (locked && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip("Stop Play Mode to switch scenes.");

            if (active)
            {
                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), new Vector2(max.X, max.Y), accent, 2f);
            }

            if (!locked && ImGui.BeginPopupContextItem())
            {
                if (ImGui.MenuItem("Close Tab")) tabToClose = tab;
                ImGui.EndPopup();
            }
            ImGui.PopID();
        }
        ImGui.EndChild();

        if (tabToClose != null) state.CloseSceneTab(tabToClose);
        return requestedSwitch;
    }
}