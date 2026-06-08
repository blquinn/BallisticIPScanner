using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using BallisticIPScanner.Models;

namespace BallisticIPScanner.Services;

/// <summary>
/// Connect-scan engine built purely on System.Net.Sockets / NetworkInformation —
/// no raw sockets, no admin/root, fully cross-platform. The single shared semaphore
/// caps the total number of in-flight network probes (pings + port connects + reverse
/// DNS, across every host) at <see cref="MaxConcurrency"/>.
/// </summary>
public sealed class ScanService : IScanService
{
    // Single hard-coded knob — trivial to change later. Caps the total number of
    // in-flight network probes (pings + port connects + reverse DNS) across the whole
    // scan. The practical ceiling is the ephemeral-port range (~28k) and TIME_WAIT
    // churn, not file descriptors, so a few hundred is comfortable.
    private const int MaxConcurrency = 512;

    private const int PingTimeoutMs = 1000;
    private const int PortTimeoutMs = 1000;

    // Common ports, kept in one place so the list is easy to grow.
    // internal so the test project can assert detection against a known port.
    internal static readonly int[] CommonPorts =
    {
        21, 22, 23, 25, 53, 80, 110, 135, 139, 143, 443, 445,
        587, 993, 995, 1433, 3306, 3389, 5432, 5900, 8080, 8443
    };

    // One semaphore shared across the whole scan == one global concurrency ceiling.
    private readonly SemaphoreSlim _gate = new(MaxConcurrency, MaxConcurrency);

    public async IAsyncEnumerable<HostResult> ScanAsync(
        ScanRequest request,
        [EnumeratorCancellation] CancellationToken ct,
        IProgress<int>? progress = null)
    {
        // Hosts are probed concurrently; finished (reachable) hosts are pushed onto a
        // channel so they stream out in completion order rather than range order.
        var channel = Channel.CreateUnbounded<HostResult>(new UnboundedChannelOptions
        {
            SingleReader = true
        });

        var producer = Task.Run(async () =>
        {
            try
            {
                var hostTasks = request.Targets
                    .Select(ip => ScanHostAsync(ip, channel.Writer, progress, ct));
                await Task.WhenAll(hostTasks).ConfigureAwait(false);
            }
            finally
            {
                channel.Writer.TryComplete();
            }
        }, CancellationToken.None);

        try
        {
            await foreach (var host in channel.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                yield return host;
            }
        }
        finally
        {
            // On cancellation the reader stops; make sure the producer is observed so its
            // exceptions don't go unhandled.
            await producer.ConfigureAwait(false);
        }
    }

    private async Task ScanHostAsync(IPAddress ip, ChannelWriter<HostResult> writer, IProgress<int>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        // Kick off ping and every port probe together; the shared gate keeps the real
        // concurrency bounded regardless of how many we launch here.
        var pingTask = PingAsync(ip, ct);
        var portTasks = CommonPorts
            .Select(async port => (port, open: await CheckPortAsync(ip, port, ct).ConfigureAwait(false)))
            .ToArray();

        var pingMs = await pingTask.ConfigureAwait(false);
        var portResults = await Task.WhenAll(portTasks).ConfigureAwait(false);

        var openPorts = portResults.Where(r => r.open).Select(r => r.port).ToArray();

        // Reachable if it answered a ping OR exposed at least one open port.
        bool alive = pingMs.HasValue || openPorts.Length > 0;
        if (!alive)
        {
            progress?.Report(1);
            return; // dead hosts are not reported
        }

        var hostName = await ReverseDnsAsync(ip, ct).ConfigureAwait(false);

        var result = new HostResult
        {
            Ip = ip,
            PingMs = pingMs,
            OpenPorts = string.Join(", ", openPorts),
            HostName = hostName,
            Status = HostStatus.Alive
        };

        await writer.WriteAsync(result, ct).ConfigureAwait(false);
        progress?.Report(1);
    }

    private async Task<long?> PingAsync(IPAddress ip, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            using var ping = new Ping();
            var reply = await ping
                .SendPingAsync(ip, TimeSpan.FromMilliseconds(PingTimeoutMs), cancellationToken: ct)
                .ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        catch (PingException)
        {
            // Ping can be unavailable/blocked (e.g. unprivileged ICMP) — treat as no reply.
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> CheckPortAsync(IPAddress ip, int port, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // ConnectAsync has no built-in timeout: bound it with a linked CTS that fires
            // after PortTimeoutMs, and always dispose the socket in the finally.
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(PortTimeoutMs);

            using var client = new TcpClient();
            try
            {
                await client.ConnectAsync(ip, port, timeoutCts.Token).ConfigureAwait(false);
                return client.Connected;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw; // genuine user cancellation — let it propagate to stop the scan
            }
            catch (OperationCanceledException)
            {
                return false; // our timeout fired: closed/filtered
            }
            catch (SocketException)
            {
                return false; // connection refused/unreachable
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string?> ReverseDnsAsync(IPAddress ip, CancellationToken ct)
    {
        // The IPAddress overload of GetHostEntryAsync takes no CancellationToken; the gate
        // (WaitAsync honours ct) plus reverse DNS only running for already-alive hosts keeps
        // this from holding up cancellation noticeably.
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var entry = await Dns.GetHostEntryAsync(ip).ConfigureAwait(false);
            return string.IsNullOrWhiteSpace(entry.HostName) ? null : entry.HostName;
        }
        catch (SocketException)
        {
            return null; // no PTR record is normal
        }
        finally
        {
            _gate.Release();
        }
    }
}
