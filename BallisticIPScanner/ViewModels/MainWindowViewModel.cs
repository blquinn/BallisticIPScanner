using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Threading;
using BallisticIPScanner.Models;
using BallisticIPScanner.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BallisticIPScanner.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IScanService _scanService;
    private CancellationTokenSource? _cts;
    private readonly Stopwatch _stopwatch = new();
    private DispatcherTimer? _timer;

    public MainWindowViewModel() : this(new ScanService())
    {
    }

    private MainWindowViewModel(IScanService scanService)
    {
        _scanService = scanService;
        _results = [];
        ResultsView = new DataGridCollectionView(_results);
        ResultsView.SortDescriptions.Add(DataGridSortDescription.FromPath(nameof(HostResult.Status),
            ListSortDirection.Descending));
        ResultsView.SortDescriptions.Add(DataGridSortDescription.FromPath(nameof(HostResult.IpSortKey),
            ListSortDirection.Ascending));

        ResultsView.Filter = FilterAliveHosts;
    }

    private static readonly (string Range, string Hint) Detected = DetectLocal();

    [ObservableProperty] public partial string Range { get; set; } = Detected.Range;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelScanCommand))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty] public partial string? StatusMessage { get; set; } = Detected.Hint;

    [ObservableProperty] public partial string ElapsedTime { get; set; } = "";

    [ObservableProperty] public partial int ScanTotal { get; set; }

    [ObservableProperty] public partial int ScanProgress { get; set; }

    private readonly ObservableCollection<HostResult> _results;
    public DataGridCollectionView ResultsView { get; }

    /// <summary>Current scan settings; updated whenever the user saves the Settings panel.</summary>
    private ScanSettings Settings { get; set; } = new();

    [ObservableProperty] public partial bool IsSettingsOpen { get; set; }

    [ObservableProperty] public partial SettingsWindowViewModel? SettingsVm { get; set; }

    [RelayCommand]
    private void OpenSettings()
    {
        SettingsVm = new SettingsWindowViewModel(Settings, result =>
        {
            if (result is not null)
            {
                UpdateResultsForSettings(result);
            }

            IsSettingsOpen = false;
        });
        IsSettingsOpen = true;
    }

    private void UpdateResultsForSettings(ScanSettings newSettings)
    {
        Settings = newSettings;
        ResultsView.Filter = Settings.ShowFailedHosts ? FilterNone : FilterAliveHosts;
    }

    private bool CanStartScan => !IsScanning;

    [RelayCommand(CanExecute = nameof(CanStartScan))]
    private async Task StartScanAsync()
    {
        if (!IpRangeParser.TryParse(Range, out var targets, out var error))
        {
            StatusMessage = error;
            return;
        }

        _results.Clear();
        ScanTotal = targets.Count;
        ScanProgress = 0;
        StatusMessage = $"Scanning {targets.Count:N0} address(es)…";
        IsScanning = true;
        _cts = new CancellationTokenSource();

        _stopwatch.Restart();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => ElapsedTime = FormatElapsed(_stopwatch.Elapsed);
        _timer.Start();

        try
        {
            var request = new ScanRequest { Targets = targets, Settings = Settings };
            var progress = new Progress<int>(_ => ScanProgress++);

            // The await loop resumes on Avalonia's UI thread (no ConfigureAwait(false)
            // here), so it's safe to mutate the bound ObservableCollection directly — the
            // background probing lives entirely inside ScanService.
            await foreach (var host in _scanService.ScanAsync(request, _cts.Token, progress))
            {
                _results.Add(host);
                int alive = _results.Count(r => r.Status != HostStatus.Dead);
                StatusMessage = $"Scanning… {alive:N0} host(s) up so far.";
            }

            int aliveCount = _results.Count(r => r.Status != HostStatus.Dead);
            StatusMessage = $"Scan complete — {aliveCount:N0} host(s) up.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Scan cancelled — {_results.Count:N0} host(s) found.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Scan failed: {ex.Message}";
        }
        finally
        {
            _timer?.Stop();
            _timer = null;
            ElapsedTime = FormatElapsed(_stopwatch.Elapsed);
            IsScanning = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private static string FormatElapsed(TimeSpan t) =>
        t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:D2}:{t.Seconds:D2}"
            : $"{t.Minutes}:{t.Seconds:D2}";

    [RelayCommand(CanExecute = nameof(IsScanning))]
    private void CancelScan()
    {
        _cts?.Cancel();
        StatusMessage = "Cancelling…";
    }

    private static (string Range, string Hint) DetectLocal()
    {
        const string fallbackRange = "192.168.1.0/24";
        try
        {
            var (iface, unicast) = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses
                    .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork
                                && !IPAddress.IsLoopback(a.Address))
                    .Select(a => (n, a)))
                .FirstOrDefault();

            if (unicast is null)
            {
                return (fallbackRange, "No active network interface detected");
            }

            var prefix = unicast.PrefixLength;
            var bytes = unicast.Address.GetAddressBytes();
            var mask = prefix == 0 ? 0u : 0xFFFFFFFFu << (32 - prefix);
            var network = (((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3]) & mask;
            var range =
                $"{(network >> 24) & 0xFF}.{(network >> 16) & 0xFF}.{(network >> 8) & 0xFF}.{network & 0xFF}/{prefix}";
            return (range, $"Detected subnet via {iface.Name}: {range}");
        }
        catch
        {
            return (fallbackRange, "Could not detect local network interface");
        }
    }

    private static bool FilterAliveHosts(object result) => (result as HostResult)!.Status != HostStatus.Dead;
    private static bool FilterNone(object _) => true;
}