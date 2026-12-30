using MyEngine.Editor.Build;
using MyEngine.Launcher.Services;
using Xunit;

namespace MyEngine.Tests;

public class PathTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("prey-paths").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static void CreateSources(string folder)
    {
        foreach (var project in EngineSources.RequiredProjects)
        {
            Directory.CreateDirectory(Path.Combine(folder, project));
            File.WriteAllText(Path.Combine(folder, project, project + ".csproj"), "<Project />");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("Core")]
    [InlineData("src")]
    public void EngineSources_FoundBesideTheEditorOrInACoreFolder(string subfolder)
    {
        var expected = Path.Combine(_root, subfolder).TrimEnd(Path.DirectorySeparatorChar);
        CreateSources(expected);
        var editorFolder = Directory.CreateDirectory(Path.Combine(_root, "bin", "net8.0")).FullName;

        Assert.Equal(expected, EngineSources.Find(editorFolder));
    }

    [Fact]
    public void EngineSources_AnIncompleteSetIsNotAccepted()
    {
        Directory.CreateDirectory(Path.Combine(_root, "MyEngine.Runtime"));
        File.WriteAllText(Path.Combine(_root, "MyEngine.Runtime", "MyEngine.Runtime.csproj"), "<Project />");

        Assert.Null(EngineSources.Find(_root));
    }

    [Theory]
    [InlineData("PreyEditor", true)]
    [InlineData("PreyStudio", true)]
    [InlineData("MyEngine", true)]
    [InlineData("MyEngine.Editor", false)]
    [InlineData("notepad", false)]
    public void EditorExecutable_AcceptsOnlyTheEditorNames(string name, bool accepted) =>
        Assert.Equal(accepted, EditorExecutable.IsAccepted(Path.Combine(_root, EditorExecutable.FileName(name))));

    [Fact]
    public void EditorExecutable_DiscoversAnEditorInASiblingFolder()
    {
        var editor = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "PreyEditor")).FullName,
            EditorExecutable.FileName("PreyEditor"));
        File.WriteAllText(editor, "");
        var launcher = Directory.CreateDirectory(Path.Combine(_root, "Launcher")).FullName;

        Assert.Equal(editor, EditorExecutable.Discover(launcher));
    }
}
