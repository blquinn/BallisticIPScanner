using System.Collections.Generic;

namespace BallisticIPScanner.Models;

/// <summary>
/// Tunable parameters for a single scan run. Canonical home for all defaults that
/// were previously hard-coded inside ScanService.
/// </summary>
public sealed class ScanSettings
{
    public const int DefaultMaxConcurrency = 512;
    public const int DefaultTimeoutMs = 1000;

    // Common ports, kept in one place so the list is easy to grow.
    public static readonly int[] DefaultPorts =
    [
        21, 22, 23, 25, 53, 80, 110, 135, 139, 143, 443, 445,
        587, 993, 995, 1433, 3306, 3389, 5432, 5900, 8080, 8443
    ];

    /// <summary>Maximum number of in-flight network probes across the whole scan.</summary>
    public int MaxConcurrency { get; init; } = DefaultMaxConcurrency;

    /// <summary>ICMP ping reply timeout in milliseconds.</summary>
    public int PingTimeoutMs { get; init; } = DefaultTimeoutMs;

    /// <summary>TCP connect timeout per port in milliseconds.</summary>
    public int PortTimeoutMs { get; init; } = DefaultTimeoutMs;

    /// <summary>Ports to probe on each host. Empty list = no port scan (ping/DNS only).</summary>
    public IReadOnlyList<int> Ports { get; init; } = DefaultPorts;

    /// <summary>When true, hosts that fail to ping and have no open ports are included in results.</summary>
    public bool ShowFailedHosts { get; init; } = false;
}
