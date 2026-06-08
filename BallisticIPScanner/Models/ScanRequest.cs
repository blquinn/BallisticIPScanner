using System.Collections.Generic;
using System.Net;

namespace BallisticIPScanner.Models;

/// <summary>
/// Input to the scan engine: the already-validated set of target addresses plus the
/// tunable scan settings. Parsing/validation happens before this is constructed (see
/// IpRangeParser / PortRangeParser) so the engine stays focused on probing.
/// </summary>
public sealed class ScanRequest
{
    public required IReadOnlyList<IPAddress> Targets { get; init; }

    /// <summary>Tunable scan parameters; defaults to <see cref="ScanSettings"/> defaults when omitted.</summary>
    public ScanSettings Settings { get; init; } = new();
}
