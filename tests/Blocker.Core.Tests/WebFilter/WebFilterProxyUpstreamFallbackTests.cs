using System.Net;
using System.Net.Sockets;
using Blocker.Core.WebFilter;

namespace Blocker.Core.Tests.WebFilter;

public sealed class WebFilterProxyUpstreamFallbackTests
{
    [Fact]
    public async Task Plain_http_reaches_the_second_address_when_the_first_one_never_answers()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using var blackhole = await UnresponsiveEndpoint.CreateAsync(ct);
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var upstream = LoopbackServer.Http(received);
        await using var proxy = new WebFilterProxy(
            new FuncWebFilterPolicy(static _ => true),
            new WebFilterProxyOptions { ConnectTimeout = TimeSpan.FromSeconds(4) },
            (_, _, _) => ValueTask.FromResult<IReadOnlyList<IPEndPoint>>([blackhole.Endpoint, upstream.Endpoint]));
        int port = proxy.Start();
        using ProxyClient client = await ProxyClient.ConnectAsync(port, ct);

        await client.SendAsync("GET http://example.com/ HTTP/1.1\r\nHost: example.com\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 200", await client.ReadTextToEndAsync(), StringComparison.Ordinal);
    }

    /// <summary>A loopback endpoint whose connection attempts hang, like a black-holed IPv6 route: the accept queue is full, so SYNs are dropped.</summary>
    private sealed class UnresponsiveEndpoint : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly List<Socket> _fillers;

        private UnresponsiveEndpoint(TcpListener listener, List<Socket> fillers)
        {
            _listener = listener;
            _fillers = fillers;
            Endpoint = (IPEndPoint)listener.LocalEndpoint;
        }

        public IPEndPoint Endpoint { get; }

        public static async Task<UnresponsiveEndpoint> CreateAsync(CancellationToken ct)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start(1);
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            var fillers = new List<Socket>();
            for (int attempt = 0; attempt < 16; attempt++)
            {
                var filler = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                fillers.Add(filler);
                using var probe = CancellationTokenSource.CreateLinkedTokenSource(ct);
                probe.CancelAfter(TimeSpan.FromMilliseconds(300));
                try
                {
                    await filler.ConnectAsync(endpoint, probe.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    return new UnresponsiveEndpoint(listener, fillers);
                }
            }

            throw new InvalidOperationException("The accept queue never filled up.");
        }

        public void Dispose()
        {
            foreach (Socket filler in _fillers)
            {
                filler.Dispose();
            }

            _listener.Stop();
        }
    }
}
