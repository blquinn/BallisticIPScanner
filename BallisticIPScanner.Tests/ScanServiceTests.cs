using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using BallisticIPScanner.Models;
using BallisticIPScanner.Services;
using Xunit;

namespace BallisticIPScanner.Tests;

public class ScanServiceTests
{
    private static async Task<HostResult?> ScanSingleAsync(ScanService svc, IPAddress ip, CancellationToken ct = default)
    {
        var request = new ScanRequest { Targets = [ip] };
        HostResult? last = null;
        await foreach (var host in svc.ScanAsync(request, ct))
            last = host;
        return last;
    }

    [Fact]
    public async Task OpenPortOnLoopback_IsDetectedAndHostReportedAlive()
    {
        // Bind a listener to the first common port we can grab on loopback.
        TcpListener? listener = null;
        int boundPort = 0;
        foreach (var port in ScanSettings.DefaultPorts)
        {
            try
            {
                var candidate = new TcpListener(IPAddress.Loopback, port);
                candidate.Start();
                listener = candidate;
                boundPort = port;
                break;
            }
            catch (SocketException)
            {
                // port in use / not permitted — try the next one
            }
        }

        Assert.True(listener is not null, "Could not bind any common port on loopback to run the test.");

        // Drain incoming connections so the handshake completes cleanly.
        using var accepting = new CancellationTokenSource();
        var acceptLoop = Task.Run(async () =>
        {
            try
            {
                while (!accepting.IsCancellationRequested)
                    (await listener!.AcceptTcpClientAsync(accepting.Token)).Dispose();
            }
            catch (OperationCanceledException) { }
            catch (SocketException) { }
        });

        try
        {
            var result = await ScanSingleAsync(new ScanService(), IPAddress.Loopback);

            Assert.NotNull(result);
            Assert.Equal(HostStatus.AliveWithPorts, result!.Status);

            var openPorts = result.OpenPorts
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(int.Parse)
                .ToArray();
            Assert.Contains(boundPort, openPorts);
        }
        finally
        {
            accepting.Cancel();
            listener!.Stop();
            await acceptLoop;
        }
    }

    [Fact]
    public async Task UnreachableHost_IsReportedAsDead()
    {
        // 192.0.2.1 is TEST-NET-1 (RFC 5737): no ping reply, no open ports -> reported as Dead.
        var result = await ScanSingleAsync(new ScanService(), IPAddress.Parse("192.0.2.1"));

        Assert.NotNull(result);
        Assert.Equal(HostStatus.Dead, result.Status);
    }

    [Fact]
    public async Task Cancellation_StopsScanPromptly()
    {
        // A whole TEST-NET-1 /24 of unreachable hosts would otherwise take many seconds.
        Assert.True(IpRangeParser.TryParse("192.0.2.0/24", out var targets, out _));
        var request = new ScanRequest { Targets = targets };

        var svc = new ScanService();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var sw = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in svc.ScanAsync(request, cts.Token))
            {
                // drain
            }
        });
        sw.Stop();

        // Cancel fires at 200ms; remaining latency is one in-flight probe timeout (~1s).
        Assert.True(sw.ElapsedMilliseconds < 4000,
            $"Scan took {sw.ElapsedMilliseconds}ms to cancel; expected well under 4s.");
    }
}
