using Avalonia.Controls;
using Avalonia.Input;
using BallisticIPScanner.ViewModels;

namespace BallisticIPScanner.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && DataContext is MainWindowViewModel vm && vm.IsSettingsOpen)
        {
            vm.SettingsVm?.CancelCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnOverlayPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
            vm.SettingsVm?.CancelCommand.Execute(null);
    }

    private void OnCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        e.Handled = true; // prevent the press from bubbling to the overlay dismiss handler
    }
}
