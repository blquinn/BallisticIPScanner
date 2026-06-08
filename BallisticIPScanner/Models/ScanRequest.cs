using System.Collections.Generic;
using System.Net;

namespace BallisticIPScanner.Models;

/// <summary>
/// Input to the scan engine: the already-validated set of target addresses.
/// Parsing/validation happens before this is constructed (see IpRangeParser) so the
/// engine stays focused on probing and never has to surface user-facing errors.
/// </summary>
public sealed class ScanRequest
{
    public required IReadOnlyList<IPAddress> Targets { get; init; }
}
