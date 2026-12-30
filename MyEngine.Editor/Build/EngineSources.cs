namespace MyEngine.Editor.Build;

/// <summary>Finds the engine's own source projects, which building a game needs. Nothing here depends on where
/// the user unpacked the Editor: only the folder and project names below, which the engine defines, are fixed.</summary>
public static class EngineSources
{
    /// <summary>The folder a packaged Editor keeps the engine sources in.</summary>
    public const string CoreFolderName = "Core";

    private const string LegacyFolderName = "src"; // source checkouts laid out as src/MyEngine.*

    /// <summary>The projects an exported game is compiled from.</summary>
    public static readonly IReadOnlyList<string> RequiredProjects =
        new[] { "MyEngine.Core", "MyEngine.Runtime", "MyEngine.UI.MonoGame" };

    /// <summary>Walks up from <paramref name="startDirectory"/>. At each level it accepts the folder itself (projects
    /// next to the Editor, or a source checkout), then its <c>Core</c> folder, then <c>src</c>. Null if none has all
    /// of <see cref="RequiredProjects"/>.</summary>
    public static string? Find(string startDirectory)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir != null; dir = dir.Parent)
        {
            if (IsComplete(dir.FullName)) return dir.FullName;

            var packaged = Path.Combine(dir.FullName, CoreFolderName);
            if (IsComplete(packaged)) return packaged;

            var legacy = Path.Combine(dir.FullName, LegacyFolderName);
            if (IsComplete(legacy)) return legacy;
        }
        return null;
    }

    /// <summary>Path of the Runtime project inside a folder returned by <see cref="Find"/>.</summary>
    public static string RuntimeProject(string root) => ProjectFile(root, "MyEngine.Runtime");

    private static bool IsComplete(string root) => RequiredProjects.All(name => File.Exists(ProjectFile(root, name)));

    private static string ProjectFile(string root, string name) => Path.Combine(root, name, name + ".csproj");
}
