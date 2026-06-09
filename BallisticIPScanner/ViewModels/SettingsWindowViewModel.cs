using System;
using System.Diagnostics.CodeAnalysis;
using BallisticIPScanner.Models;
using BallisticIPScanner.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BallisticIPScanner.ViewModels;

public partial class SettingsWindowViewModel(ScanSettings current, Action<ScanSettings?> onClose) : ViewModelBase
{
    public SettingsWindowViewModel() : this(new ScanSettings(), _ => { })
    {
    }

    [ObservableProperty]
    public partial string ConcurrencyText { get; set; } = current.MaxConcurrency.ToString();

    [ObservableProperty]
    public partial string PingTimeoutText { get; set; } = current.PingTimeoutMs.ToString();

    [ObservableProperty]
    public partial string PortTimeoutText { get; set; } = current.PortTimeoutMs.ToString();

    [ObservableProperty]
    public partial string PortsText { get; set; } = PortRangeParser.Format(current.Ports);

    [ObservableProperty]
    public partial bool ShowFailedHosts { get; set; } = current.ShowFailedHosts;

    [ObservableProperty]
    public partial string? ValidationMessage { get; set; }

    [RelayCommand]
    private void ResetPorts()
    {
        PortsText = PortRangeParser.Format(ScanSettings.DefaultPorts);
        ValidationMessage = null;
    }

    [RelayCommand]
    private void Save()
    {
        if (TryBuild(out var settings))
            onClose(settings);
    }

    [RelayCommand]
    private void Cancel() => onClose(null);

    public bool TryBuild([NotNullWhen(true)] out ScanSettings? result)
    {
        result = null;

        if (!int.TryParse(ConcurrencyText?.Trim(), out var concurrency) || concurrency <= 0)
        {
            ValidationMessage = "Concurrency must be a positive whole number.";
            return false;
        }

        if (!int.TryParse(PingTimeoutText?.Trim(), out var pingTimeout) || pingTimeout <= 0)
        {
            ValidationMessage = "Ping timeout must be a positive number of milliseconds.";
            return false;
        }

        if (!int.TryParse(PortTimeoutText?.Trim(), out var portTimeout) || portTimeout <= 0)
        {
            ValidationMessage = "Port timeout must be a positive number of milliseconds.";
            return false;
        }

        if (!PortRangeParser.TryParse(PortsText, out var ports, out var portsError))
        {
            ValidationMessage = portsError;
            return false;
        }

        ValidationMessage = null;
        result = new ScanSettings
        {
            MaxConcurrency = concurrency,
            PingTimeoutMs = pingTimeout,
            PortTimeoutMs = portTimeout,
            Ports = ports,
            ShowFailedHosts = ShowFailedHosts
        };
        return true;
    }
}
