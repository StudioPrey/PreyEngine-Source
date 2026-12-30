using Avalonia.Controls;
using Avalonia.Interactivity;
using MyEngine.Launcher.Services;
using MyEngine.Launcher.ViewModels;

namespace MyEngine.Launcher.Views;

public partial class EditorVersionsView : UserControl
{
    public EditorVersionsView()
    {
        InitializeComponent();
    }

    private async void OnBrowseClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var path = await FolderPicker.PickExecutableAsync(this, "Choose the editor",
            EditorExecutable.Names.Select(EditorExecutable.FileName).ToArray());
        if (path != null) vm.EditorVersions.NewExecutablePath = path;
    }
}
