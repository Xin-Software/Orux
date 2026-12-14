using System.Net;
using System.Net.Sockets;

namespace Orux.Tools;

/// <summary>Describes a configured destination for a sandboxed command.</summary>
/// <param name="Name">The name used for the local socket.</param>
/// <param name="Address">The IP address of the configured destination.</param>
/// <param name="Port">The port of the configured destination.</param>
public sealed record NetworkTarget(string Name, string Address, int Port)
{
    /// <summary>Validates the target and creates its IP endpoint.</summary>
    public IPEndPoint Endpoint()
    {
        if (string.IsNullOrEmpty(Name) || Name.Length > 32 ||
            !Name.All(char.IsAsciiLetterOrDigit) ||
            !IPAddress.TryParse(Address, out IPAddress? ip) || Port is < 1 or > 65535)
            throw new InvalidDataException("Invalid command network target");
        return new IPEndPoint(ip, Port);
    }
}

// Each socket is bound to the configured IP and port for one destination.
internal sealed class NetworkGrant : IAsyncDisposable
{
    private readonly CancellationTokenSource lifetime = new(TimeSpan.FromSeconds(10));
    private readonly List<Task> workers = [];
    public string DirectoryPath { get; } = Directory.CreateTempSubdirectory(
        "orux-egress-"
    ).FullName;
    private int attempts;
    private int failed;

    public NetworkGrant(NetworkTarget[] targets)
    {
        try
        {
            foreach (NetworkTarget target in targets)
            {
                IPEndPoint remote = target.Endpoint();
                var socket = new Socket(
                    AddressFamily.Unix,
                    SocketType.Stream,
                    ProtocolType.Unspecified
                );
                try
                {
                    var endpoint = new UnixDomainSocketEndPoint(
                        Path.Combine(DirectoryPath, target.Name)
                    );
                    socket.Bind(endpoint);
                    socket.Listen(2);
                    workers.Add(Serve(socket, remote, lifetime.Token));
                }
                catch { socket.Dispose(); throw; }
            }
        }
        catch
        {
            lifetime.Cancel();
            Task.WhenAll(workers).GetAwaiter().GetResult();
            lifetime.Dispose();
            Directory.Delete(DirectoryPath, true);
            throw;
        }
    }

    private async Task Serve(Socket listener, IPEndPoint target, CancellationToken ct)
    {
        using (listener)
        {
            try
            {
                while (!ct.IsCancellationRequested && Volatile.Read(ref attempts) < 8)
                {
                    using Socket local = await listener.AcceptAsync(ct);
                    if (Interlocked.Increment(ref attempts) > 8)
                        throw new IOException("network_connection_limit");
                    using var remote = new Socket(
                        target.AddressFamily,
                        SocketType.Stream,
                        ProtocolType.Tcp
                    );
                    await remote.ConnectAsync(target, ct);
                    using CancellationTokenSource connection =
                        CancellationTokenSource.CreateLinkedTokenSource(ct);
                    Task send = Copy(local, remote, connection.Token);
                    Task receive = Copy(remote, local, connection.Token);
                    Task first = await Task.WhenAny(send, receive);
                    if (first.IsFaulted)
                        await connection.CancelAsync();
                    await Task.WhenAll(send, receive);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception e) when (e is SocketException or IOException)
            {
                Interlocked.Exchange(ref failed, 1);
            }
        }
    }

    private static async Task Copy(Socket source, Socket destination, CancellationToken ct)
    {
        byte[] buffer = new byte[4096];
        int total = 0;
        while (true)
        {
            int size = await source.ReceiveAsync(buffer, SocketFlags.None, ct);
            if (size == 0)
            {
                destination.Shutdown(SocketShutdown.Send);
                return;
            }
            if ((total += size) > 65536)
                throw new IOException("network_byte_limit");
            for (int sent = 0; sent < size;)
            {
                int count = await destination.SendAsync(
                    buffer.AsMemory(sent, size - sent),
                    SocketFlags.None,
                    ct
                );
                if (count == 0)
                    throw new IOException("network_closed");
                sent += count;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await lifetime.CancelAsync();
        await Task.WhenAll(workers);
        lifetime.Dispose();
        Directory.Delete(DirectoryPath, true);
        if (Volatile.Read(ref failed) != 0)
            throw new IOException("network_grant_failed");
    }
}
