using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using BallisticIPScanner.Models;
using BallisticIPScanner.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BallisticIPScanner.ViewModels;

public partial class MainWindowViewModel(IScanService scanService) : ViewModelBase
{
    private CancellationTokenSource? _cts;
    private readonly Stopwatch _stopwatch = new();
    private DispatcherTimer? _timer;

    public MainWindowViewModel() : this(new ScanService())
    {
    }

    // Constructor injection keeps the engine swappable (e.g. a future raw-packet engine).

    [ObservableProperty]
    public partial string Range { get; set; } = "192.168.1.0/24";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartScanCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelScanCommand))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    public partial string? StatusMessage { get; set; }

    [ObservableProperty]
    public partial string ElapsedTime { get; set; } = "";

    [ObservableProperty]
    public partial int ScanTotal { get; set; }

    [ObservableProperty]
    public partial int ScanProgress { get; set; }

    public ObservableCollection<HostResult> Results { get; } = new();

    private bool CanStartScan => !IsScanning;

    [RelayCommand(CanExecute = nameof(CanStartScan))]
    private async Task StartScanAsync()
    {
        if (!IpRangeParser.TryParse(Range, out var targets, out var error))
        {
            StatusMessage = error;
            return;
        }

        Results.Clear();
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
            var request = new ScanRequest { Targets = targets };
            var progress = new Progress<int>(_ => ScanProgress++);

            // The await loop resumes on Avalonia's UI thread (no ConfigureAwait(false)
            // here), so it's safe to mutate the bound ObservableCollection directly — the
            // background probing lives entirely inside ScanService.
            await foreach (var host in scanService.ScanAsync(request, _cts.Token, progress))
            {
                Results.Add(host);
                StatusMessage = $"Scanning… {Results.Count:N0} host(s) up so far.";
            }

            StatusMessage = $"Scan complete — {Results.Count:N0} host(s) up.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = $"Scan cancelled — {Results.Count:N0} host(s) found.";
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
}
