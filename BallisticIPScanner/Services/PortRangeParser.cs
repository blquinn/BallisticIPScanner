using System;
using System.Collections.Generic;
using System.Linq;

namespace BallisticIPScanner.Services;

/// <summary>
/// Parses a user-typed port specification into a sorted, de-duplicated list of port
/// numbers. Accepts comma-separated singles and inclusive ranges, e.g.:
///   "22,80,443"
///   "22,100-200,443"
/// Returns false with a friendly message on bad input rather than throwing, so the
/// Settings UI can show the error inline. Empty input succeeds with an empty list
/// (= no port scan, ping/DNS only).
/// </summary>
public static class PortRangeParser
{
    private const int MinPort = 1;
    private const int MaxPort = 65535;
    private const int MaxPorts = 65536;

    public static bool TryParse(string? input, out IReadOnlyList<int> ports, out string? error)
    {
        ports = [];
        error = null;

        var trimmed = input?.Trim() ?? "";

        // Empty = no port scan — valid.
        if (trimmed.Length == 0)
            return true;

        var result = new HashSet<int>();

        foreach (var token in trimmed.Split(','))
        {
            var t = token.Trim();
            if (t.Length == 0) continue;

            if (t.Contains('-'))
            {
                var parts = t.Split('-', 2);
                if (!int.TryParse(parts[0].Trim(), out var start) ||
                    !int.TryParse(parts[1].Trim(), out var end))
                {
                    error = $"'{t}' is not a valid port range (expected 'start-end').";
                    return false;
                }
                if (start < MinPort || start > MaxPort)
                {
                    error = $"Port {start} is out of range ({MinPort}–{MaxPort}).";
                    return false;
                }
                if (end < MinPort || end > MaxPort)
                {
                    error = $"Port {end} is out of range ({MinPort}–{MaxPort}).";
                    return false;
                }
                if (end < start)
                {
                    error = $"Range end ({end}) must be ≥ range start ({start}).";
                    return false;
                }
                for (int p = start; p <= end; p++)
                    result.Add(p);
            }
            else
            {
                if (!int.TryParse(t, out var port))
                {
                    error = $"'{t}' is not a valid port number.";
                    return false;
                }
                if (port < MinPort || port > MaxPort)
                {
                    error = $"Port {port} is out of range ({MinPort}–{MaxPort}).";
                    return false;
                }
                result.Add(port);
            }

            if (result.Count > MaxPorts)
            {
                error = $"Port list exceeds the cap of {MaxPorts:N0} ports.";
                return false;
            }
        }

        ports = [.. result.OrderBy(p => p)];
        return true;
    }

    /// <summary>
    /// Formats a sorted port list back into the user-facing compact string, e.g.
    /// "21, 22, 23" — each port separated by ", ". Suitable for pre-filling a TextBox.
    /// </summary>
    public static string Format(IReadOnlyList<int> ports) =>
        string.Join(", ", ports);
}
