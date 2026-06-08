using System;
using System.Linq;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using BallisticIPScanner.Models;
using BallisticIPScanner.ViewModels;
using Microsoft.Extensions.Logging;

namespace BallisticIPScanner.Views;

public partial class MainWindow : Window
{
    private static readonly ILogger<MainWindow> Logger = App.LoggerFactory.CreateLogger<MainWindow>();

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

    private async void OnCopyIpClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var rows = ResultsGrid.SelectedItems.OfType<HostResult>().ToList();
            if (rows.Count == 0) return;
            var text = string.Join('\n', rows.Select(r => r.IpDisplay));
            var clipboard = GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(text);
            }
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to copy IP address to clipboard");
        }
    }

    private async void OnCopyAllDetailsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var rows = ResultsGrid.SelectedItems.OfType<HostResult>().ToList();
            if (rows.Count == 0) return;
            var sb = new StringBuilder();
            sb.AppendLine("IP Address\tHostname\tPing (ms)\tOpen Ports");
            foreach (var row in rows)
                sb.AppendLine(string.Join('\t', row.IpDisplay, row.HostName ?? "", row.PingMs?.ToString() ?? "",
                    row.OpenPorts));
            var clipboard = GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(sb.ToString().TrimEnd());
            }
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Failed to copy row details to clipboard");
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