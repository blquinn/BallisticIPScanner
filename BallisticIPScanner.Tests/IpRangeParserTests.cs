using System.Linq;
using System.Net;
using BallisticIPScanner.Services;
using Xunit;

namespace BallisticIPScanner.Tests;

public class IpRangeParserTests
{
    [Fact]
    public void Cidr24_ExpandsToUsableHosts_ExcludingNetworkAndBroadcast()
    {
        var ok = IpRangeParser.TryParse("192.168.1.0/24", out var addrs, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.Equal(254, addrs.Count);
        Assert.Equal(IPAddress.Parse("192.168.1.1"), addrs.First());
        Assert.Equal(IPAddress.Parse("192.168.1.254"), addrs.Last());
        Assert.DoesNotContain(IPAddress.Parse("192.168.1.0"), addrs);   // network
        Assert.DoesNotContain(IPAddress.Parse("192.168.1.255"), addrs); // broadcast
    }

    [Fact]
    public void Cidr30_YieldsTwoUsableHosts()
    {
        var ok = IpRangeParser.TryParse("10.0.0.0/30", out var addrs, out _);

        Assert.True(ok);
        Assert.Equal(new[] { IPAddress.Parse("10.0.0.1"), IPAddress.Parse("10.0.0.2") }, addrs);
    }

    [Fact]
    public void Cidr31_And32_TreatEveryAddressAsUsable()
    {
        Assert.True(IpRangeParser.TryParse("10.0.0.0/31", out var p31, out _));
        Assert.Equal(2, p31.Count);

        Assert.True(IpRangeParser.TryParse("10.0.0.5/32", out var p32, out _));
        Assert.Equal(new[] { IPAddress.Parse("10.0.0.5") }, p32);
    }

    [Fact]
    public void NonAlignedCidr_IsMaskedToTheNetwork()
    {
        // .42 sits inside 192.168.1.0/24 — parsing should normalise to the block.
        var ok = IpRangeParser.TryParse("192.168.1.42/24", out var addrs, out _);

        Assert.True(ok);
        Assert.Equal(254, addrs.Count);
        Assert.Equal(IPAddress.Parse("192.168.1.1"), addrs.First());
    }

    [Fact]
    public void ExplicitRange_IsInclusive()
    {
        var ok = IpRangeParser.TryParse("192.168.1.1-192.168.1.10", out var addrs, out _);

        Assert.True(ok);
        Assert.Equal(10, addrs.Count);
        Assert.Equal(IPAddress.Parse("192.168.1.1"), addrs.First());
        Assert.Equal(IPAddress.Parse("192.168.1.10"), addrs.Last());
    }

    [Fact]
    public void RangeAcrossOctetBoundary_Expands()
    {
        var ok = IpRangeParser.TryParse("192.168.1.254-192.168.2.1", out var addrs, out _);

        Assert.True(ok);
        Assert.Equal(
            new[]
            {
                IPAddress.Parse("192.168.1.254"),
                IPAddress.Parse("192.168.1.255"),
                IPAddress.Parse("192.168.2.0"),
                IPAddress.Parse("192.168.2.1"),
            },
            addrs);
    }

    [Fact]
    public void SingleAddress_YieldsOne()
    {
        var ok = IpRangeParser.TryParse("  10.0.0.5  ", out var addrs, out _);

        Assert.True(ok);
        Assert.Equal(new[] { IPAddress.Parse("10.0.0.5") }, addrs);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptyInput_FailsWithMessage(string? input)
    {
        var ok = IpRangeParser.TryParse(input, out var addrs, out var error);

        Assert.False(ok);
        Assert.Empty(addrs);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("not-an-ip")]
    [InlineData("192.168.1.300")]
    [InlineData("192.168.1.0/33")]
    [InlineData("192.168.1.0/-1")]
    [InlineData("::1/64")]            // IPv6 not supported
    public void MalformedInput_FailsGracefully(string input)
    {
        var ok = IpRangeParser.TryParse(input, out var addrs, out var error);

        Assert.False(ok);
        Assert.Empty(addrs);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void ReversedRange_IsRejected()
    {
        var ok = IpRangeParser.TryParse("192.168.1.10-192.168.1.1", out _, out var error);

        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void OversizedRange_IsRejected()
    {
        var ok = IpRangeParser.TryParse("10.0.0.0/8", out _, out var error);

        Assert.False(ok);
        Assert.Contains("cap", error);
    }
}
