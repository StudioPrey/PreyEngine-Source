namespace MyEngine.Core.SceneSystem;

/// <summary>
/// Moving between a game's scenes while it runs — the multi-scene counterpart of the single boot scene.
/// Deliberately free of any MonoGame type: it is plain bookkeeping (which scenes exist, which one is
/// running, which one was asked for next), so it can be used and tested without a window.
///
/// <para><b>For scripts:</b> <c>SceneManager.LoadScene("Level2")</c>, <c>SceneManager.LoadScene(1)</c>,
/// <c>SceneManager.LoadNextScene()</c> or <c>SceneManager.ReloadCurrentScene()</c>. A scene can be named by
/// its file name (<c>"Level2"</c>), by its path inside Assets (<c>"Scenes/Levels/Level2.scene"</c>) or by its
/// position in the Build Settings scene list (0 = the scene the game starts in). Only scenes that are in that
/// list can be loaded — the same rule in Play Mode and in a built game, so a script that works while testing
/// also works once exported.</para>
///
/// <para><b>When it happens:</b> a Load call never switches scenes in the middle of a script — it records the
/// request and returns. The host (the standalone Runtime, or the Editor's Play Mode) performs the switch right
/// after the current frame's update, so the scene that asked is never torn down underneath its own running code.
/// If several loads are requested in one frame, the last one wins.</para>
///
/// <para><b>For hosts:</b> call <see cref="Initialize"/> once at startup (and <see cref="Reset"/> when the game
/// stops), poll <see cref="TryTakePendingLoad"/> once per frame, and call <see cref="NotifySceneLoaded"/> after a
/// switch succeeded.</para>
/// </summary>
public static class SceneManager
{
    private const string SceneExtension = ".scene";

    private static string[] _scenes = Array.Empty<string>();
    private static string? _current;
    private static string? _pending;

    // ---------------------------------------------------------------- state (read by scripts)

    /// <summary>How many scenes the game contains (the Build Settings scene list).</summary>
    public static int SceneCount => _scenes.Length;

    /// <summary>Every scene in build order, as paths relative to Assets/ with '/' separators.</summary>
    public static IReadOnlyList<string> Scenes => _scenes;

    /// <summary>The running scene's path relative to Assets/ (e.g. "Scenes/Main.scene"), or null before the first scene loaded.</summary>
    public static string? CurrentScenePath => _current;

    /// <summary>The running scene's file name without folders or extension (e.g. "Main"); empty before the first scene loaded.</summary>
    public static string CurrentSceneName => _current == null ? "" : Path.GetFileNameWithoutExtension(_current);

    /// <summary>The running scene's position in the scene list, or -1 when it is not in the list (Play Mode on a scene that was never added).</summary>
    public static int CurrentBuildIndex => _current == null ? -1 : IndexOfPath(_current);

    /// <summary>True when the running scene is in the list and is not the last one — i.e. <see cref="LoadNextScene"/> has somewhere to go.</summary>
    public static bool HasNextScene
    {
        get
        {
            int index = CurrentBuildIndex;
            return index >= 0 && index + 1 < _scenes.Length;
        }
    }

    /// <summary>True while a requested switch has not been carried out yet.</summary>
    public static bool HasPendingLoad => _pending != null;

    /// <summary>Why the most recent request was refused (unknown scene, ambiguous name, ...), or null if it was accepted.</summary>
    public static string? LastError { get; private set; }

    /// <summary>Optional sink for refused requests. The host points it at its log (the Editor's Console, the
    /// Runtime's log file) so a typo in a scene name is visible instead of silently doing nothing.</summary>
    public static Action<string>? ErrorLogger { get; set; }

    // ---------------------------------------------------------------- requests (called by scripts)

    /// <summary>Asks for the scene called <paramref name="nameOrPath"/> to be loaded after this frame. Returns
    /// false (and sets <see cref="LastError"/>) when no scene in the list matches, or when the name matches
    /// several scenes in different folders — use the path or the index to be exact then.</summary>
    public static bool LoadScene(string nameOrPath)
    {
        if (!TryResolve(nameOrPath, out int index, out string? error)) return Fail(error!);
        return Request(_scenes[index]);
    }

    /// <summary>Asks for the scene at <paramref name="buildIndex"/> (0 = the first scene of the list) to be loaded after this frame.</summary>
    public static bool LoadScene(int buildIndex)
    {
        if (buildIndex < 0 || buildIndex >= _scenes.Length)
            return Fail($"There is no scene with build index {buildIndex}. The game has {_scenes.Length} scene(s) (valid indexes: 0 to {Math.Max(0, _scenes.Length - 1)}).");
        return Request(_scenes[buildIndex]);
    }

    /// <summary>Loads the scene after the running one in the list. Returns false when the running scene is the
    /// last one (nothing happens, and that is not treated as an error — check <see cref="HasNextScene"/> to decide
    /// what a finished game should do), or when the running scene is not in the list at all.</summary>
    public static bool LoadNextScene()
    {
        int index = CurrentBuildIndex;
        if (index < 0)
            return Fail("The running scene is not in the Build Settings scene list, so it has no next scene.");
        if (index + 1 >= _scenes.Length) return false;
        return Request(_scenes[index + 1]);
    }

    /// <summary>Loads the scene before the running one in the list. Returns false at the first scene, or when the running scene is not in the list.</summary>
    public static bool LoadPreviousScene()
    {
        int index = CurrentBuildIndex;
        if (index < 0)
            return Fail("The running scene is not in the Build Settings scene list, so it has no previous scene.");
        if (index == 0) return false;
        return Request(_scenes[index - 1]);
    }

    /// <summary>Starts the running scene over from its saved state (all objects recreated, scripts run Awake/Start again).</summary>
    public static bool ReloadCurrentScene()
    {
        if (_current == null) return Fail("No scene is running, so there is nothing to reload.");
        return Request(_current);
    }

    /// <summary>The scene's position in the list for a name or path, or -1 if there is no single match.</summary>
    public static int GetBuildIndex(string nameOrPath) => TryResolve(nameOrPath, out int index, out _) ? index : -1;

    /// <summary>The path of the scene at <paramref name="buildIndex"/>, or null when the index is out of range.</summary>
    public static string? GetScenePath(int buildIndex) => buildIndex >= 0 && buildIndex < _scenes.Length ? _scenes[buildIndex] : null;

    // ---------------------------------------------------------------- host API

    /// <summary>Sets the scene list and which scene is running. Entries are normalized (see
    /// <see cref="NormalizePath"/>); empty ones and duplicates (ignoring case) are dropped. Any request still
    /// pending from an earlier session is discarded.</summary>
    public static void Initialize(IEnumerable<string> scenePaths, string? currentScenePath)
    {
        var list = new List<string>();
        foreach (var path in scenePaths)
        {
            var normalized = NormalizePath(path);
            if (normalized.Length == 0) continue;
            if (list.Exists(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(normalized);
        }

        _scenes = list.ToArray();
        var current = NormalizePath(currentScenePath);
        _current = current.Length == 0 ? null : current;
        _pending = null;
        LastError = null;
    }

    /// <summary>Forgets everything (scene list, running scene, pending request). Hosts call this when the game stops.</summary>
    public static void Reset()
    {
        _scenes = Array.Empty<string>();
        _current = null;
        _pending = null;
        LastError = null;
    }

    /// <summary>Returns the scene a script asked for (path relative to Assets/) and clears the request.
    /// False when nothing was requested this frame.</summary>
    public static bool TryTakePendingLoad(out string scenePath)
    {
        if (_pending == null)
        {
            scenePath = "";
            return false;
        }
        scenePath = _pending;
        _pending = null;
        return true;
    }

    /// <summary>Records that <paramref name="scenePath"/> is now the running scene. Call after a switch succeeded.</summary>
    public static void NotifySceneLoaded(string scenePath)
    {
        var normalized = NormalizePath(scenePath);
        _current = normalized.Length == 0 ? null : normalized;
    }

    // ---------------------------------------------------------------- paths

    /// <summary>The one canonical spelling used everywhere a scene is identified: relative to Assets/, '/' as the
    /// separator, no leading "./" or "/", and no "Assets/" prefix. "Assets\Scenes\Main.scene" and
    /// "./Scenes/Main.scene" both become "Scenes/Main.scene". Null or blank gives "".</summary>
    public static string NormalizePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";

        var parts = path.Trim().Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var kept = new List<string>(parts.Length);
        foreach (var part in parts)
        {
            if (part == ".") continue;
            kept.Add(part);
        }
        if (kept.Count > 1 && string.Equals(kept[0], "Assets", StringComparison.OrdinalIgnoreCase))
            kept.RemoveAt(0);
        return string.Join('/', kept);
    }

    // ---------------------------------------------------------------- internals

    private static bool Request(string scenePath)
    {
        _pending = scenePath;
        LastError = null;
        return true;
    }

    private static bool Fail(string message)
    {
        LastError = message;
        ErrorLogger?.Invoke(message);
        return false;
    }

    private static int IndexOfPath(string normalizedPath)
    {
        for (int i = 0; i < _scenes.Length; i++)
            if (string.Equals(_scenes[i], normalizedPath, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>Matches a name or path against the list: exact path first (with or without the ".scene"
    /// extension), then file name. A file name shared by several scenes is refused rather than guessed.</summary>
    private static bool TryResolve(string? nameOrPath, out int index, out string? error)
    {
        index = -1;
        error = null;

        var normalized = NormalizePath(nameOrPath);
        if (normalized.Length == 0)
        {
            error = "A scene name was expected but it was empty.";
            return false;
        }

        if ((index = IndexOfPath(normalized)) >= 0) return true;
        if (!normalized.EndsWith(SceneExtension, StringComparison.OrdinalIgnoreCase) &&
            (index = IndexOfPath(normalized + SceneExtension)) >= 0) return true;

        // A bare name (no folders): compare against every scene's file name.
        if (normalized.IndexOf('/') < 0)
        {
            var wanted = normalized.EndsWith(SceneExtension, StringComparison.OrdinalIgnoreCase)
                ? normalized[..^SceneExtension.Length]
                : normalized;

            int found = -1, matches = 0;
            for (int i = 0; i < _scenes.Length; i++)
            {
                if (!string.Equals(Path.GetFileNameWithoutExtension(_scenes[i]), wanted, StringComparison.OrdinalIgnoreCase)) continue;
                found = i;
                matches++;
            }

            if (matches == 1)
            {
                index = found;
                return true;
            }
            if (matches > 1)
            {
                error = $"The scene name '{nameOrPath}' matches {matches} scenes in different folders. Use the full path (e.g. '{_scenes[found]}') or the build index.";
                return false;
            }
        }

        error = _scenes.Length == 0
            ? $"Cannot load scene '{nameOrPath}': the game's scene list is empty."
            : $"Scene '{nameOrPath}' is not in the Build Settings scene list. Add it in File > Build Settings. Scenes in the list: {string.Join(", ", _scenes)}.";
        return false;
    }
}
