using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using BallisticIPScanner.Models;
using BallisticIPScanner.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BallisticIPScanner.ViewModels;

public partial class MainWindowViewModel(IScanService scanService) : ViewModelBase
{
    private CancellationTokenSource? _cts;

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
        StatusMessage = $"Scanning {targets.Count:N0} address(es)…";
        IsScanning = true;
        _cts = new CancellationTokenSource();

        try
        {
            var request = new ScanRequest { Targets = targets };

            // The await loop resumes on Avalonia's UI thread (no ConfigureAwait(false)
            // here), so it's safe to mutate the bound ObservableCollection directly — the
            // background probing lives entirely inside ScanService.
            await foreach (var host in scanService.ScanAsync(request, _cts.Token))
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
            IsScanning = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand(CanExecute = nameof(IsScanning))]
    private void CancelScan()
    {
        _cts?.Cancel();
        StatusMessage = "Cancelling…";
    }
}
