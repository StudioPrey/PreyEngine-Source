namespace MyEngine.Launcher.Services;

/// <summary>The one place that knows what an Editor executable is called.</summary>
public static class EditorExecutable
{
    /// <summary>Accepted names, without extension, in order of preference.</summary>
    public static readonly IReadOnlyList<string> Names = new[] { "PreyEditor", "PreyStudio", "MyEngine" };

    // What the Editor was called before LTS 1.6. Only used to keep already registered versions working.
    private const string LegacyName = "MyEngine.Editor";

    /// <summary>File name on this operating system.</summary>
    public static string FileName(string name) => OperatingSystem.IsWindows() ? name + ".exe" : name;

    /// <summary>True when the file at <paramref name="path"/> has one of the accepted names.</summary>
    public static bool IsAccepted(string path) => Names.Any(name => Matches(path, name));

    /// <summary>True for an Editor registered by an older launcher.</summary>
    public static bool IsLegacy(string path) => Matches(path, LegacyName);

    /// <summary>The Editor executable directly inside <paramref name="folder"/>, or null.</summary>
    public static string? FindIn(string folder, bool includeLegacy = false)
    {
        var names = includeLegacy ? Names.Append(LegacyName) : Names;
        return names.Select(name => Path.Combine(folder, FileName(name))).FirstOrDefault(File.Exists);
    }

    /// <summary>Looks for an Editor near <paramref name="startDirectory"/>: in it and in every parent, including
    /// their <c>PreyEditor</c> / <c>Editor</c> folders and a source checkout's build output.</summary>
    public static string? Discover(string startDirectory)
    {
        for (var dir = new DirectoryInfo(startDirectory); dir != null; dir = dir.Parent)
        {
            var candidates = new[]
            {
                dir.FullName,
                Path.Combine(dir.FullName, "PreyEditor"),
                Path.Combine(dir.FullName, "Editor"),
                Path.Combine(dir.FullName, "MyEngine.Editor", "bin", "Debug", "net8.0"),
                Path.Combine(dir.FullName, "MyEngine.Editor", "bin", "Release", "net8.0"),
            };
            var found = candidates.Select(candidate => FindIn(candidate)).FirstOrDefault(path => path != null);
            if (found != null) return found;
        }
        return null;
    }

    private static bool Matches(string path, string name) =>
        string.Equals(Path.GetFileName(path), FileName(name), StringComparison.OrdinalIgnoreCase);
}
