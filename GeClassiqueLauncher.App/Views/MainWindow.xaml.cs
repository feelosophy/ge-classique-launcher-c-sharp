using System.Net.Http;
using System.Windows;
using GeClassiqueLauncher.App.Services;
using GeClassiqueLauncher.App.ViewModels;

namespace GeClassiqueLauncher.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        var configManager = new ConfigManager();
        var stateManager = new StateManager(configManager);
        var downloader = new Downloader(new HttpClient { Timeout = Timeout.InfiniteTimeSpan });
        var toolRunner = new ToolRunner(configManager);
        var patchApplier = new PatchApplier(toolRunner);
        var gameLauncher = new GameLauncher(configManager);
        var updateOrchestrator = new UpdateOrchestrator(configManager, stateManager, downloader, patchApplier, gameLauncher);

        _viewModel = new MainViewModel(configManager, updateOrchestrator, gameLauncher);
        DataContext = _viewModel;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Launcher initialization failed: {ex.Message}",
                "Launcher Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
