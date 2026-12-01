namespace MyEngine.Editor.Build;

internal sealed class BuildOutput : IDisposable
{
    public string Destination { get; }
    public string Staging { get; }
    private readonly Action<string> _warn;

    public BuildOutput(string buildsRoot, string name, Action<string> warn)
    {
        _warn = warn;
        var root = Path.GetFullPath(buildsRoot);
        if (string.IsNullOrWhiteSpace(name.TrimEnd(' ', '.')) || Path.GetFileName(name) != name)
            throw new IOException("The build needs a valid game folder name.");
        Destination = Path.GetFullPath(Path.Combine(root, name));
        if (Path.GetDirectoryName(Destination) != root)
            throw new IOException("The output must be a direct child of Builds.");
        Directory.CreateDirectory(root);
        RejectLink(root);
        if (Directory.Exists(Destination)) RejectLink(Destination);
        Staging = Path.Combine(root, $".staging-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Staging);
    }

    public void Publish()
    {
        string? backup = null;
        if (Directory.Exists(Destination))
        {
            RejectLink(Destination);
            backup = Path.Combine(Path.GetDirectoryName(Destination)!, $".previous-{Guid.NewGuid():N}");
            Directory.Move(Destination, backup);
        }
        try { Directory.Move(Staging, Destination); }
        catch
        {
            if (backup != null)
            {
                try { Directory.Move(backup, Destination); }
                catch (IOException ex) { throw new IOException($"Could not restore the previous build. It is preserved at '{backup}'.", ex); }
                catch (UnauthorizedAccessException ex) { throw new IOException($"Could not restore the previous build. It is preserved at '{backup}'.", ex); }
            }
            throw;
        }
        if (backup != null) Clean(backup);
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"Refusing to replace a linked build directory: {path}");
    }

    private void Clean(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _warn($"Could not remove '{path}': {ex.Message}");
        }
    }

    public void Dispose() => Clean(Staging);
}
