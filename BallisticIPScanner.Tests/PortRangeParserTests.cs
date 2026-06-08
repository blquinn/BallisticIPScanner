using System.Linq;
using BallisticIPScanner.Services;
using Xunit;

namespace BallisticIPScanner.Tests;

public class PortRangeParserTests
{
    private static readonly int[] s_singlePort = [22];
    private static readonly int[] s_sortedDeduped = [22, 80, 443];
    private static readonly int[] s_range = [100, 101, 102, 103];
    private static readonly int[] s_mixed = [22, 100, 101, 102, 443];
    private static readonly int[] s_whitespace = [22, 443];
    private static readonly int[] s_formatInput = [22, 80, 443];
    private static readonly int[] s_roundTrip = [21, 22, 80, 443, 8080];

    [Fact]
    public void SinglePort_Parsed()
    {
        var ok = PortRangeParser.TryParse("22", out var ports, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(s_singlePort, ports);
    }

    [Fact]
    public void MultipleCommaPortsSortedAndDeduped()
    {
        var ok = PortRangeParser.TryParse("443,80,22,80", out var ports, out _);

        Assert.True(ok);
        Assert.Equal(s_sortedDeduped, ports);
    }

    [Fact]
    public void PortRange_Expands()
    {
        var ok = PortRangeParser.TryParse("100-103", out var ports, out _);

        Assert.True(ok);
        Assert.Equal(s_range, ports);
    }

    [Fact]
    public void MixedPortsAndRanges()
    {
        var ok = PortRangeParser.TryParse("22,100-102,443", out var ports, out _);

        Assert.True(ok);
        Assert.Equal(s_mixed, ports);
    }

    [Fact]
    public void EmptyInput_SucceedsWithEmptyList()
    {
        var ok = PortRangeParser.TryParse("", out var ports, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Empty(ports);
    }

    [Fact]
    public void NullInput_SucceedsWithEmptyList()
    {
        var ok = PortRangeParser.TryParse(null, out var ports, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Empty(ports);
    }

    [Fact]
    public void WhitespaceIsTrimmed()
    {
        var ok = PortRangeParser.TryParse("  22 ,  443  ", out var ports, out _);

        Assert.True(ok);
        Assert.Equal(s_whitespace, ports);
    }

    [Fact]
    public void NonNumericToken_Fails()
    {
        var ok = PortRangeParser.TryParse("22,abc", out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
        Assert.Contains("abc", error);
    }

    [Fact]
    public void ReversedRange_Fails()
    {
        var ok = PortRangeParser.TryParse("200-100", out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void PortZero_Fails()
    {
        var ok = PortRangeParser.TryParse("0", out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void PortAbove65535_Fails()
    {
        var ok = PortRangeParser.TryParse("65536", out _, out var error);

        Assert.False(ok);
        Assert.NotNull(error);
    }

    [Fact]
    public void Format_ProducesCommaSpaceSeparatedString()
    {
        var formatted = PortRangeParser.Format(s_formatInput);

        Assert.Equal("22, 80, 443", formatted);
    }

    [Fact]
    public void Format_RoundTrips_ThroughTryParse()
    {
        var formatted = PortRangeParser.Format(s_roundTrip);
        Assert.True(PortRangeParser.TryParse(formatted, out var parsed, out _));

        Assert.Equal(s_roundTrip, parsed.ToArray());
    }
}
