using Avalonia.Controls;
using Avalonia.Interactivity;
using MyEngine.Launcher.ViewModels;

namespace MyEngine.Launcher.Views;

public partial class ProjectsView : UserControl
{
    public ProjectsView()
    {
        InitializeComponent();
    }

    private async void OnLocateClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm ||
            sender is not Button { DataContext: ProjectListItemViewModel item }) return;
        var folder = await FolderPicker.PickAsync(this, $"Locate {item.Name}");
        if (folder != null) vm.RelocateProject(item, folder);
    }

    private void OnClearSearch(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm) vm.SearchText = "";
        ProjectSearch.Focus();
    }

    /// <summary>"Open folder": pick an existing project folder and open it right away (the old
    /// "Add + Open" box, minus the typing).</summary>
    private async void OnOpenFolderClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel vm) return;

        var path = await FolderPicker.PickAsync(this, "Choose an existing project folder");
        if (path == null) return;

        vm.OpenExistingPath = path;
        vm.OpenExistingCommand.Execute(null);
    }
}
