using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace BallisticIPScanner.Services;

/// <summary>
/// Expands a user-typed target into a concrete list of IPv4 addresses.
/// Accepts either CIDR ("192.168.1.0/24") or an inclusive range
/// ("192.168.1.1-192.168.1.254"). Returns false with a friendly message on bad
/// input rather than throwing, so the UI can show the error inline.
/// </summary>
public static class IpRangeParser
{
    // Guard rail: refuse absurdly large expansions (e.g. /8) for an MVP connect scan.
    private const int MaxAddresses = 65536;

    public static bool TryParse(string? input, out IReadOnlyList<IPAddress> addresses, out string? error)
    {
        addresses = Array.Empty<IPAddress>();
        error = null;

        input = input?.Trim() ?? "";
        if (input.Length == 0)
        {
            error = "Enter an IP range, e.g. 192.168.1.0/24 or 192.168.1.1-192.168.1.254.";
            return false;
        }

        try
        {
            var result = input.Contains('/')
                ? ParseCidr(input)
                : input.Contains('-')
                    ? ParseRange(input)
                    : ParseSingle(input);

            if (result.Count == 0)
            {
                error = "That range contains no scannable host addresses.";
                return false;
            }

            if (result.Count > MaxAddresses)
            {
                error = $"That range expands to {result.Count:N0} addresses; cap is {MaxAddresses:N0}.";
                return false;
            }

            addresses = result;
            return true;
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static List<IPAddress> ParseSingle(string input)
    {
        return new List<IPAddress> { ParseV4(input) };
    }

    private static List<IPAddress> ParseRange(string input)
    {
        var parts = input.Split('-', 2);
        var start = ParseV4(parts[0].Trim());
        var end = ParseV4(parts[1].Trim());

        var startVal = ToUInt32(start);
        var endVal = ToUInt32(end);
        if (endVal < startVal)
            throw new FormatException("Range end is lower than the start address.");

        return Expand(startVal, endVal);
    }

    private static List<IPAddress> ParseCidr(string input)
    {
        var parts = input.Split('/', 2);
        var baseAddr = ParseV4(parts[0].Trim());
        if (!int.TryParse(parts[1].Trim(), out var prefix) || prefix < 0 || prefix > 32)
            throw new FormatException("CIDR prefix must be between 0 and 32.");

        var baseVal = ToUInt32(baseAddr);
        // Mask down to the network address, then walk every host in the block.
        uint mask = prefix == 0 ? 0u : 0xFFFFFFFFu << (32 - prefix);
        uint network = baseVal & mask;
        uint broadcast = network | ~mask;

        // For /31 and /32 every address is usable; otherwise skip network + broadcast.
        if (prefix <= 30)
        {
            var first = network + 1;
            var last = broadcast - 1;
            return Expand(first, last);
        }

        return Expand(network, broadcast);
    }

    private static List<IPAddress> Expand(uint startVal, uint endVal)
    {
        var list = new List<IPAddress>((int)(endVal - startVal + 1));
        for (uint v = startVal; ; v++)
        {
            list.Add(FromUInt32(v));
            if (v == endVal) break; // avoids uint overflow wraparound at 255.255.255.255
        }

        return list;
    }

    private static IPAddress ParseV4(string s)
    {
        if (!IPAddress.TryParse(s, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            throw new FormatException($"'{s}' is not a valid IPv4 address.");
        return ip;
    }

    private static uint ToUInt32(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
    }

    private static IPAddress FromUInt32(uint v)
    {
        return new IPAddress(new[]
        {
            (byte)(v >> 24),
            (byte)(v >> 16),
            (byte)(v >> 8),
            (byte)v
        });
    }
}
