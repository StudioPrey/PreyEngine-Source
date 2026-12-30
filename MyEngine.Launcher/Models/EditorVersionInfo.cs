using System.Text.Json.Serialization;

namespace MyEngine.Launcher.Models;

/// <summary>One installed build of the Editor, identified by its executable. Everything it needs sits beside it.</summary>
public sealed class EditorVersionInfo
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "Untitled Version";

    /// <summary>Full path of the Editor executable the user picked.</summary>
    public string ExecutablePath { get; set; } = "";

    /// <summary>Written by launchers before LTS 1.6, which stored a folder. Read once to migrate, then left null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? FolderPath { get; set; }

    public bool IsDefault { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public string WorkingDirectory => System.IO.Path.GetDirectoryName(ExecutablePath) ?? "";

    [JsonIgnore]
    public bool IsValid => System.IO.File.Exists(ExecutablePath);
}
