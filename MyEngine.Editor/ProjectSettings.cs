using System.Text.Json;

namespace MyEngine.Editor;

/// <summary>
/// Small per-project editor state that isn't part of the game itself — stored at the project root
/// (sibling to Assets/), not inside Assets/, since it's editor/build bookkeeping rather than a game asset
/// a build should ship. This covers two things: which scene was open last (pure editor convenience), and
/// the Build Settings a "File > Build" uses to produce a standalone game (name, version, icon, window size).
/// </summary>
public sealed class ProjectSettings
{
    /// <summary>Path to the last-opened scene, relative to the project root (e.g. "Assets/Scenes/Main.scene"). Null if none yet.</summary>
    public string? LastOpenedScenePath { get; set; }

    // ---------------------------------------------------------------- build settings

    public string GameName { get; set; } = "MyGame";
    public string GameVersion { get; set; } = "1.0.0";

    /// <summary>Path to a custom .ico file, relative to the project root. Empty means "use MyEngine's
    /// bundled default icon" rather than pointing at a file that may not exist.</summary>
    public string IconPath { get; set; } = "";

    /// <summary>The scenes the built game contains, in order, relative to Assets/ (e.g. "Scenes/Main.scene").
    /// The FIRST one is the scene the game starts in; the rest can be reached with SceneManager.LoadScene /
    /// LoadNextScene. Only these scenes are shipped, and only these can be loaded — in Play Mode as well, so what
    /// works while testing works in the export. Empty = single-scene mode: see <see cref="BootScenePath"/>.</summary>
    public List<string> BuildScenes { get; set; } = new();

    /// <summary>Single-scene mode only (used when <see cref="BuildScenes"/> is empty): the scene to boot into,
    /// relative to Assets/. Empty means "use whichever scene is open when Build is run" — resolved at build time,
    /// not stored as a stale default. Ignored as soon as <see cref="BuildScenes"/> has entries.</summary>
    public string BootScenePath { get; set; } = "";

    public int WindowWidth { get; set; } = 1280;
    public int WindowHeight { get; set; } = 720;
    public bool Fullscreen { get; set; }

    /// <summary>Let the player resize the game window by dragging its edges.</summary>
    public bool Resizable { get; set; }

    /// <summary>Wait for the monitor's refresh before showing each frame (prevents screen tearing).</summary>
    public bool VSync { get; set; } = true;

    /// <summary>Frame rate the built game runs at. 60 matches Play Mode in the Editor.</summary>
    public int TargetFps { get; set; } = MyEngine.Core.GameManifest.DefaultTargetFps;

    /// <summary>Show the "PreyEngine" splash when the built game starts. On by default: it credits the engine the
    /// game was made with. The engine is open source, so this is a setting rather than something enforced — but
    /// the engine's license notices (Notices/ folder) are shipped with every build whatever it is set to.</summary>
    public bool ShowEngineSplash { get; set; } = true;

    /// <summary>Shown as the executable's "Company" in Windows file properties. Empty = the game's name.</summary>
    public string CompanyName { get; set; } = "";

    /// <summary>Shown as the executable's "Copyright" in Windows file properties, e.g. "Copyright (c) 2026 My Studio".
    /// Empty = no copyright line.</summary>
    public string Copyright { get; set; } = "";

    /// <summary>An independent copy, for handing to the build's background thread: the Build Settings window
    /// can still be open (and editing the scene list) while a build reads its settings, and a list changed
    /// mid-read would make the build fail in an unpredictable way.</summary>
    public ProjectSettings Clone()
    {
        var copy = (ProjectSettings)MemberwiseClone();
        copy.BuildScenes = new List<string>(BuildScenes ?? new List<string>());
        return copy;
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static string GetFilePath(string projectPath) => Path.Combine(projectPath, "ProjectSettings.json");

    public static ProjectSettings Load(string projectPath)
    {
        try
        {
            var path = GetFilePath(projectPath);
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<ProjectSettings>(File.ReadAllText(path), Options);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            // corrupt or unreadable settings file — fall through to a fresh one rather than block startup
        }
        return new ProjectSettings();
    }

    public void Save(string projectPath)
    {
        try
        {
            File.WriteAllText(GetFilePath(projectPath), JsonSerializer.Serialize(this, Options));
        }
        catch
        {
            // best-effort — losing "last opened scene" bookkeeping isn't worth crashing the editor over
        }
    }
}
