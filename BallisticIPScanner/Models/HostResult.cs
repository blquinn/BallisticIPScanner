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

    public string IpDisplay => Ip.ToString();

    /// <summary>Numeric representation for correct IP sort order (avoids lexicographic string sort).</summary>
    public uint IpSortKey
    {
        get
        {
            var b = Ip.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HostNameSortKey))]
    public partial string? HostName { get; set; }

    /// <summary>Nulls sort after all real hostnames in ascending order.</summary>
    public string HostNameSortKey => HostName ?? "￿";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PingMsSortKey))]
    public partial long? PingMs { get; set; }

    /// <summary>Nulls sort after all real ping values in ascending order.</summary>
    public long PingMsSortKey => PingMs ?? long.MaxValue;

    [ObservableProperty]
    public partial string OpenPorts { get; set; } = "";

    [ObservableProperty]
    public partial HostStatus Status { get; set; } = HostStatus.Pending;
}
