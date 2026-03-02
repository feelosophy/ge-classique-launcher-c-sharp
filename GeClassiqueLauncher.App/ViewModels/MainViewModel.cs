using System.Collections.ObjectModel;
using System.Windows;
using GeClassiqueLauncher.App.Infrastructure;
using GeClassiqueLauncher.App.Models;
using GeClassiqueLauncher.App.Services;

namespace GeClassiqueLauncher.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly IConfigManager _configManager;
    private readonly IUpdateOrchestrator _updateOrchestrator;
    private readonly IGameLauncher _gameLauncher;

    private LauncherConfig? _config;
    private bool _isUpdating;
    private bool _isUpToDate;
    private bool _autoStartAfterUpdate;
    private double _downloadOverallProgress;
    private double _currentDownloadProgress;
    private double _patchProgress;
    private string _patchStepText = "Idle";

    public MainViewModel(IConfigManager configManager, IUpdateOrchestrator updateOrchestrator, IGameLauncher gameLauncher)
    {
        _configManager = configManager;
        _updateOrchestrator = updateOrchestrator;
        _gameLauncher = gameLauncher;

        Servers = new ObservableCollection<ServerButtonItemViewModel>();
        Logs = new ObservableCollection<string>();

        MainActionCommand = new AsyncRelayCommand(_ => MainActionAsync());
        PlayCommand = new AsyncRelayCommand(_ => PlayAsync(), _ => IsPlayEnabled);
        SelectServerCommand = new AsyncRelayCommand(key => SelectServerAsync((string?)key), _ => !IsUpdating);
    }

    public ObservableCollection<ServerButtonItemViewModel> Servers { get; }
    public ObservableCollection<string> Logs { get; }

    public AsyncRelayCommand MainActionCommand { get; }
    public AsyncRelayCommand PlayCommand { get; }
    public AsyncRelayCommand SelectServerCommand { get; }

    public bool IsUpdating
    {
        get => _isUpdating;
        private set
        {
            if (SetProperty(ref _isUpdating, value))
            {
                OnPropertyChanged(nameof(MainButtonText));
                OnPropertyChanged(nameof(IsPlayEnabled));
                SelectServerCommand.RaiseCanExecuteChanged();
                PlayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsUpToDate
    {
        get => _isUpToDate;
        private set
        {
            if (SetProperty(ref _isUpToDate, value))
            {
                OnPropertyChanged(nameof(IsPlayEnabled));
                PlayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsPlayEnabled => !IsUpdating && IsUpToDate;

    public bool AutoStartAfterUpdate
    {
        get => _autoStartAfterUpdate;
        set
        {
            if (SetProperty(ref _autoStartAfterUpdate, value))
            {
                _ = PersistAutoStartAsync(value);
            }
        }
    }

    public string MainButtonText => IsUpdating ? GetUiText("stop", "STOP") : GetUiText("start", "START");
    public string PlayButtonText => GetUiText("play", "Play");
    public string AutoStartLabel => GetUiText("autoStart", "Auto-start game after update");

    public double DownloadOverallProgress
    {
        get => _downloadOverallProgress;
        private set => SetProperty(ref _downloadOverallProgress, value);
    }

    public double CurrentDownloadProgress
    {
        get => _currentDownloadProgress;
        private set => SetProperty(ref _currentDownloadProgress, value);
    }

    public double PatchProgress
    {
        get => _patchProgress;
        private set => SetProperty(ref _patchProgress, value);
    }

    public string PatchStepText
    {
        get => _patchStepText;
        private set => SetProperty(ref _patchStepText, value);
    }

    public async Task InitializeAsync()
    {
        _config = await _configManager.LoadAsync();

        Servers.Clear();
        foreach (var server in _config.Servers)
        {
            Servers.Add(new ServerButtonItemViewModel
            {
                Key = server.Key,
                Url = server.Value,
                IsSelected = server.Key.Equals(_config.SelectedServerKey, StringComparison.OrdinalIgnoreCase)
            });
        }

        AutoStartAfterUpdate = _config.AutoStartGameAfterUpdate;
        OnPropertyChanged(nameof(PlayButtonText));
        OnPropertyChanged(nameof(AutoStartLabel));
        OnPropertyChanged(nameof(MainButtonText));

        AppendLog("Launcher initialized. Auto update started.");
        await StartUpdateAsync();
    }

    private async Task MainActionAsync()
    {
        if (IsUpdating)
        {
            _updateOrchestrator.RequestStop();
            AppendLog("Stop requested by user.");
            return;
        }

        await StartUpdateAsync();
    }

    private async Task StartUpdateAsync()
    {
        if (IsUpdating)
        {
            return;
        }

        IsUpdating = true;
        DownloadOverallProgress = 0;
        CurrentDownloadProgress = 0;
        PatchProgress = 0;
        PatchStepText = "Waiting for patch processing";

        await _updateOrchestrator.StartOrResumeAsync(
            log: AppendLog,
            onDownloadProgress: progress =>
            {
                RunUi(() =>
                {
                    var currentPercent = progress.TotalBytes is > 0
                        ? (double)progress.BytesDownloaded / progress.TotalBytes.Value * 100d
                        : 0d;

                    CurrentDownloadProgress = currentPercent;
                    DownloadOverallProgress = ((progress.PatchIndex - 1) + (currentPercent / 100d)) / Math.Max(progress.TotalPatches, 1) * 100d;
                });
            },
            onPatchProgress: progress =>
            {
                RunUi(() =>
                {
                    PatchProgress = progress.TotalSteps == 0
                        ? 0
                        : (double)progress.CurrentStep / progress.TotalSteps * 100d;
                    PatchStepText = $"{progress.ZipName}: {progress.StepName}";
                });
            },
            onFinished: upToDate =>
            {
                RunUi(() =>
                {
                    IsUpToDate = upToDate;
                    IsUpdating = false;
                    if (upToDate)
                    {
                        AppendLog("Update process finished. Client is up-to-date.");
                        DownloadOverallProgress = 100;
                        CurrentDownloadProgress = 100;
                    }
                    else
                    {
                        AppendLog("Update process stopped or failed.");
                    }
                });
            });
    }

    private async Task PlayAsync()
    {
        if (_config is null)
        {
            return;
        }

        try
        {
            await _gameLauncher.LaunchAsync(_config);
            AppendLog("Game process started.");
        }
        catch (Exception ex)
        {
            AppendLog($"Game launch failed: {ex.Message}");
        }
    }

    private async Task SelectServerAsync(string? serverKey)
    {
        if (_config is null || string.IsNullOrWhiteSpace(serverKey))
        {
            return;
        }

        if (!_config.Servers.ContainsKey(serverKey))
        {
            AppendLog($"Unknown server key: {serverKey}");
            return;
        }

        _config.SelectedServerKey = serverKey;
        foreach (var server in Servers)
        {
            server.IsSelected = server.Key.Equals(serverKey, StringComparison.OrdinalIgnoreCase);
        }

        await _configManager.SaveAsync(_config);
        AppendLog($"Server changed to {serverKey}. Configuration saved.");
    }

    private async Task PersistAutoStartAsync(bool value)
    {
        if (_config is null)
        {
            return;
        }

        _config.AutoStartGameAfterUpdate = value;
        try
        {
            await _configManager.SaveAsync(_config);
        }
        catch (Exception ex)
        {
            AppendLog($"Failed to save auto-start setting: {ex.Message}");
        }
    }

    private string GetUiText(string key, string fallback)
    {
        if (_config?.UiText is not null && _config.UiText.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return fallback;
    }

    private void AppendLog(string message)
    {
        RunUi(() => Logs.Add(TimestampLogFormatter.Format(message)));
    }

    private static void RunUi(Action action)
    {
        var dispatcher = Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.Invoke(action);
        }
    }
}
