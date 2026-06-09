using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BallisticIPScanner.Models;

public enum HostStatus
{
    Pending,
    Dead,
    AliveNoPorts,
    AliveWithPorts
}

/// <summary>
/// A single host's scan result. Observable so the engine could later update a row
/// in place (e.g. fill in ports after the row appears) without rebuilding it.
/// Lives in Models with no Avalonia dependency — only CommunityToolkit.Mvvm.
/// </summary>
public partial class HostResult : ObservableObject
{
    public required IPAddress Ip { get; init; }

    /// <summary>IP rendered as a string for the grid (and stable column sorting).</summary>
    public string IpDisplay => Ip.ToString();

    [ObservableProperty]
    public partial string? HostName { get; set; }

    [ObservableProperty]
    public partial long? PingMs { get; set; }

    [ObservableProperty]
    public partial string OpenPorts { get; set; } = "";

    [ObservableProperty]
    public partial HostStatus Status { get; set; } = HostStatus.Pending;
}
