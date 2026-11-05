using System.Text.Json;
using MyEngine.Core.SceneSystem;

namespace MyEngine.Editor.Build;

/// <summary>What a build will contain, as far as scenes go — worked out and checked BEFORE anything is
/// published, so a bad scene list fails in a second with a clear message instead of after a minute of
/// `dotnet publish`.</summary>
public sealed class BuildScenePlan
{
    /// <summary>The scenes to ship, in build order, relative to Assets/ with '/' separators. Index 0 is the boot scene.</summary>
    public IReadOnlyList<string> Scenes { get; init; } = Array.Empty<string>();

    public string BootScene => Scenes.Count > 0 ? Scenes[0] : "";

    /// <summary>True when the project defines its own scene list; false in single-scene mode (see
    /// <see cref="ProjectSettings.BuildScenes"/>), where every scene file under Assets still ships as before.</summary>
    public bool IsExplicit { get; init; }

    /// <summary>Problems that make the build impossible (a listed scene is missing, a file is not a scene, ...). Every one is listed, not just the first.</summary>
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    /// <summary>Things worth knowing that don't stop the build (a scene refers to a missing asset, two scenes share a name, ...).</summary>
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    public bool IsValid => Errors.Count == 0 && Scenes.Count > 0;
}

/// <summary>
/// The Build Settings scene list: cleaning it up, validating it against the project on disk, and the small
/// list operations the settings window needs. Pure file-system/JSON logic with no ImGui or MonoGame, so it is
/// tested directly against temp folders, like the other Build classes.
///
/// <para>Validation reads each scene as JSON only — it does not construct the scene — so it is safe on the
/// build's background thread and cannot be affected by which scripts happen to be compiled at that moment.</para>
/// </summary>
public static class BuildSceneList
{
    private const string SceneExtension = ".scene";
    private const int MaxMissingAssetsListedPerScene = 5;

    /// <summary>Normalizes every entry (see <see cref="SceneManager.NormalizePath"/>), drops empty ones and
    /// duplicates (ignoring case), and keeps the order.</summary>
    public static List<string> Clean(IEnumerable<string>? entries)
    {
        var result = new List<string>();
        if (entries == null) return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var normalized = SceneManager.NormalizePath(entry);
            if (normalized.Length > 0 && seen.Add(normalized)) result.Add(normalized);
        }
        return result;
    }

    /// <summary>Every .scene file under Assets/, as normalized paths relative to it, sorted by name — what the
    /// "Add scene" picker offers.</summary>
    public static List<string> FindProjectScenes(string assetsRoot)
    {
        var result = new List<string>();
        if (!Directory.Exists(assetsRoot)) return result;

        foreach (var file in Directory.EnumerateFiles(assetsRoot, "*" + SceneExtension, SearchOption.AllDirectories))
        {
            var relative = SceneManager.NormalizePath(Path.GetRelativePath(assetsRoot, file));
            if (relative.Length > 0) result.Add(relative);
        }
        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    /// <summary>The list entry for a scene file given by its absolute path, or null when the file is not inside Assets/.</summary>
    public static string? ToListEntry(string assetsRoot, string absoluteScenePath)
    {
        var relative = Path.GetRelativePath(assetsRoot, absoluteScenePath);
        if (relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative)) return null;
        var normalized = SceneManager.NormalizePath(relative);
        return normalized.Length == 0 ? null : normalized;
    }

    /// <summary>True when the listed scene's file exists under Assets/ (used to mark stale entries in the settings window).</summary>
    public static bool Exists(string assetsRoot, string entry)
    {
        var normalized = SceneManager.NormalizePath(entry);
        if (normalized.Length == 0 || normalized.Split('/').Contains("..")) return false;
        return File.Exists(Path.Combine(assetsRoot, normalized));
    }

    /// <summary>Moves the entry at <paramref name="index"/> by <paramref name="delta"/> places (-1 = earlier),
    /// stopping at the ends. Returns false if nothing moved.</summary>
    public static bool Move(List<string> list, int index, int delta)
    {
        int target = index + delta;
        if (index < 0 || index >= list.Count || target < 0 || target >= list.Count || target == index) return false;
        (list[index], list[target]) = (list[target], list[index]);
        return true;
    }

    /// <summary>Works out and validates what the build will contain. With an explicit
    /// <see cref="ProjectSettings.BuildScenes"/> list that list is used as is; otherwise the single boot scene is
    /// resolved the way builds always did (the Boot Scene setting, else the last-opened scene).</summary>
    public static BuildScenePlan Plan(string projectPath, string assetsRoot, ProjectSettings settings)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var scenes = Clean(settings.BuildScenes);
        bool isExplicit = scenes.Count > 0;

        if (!isExplicit)
        {
            var legacy = ResolveSingleBootScene(projectPath, assetsRoot, settings);
            if (legacy == null)
            {
                errors.Add("No scene is set to be built and no scene is currently open. Add scenes in File > Build Settings, or open a scene first.");
                return new BuildScenePlan { Errors = errors };
            }
            scenes.Add(legacy);
        }
        else
        {
            var legacyBoot = SceneManager.NormalizePath(settings.BootScenePath);
            if (legacyBoot.Length > 0 && !string.Equals(legacyBoot, scenes[0], StringComparison.OrdinalIgnoreCase))
                warnings.Add($"The 'Boot Scene' setting ('{legacyBoot}') is ignored because the build has a scene list: the game starts in its first scene, '{scenes[0]}'.");
        }

        foreach (var scene in scenes)
            ValidateScene(assetsRoot, scene, errors, warnings);

        // Two scenes with the same file name in different folders can still be loaded by path or index, but a
        // script that says LoadScene("Level1") would have to guess — SceneManager refuses to, so say so now.
        foreach (var group in scenes.GroupBy(s => Path.GetFileNameWithoutExtension(s), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
            warnings.Add($"Scenes {string.Join(" and ", group.Select(s => $"'{s}'"))} share the name '{group.Key}', so SceneManager.LoadScene(\"{group.Key}\") cannot tell them apart. Load them by full path or build index, or rename one.");

        return new BuildScenePlan { Scenes = scenes, IsExplicit = isExplicit, Errors = errors, Warnings = warnings };
    }

    /// <summary>The scene a single-scene build boots into: the Boot Scene setting when set, otherwise the
    /// last-opened scene (stored relative to the project root, so re-based onto Assets/). Null if neither exists.</summary>
    private static string? ResolveSingleBootScene(string projectPath, string assetsRoot, ProjectSettings settings)
    {
        var configured = SceneManager.NormalizePath(settings.BootScenePath);
        if (configured.Length > 0) return configured;

        if (!string.IsNullOrWhiteSpace(settings.LastOpenedScenePath))
        {
            var full = Path.Combine(projectPath, settings.LastOpenedScenePath);
            var relative = Path.GetRelativePath(assetsRoot, full);
            // Outside Assets/ the relative path starts with ".." — kept as is so ValidateScene reports it by name.
            return SceneManager.NormalizePath(relative);
        }
        return null;
    }

    private static void ValidateScene(string assetsRoot, string scene, List<string> errors, List<string> warnings)
    {
        if (!scene.EndsWith(SceneExtension, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"'{scene}' is not a scene file (scene files end in {SceneExtension}).");
            return;
        }
        if (scene.Split('/').Contains("..") || Path.IsPathRooted(scene))
        {
            errors.Add($"'{scene}' is outside the project's Assets folder, so it cannot be built.");
            return;
        }

        var fullPath = Path.Combine(assetsRoot, scene);
        if (!File.Exists(fullPath))
        {
            errors.Add($"Scene not found on disk: Assets/{scene}");
            return;
        }

        InspectSceneFile(assetsRoot, scene, fullPath, errors, warnings);
    }

    /// <summary>Reads the scene file as JSON: it must parse, and every asset path it mentions (any string
    /// property whose name ends in "Path" — TexturePath, ClipPath, SheetTexturePath, ...) should exist.
    /// Unreadable or malformed means the shipped game could not load the scene, so that is an error; a
    /// missing asset only leaves a sprite blank or a sound silent, so that is a warning.</summary>
    private static void InspectSceneFile(string assetsRoot, string scene, string fullPath, List<string> errors, List<string> warnings)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(fullPath));
        }
        catch (JsonException ex)
        {
            errors.Add($"Assets/{scene} is not a valid scene file: {FirstLine(ex.Message)}");
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add($"Assets/{scene} could not be read: {ex.Message}");
            return;
        }

        using (document)
        {
            var referenced = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectAssetPaths(document.RootElement, referenced, seen);

            var missing = referenced.Where(path => !AssetExists(assetsRoot, path)).ToList();
            foreach (var path in missing.Take(MaxMissingAssetsListedPerScene))
                warnings.Add($"Scene '{scene}' refers to an asset that does not exist: {path}");
            if (missing.Count > MaxMissingAssetsListedPerScene)
                warnings.Add($"Scene '{scene}' refers to {missing.Count - MaxMissingAssetsListedPerScene} more missing asset(s).");
        }
    }

    private static void CollectAssetPaths(JsonElement element, List<string> into, HashSet<string> seen)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    // SourcePrefabPath is only the editor's "which prefab was this made from" link (it may even be an
                    // absolute path on the author's machine); nothing at run time reads it, so it is not checked.
                    if (property.Name == "SourcePrefabPath") continue;

                    if (property.Value.ValueKind == JsonValueKind.String && property.Name.EndsWith("Path", StringComparison.Ordinal))
                    {
                        var value = SceneManager.NormalizePath(property.Value.GetString());
                        if (value.Length > 0 && seen.Add(value)) into.Add(value);
                    }
                    else
                    {
                        CollectAssetPaths(property.Value, into, seen);
                    }
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectAssetPaths(item, into, seen);
                break;
        }
    }

    private static bool AssetExists(string assetsRoot, string relativePath)
    {
        if (relativePath.Split('/').Contains("..") || Path.IsPathRooted(relativePath)) return false;
        return File.Exists(Path.Combine(assetsRoot, relativePath));
    }

    private static string FirstLine(string text)
    {
        int newline = text.IndexOfAny(new[] { '\r', '\n' });
        return newline < 0 ? text : text[..newline];
    }
}
