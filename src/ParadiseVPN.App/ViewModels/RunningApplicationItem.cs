using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace ParadiseVPN.App.ViewModels;

public sealed class RunningApplicationItem : INotifyPropertyChanged
{
    private bool _isSelected;
    private ImageSource? _iconSource;

    public RunningApplicationItem(string processName, string? executablePath, bool isSelected)
    {
        ProcessName = processName;
        ExecutablePath = executablePath ?? "";
        _isSelected = isSelected;
    }

    public string ProcessName { get; }
    public string DisplayName => ProcessName + ".exe";
    public string ExecutablePath { get; }
    public string Description => string.IsNullOrWhiteSpace(ExecutablePath) ? "Запущенное приложение" : ExecutablePath;

    public ImageSource? IconSource
    {
        get => _iconSource;
        set
        {
            if (ReferenceEquals(_iconSource, value))
                return;
            _iconSource = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IconSource)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IconVisibility)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(FallbackIconVisibility)));
        }
    }

    public Visibility IconVisibility =>
    IconSource is null ? Visibility.Collapsed : Visibility.Visible;

    public Visibility FallbackIconVisibility =>
        IconSource is null ? Visibility.Visible : Visibility.Collapsed;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
