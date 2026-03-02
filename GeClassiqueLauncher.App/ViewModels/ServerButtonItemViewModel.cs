using GeClassiqueLauncher.App.Infrastructure;

namespace GeClassiqueLauncher.App.ViewModels;

public sealed class ServerButtonItemViewModel : ObservableObject
{
    private bool _isSelected;

    public required string Key { get; init; }
    public required string Url { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
