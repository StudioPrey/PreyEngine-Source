using MyEngine.Core.SceneSystem;
using Xunit;

namespace MyEngine.Tests;

public class SceneManagerTests : IDisposable
{
    private static readonly string[] Scenes = { "Scenes/Main.scene", "Scenes/Levels/Level2.scene", "Scenes/Levels/Level3.scene" };

    public SceneManagerTests()
    {
        SceneManager.Reset();
        SceneManager.ErrorLogger = null;
    }

    public void Dispose()
    {
        SceneManager.Reset();
        SceneManager.ErrorLogger = null;
    }

    [Theory]
    [InlineData("Assets\\Scenes\\Main.scene", "Scenes/Main.scene")]
    [InlineData("Assets/Scenes/Main.scene", "Scenes/Main.scene")]
    [InlineData("./Scenes//Main.scene", "Scenes/Main.scene")]
    [InlineData("  Scenes/Main.scene  ", "Scenes/Main.scene")]
    [InlineData("Assets", "Assets")]
    [InlineData("", "")]
    public void NormalizePath_ProducesForwardSlashPathsWithoutAssetsPrefix(string input, string expected) =>
        Assert.Equal(expected, SceneManager.NormalizePath(input));

    [Theory]
    [InlineData("Main", 0)]
    [InlineData("level2", 1)]
    [InlineData("Scenes/Levels/Level3.scene", 2)]
    [InlineData("Assets/Scenes/Main.scene", 0)]
    [InlineData("Nope", -1)]
    public void GetBuildIndex_ResolvesNamesAndPathsCaseInsensitively(string query, int expected)
    {
        SceneManager.Initialize(Scenes, Scenes[0]);

        Assert.Equal(expected, SceneManager.GetBuildIndex(query));
    }

    [Fact]
    public void Initialize_DropsEmptyAndDuplicatePaths()
    {
        SceneManager.Initialize(new[] { "A.scene", "", "a.scene", "Assets/B.scene" }, "A.scene");

        Assert.Equal(new[] { "A.scene", "B.scene" }, SceneManager.Scenes.ToArray());
    }

    [Fact]
    public void LoadScene_UnknownSceneFailsWithAnErrorAndQueuesNothing()
    {
        var logged = new List<string>();
        SceneManager.ErrorLogger = logged.Add;
        SceneManager.Initialize(Scenes, Scenes[0]);

        Assert.False(SceneManager.LoadScene("Nope"));

        Assert.NotNull(SceneManager.LastError);
        Assert.Single(logged);
        Assert.False(SceneManager.HasPendingLoad);
    }

    [Fact]
    public void LoadScene_AmbiguousNameFailsInsteadOfPickingOne()
    {
        SceneManager.Initialize(new[] { "A/Level.scene", "B/Level.scene" }, "A/Level.scene");

        Assert.False(SceneManager.LoadScene("Level"));
        Assert.True(SceneManager.LoadScene("B/Level.scene"));
    }

    [Fact]
    public void LoadScene_LastRequestInAFrameWins()
    {
        SceneManager.Initialize(Scenes, Scenes[0]);

        SceneManager.LoadScene(1);
        SceneManager.LoadScene(2);

        Assert.True(SceneManager.TryTakePendingLoad(out var path));
        Assert.Equal(Scenes[2], path);
        Assert.False(SceneManager.TryTakePendingLoad(out _));
    }

    [Fact]
    public void LoadNextScene_StopsAtTheLastScene()
    {
        SceneManager.Initialize(Scenes, Scenes[2]);

        Assert.False(SceneManager.HasNextScene);
        Assert.False(SceneManager.LoadNextScene());
        Assert.False(SceneManager.HasPendingLoad);
    }

    [Fact]
    public void NotifySceneLoaded_UpdatesTheCurrentScene()
    {
        SceneManager.Initialize(Scenes, Scenes[0]);

        SceneManager.NotifySceneLoaded("Assets\\Scenes\\Levels\\Level2.scene");

        Assert.Equal(1, SceneManager.CurrentBuildIndex);
        Assert.Equal("Level2", SceneManager.CurrentSceneName);
        Assert.True(SceneManager.HasNextScene);
    }
}
