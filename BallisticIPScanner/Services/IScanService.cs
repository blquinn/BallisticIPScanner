using System;
using System.Collections.Generic;
using System.Threading;
using BallisticIPScanner.Models;

namespace BallisticIPScanner.Services;

/// <summary>
/// The scan engine contract. Deliberately UI-agnostic (no Avalonia references) and
/// streaming, so today's connect-scan implementation can be swapped for a raw-packet
/// engine later without touching the view model. Results arrive incrementally — one
/// per reachable host, as soon as that host finishes probing.
/// </summary>
public interface IScanService
{
    IAsyncEnumerable<HostResult> ScanAsync(ScanRequest request, CancellationToken ct, IProgress<int>? progress = null);
}
