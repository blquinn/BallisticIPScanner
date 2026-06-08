using CommunityToolkit.Mvvm.ComponentModel;

namespace BallisticIPScanner.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    [ObservableProperty]
    public partial string Greeting { get; set; } = "Welcome to Avalonia!";
}
