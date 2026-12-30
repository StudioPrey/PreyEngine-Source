using MyEngine.Editor;

// The Launcher calls this exe with the project's folder path as the first argument.
// If launched directly, fall back to a DefaultProject folder: the one beside the exe if a developer already has
// one, otherwise in the user's Documents (the install folder may not be writable).
string besideExe = Path.Combine(AppContext.BaseDirectory, "DefaultProject");
string projectPath = args.Length > 0 ? args[0]
    : Directory.Exists(besideExe) ? besideExe
    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PreyEngine", "DefaultProject");

Directory.CreateDirectory(projectPath);

using var editor = new EditorApp(projectPath);
editor.Run();
