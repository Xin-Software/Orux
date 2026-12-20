using System.Net.Sockets;
using System.Text.Json;
using Orux.Core;

namespace Orux.Tools;

// A new listener belongs to one governed command. No bearer material enters the
// child environment. Linux supplies the peer identity even across a mount namespace.
internal sealed class CommandBridge : IDisposable
{
    private readonly Socket listener = new(AddressFamily.Unix, SocketType.Stream, 0);
    private readonly CancellationTokenSource stop;
    private readonly uint uid;
    private volatile int launcher;
    internal string SocketName { get; } = Guid.NewGuid().ToString("N") + ".sock";
    internal void Attach(int pid) => launcher = pid;

    private bool Descendant(int pid)
    {
        int ancestor = launcher;
        if (ancestor == 0)
            return true;
        for (int i = 0; i < 64 && pid > 1; i++)
        {
            if (pid == ancestor)
                return true;
            string status = File.ReadAllText($"/proc/{pid}/stat");
            string parent = status[(status.LastIndexOf(')') + 2)..].Split(' ')[1];
            if (!int.TryParse(parent, out pid))
                return false;
        }
        return false;
    }

    internal string Directory { get; }

    internal static CommandBridge? Open(
        IToolOperations ledger,
        string run,
        string call,
        BrainProfile profile,
        CancellationToken cancellation
    ) => ledger is ICommandRequests api && api.CanConnect(run)
        ? new(api, run, call, profile, cancellation) : null;

    private CommandBridge(
        ICommandRequests api,
        string run,
        string call,
        BrainProfile profile,
        CancellationToken cancellation
    )
    {
        if (!OperatingSystem.IsLinux())
            throw new SandboxFailure("command_transport_unavailable");
        string account = profile.Account;
        launcher = profile.Profile == "host" ? -1 : 0;
        uid = uint.Parse(
            File.ReadLines("/etc/passwd").Single(
                line => line.StartsWith(account + ":", StringComparison.Ordinal)
            ).Split(':')[2],
            System.Globalization.CultureInfo.InvariantCulture
        );
        stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Directory = Path.Combine("/tmp", "orux-" + Guid.NewGuid().ToString("N"));
        const UnixFileMode access = UnixFileMode.UserRead | UnixFileMode.UserWrite
            | UnixFileMode.UserExecute;
        System.IO.Directory.CreateDirectory(Directory, access);
        try
        {
            string path = Path.Combine(Directory, SocketName);
            listener.Bind(new UnixDomainSocketEndPoint(path));
            if (account != Environment.UserName)
            {
                File.SetUnixFileMode(
                    path,
                    UnixFileMode.UserWrite | UnixFileMode.OtherWrite | UnixFileMode.GroupWrite
                );
                File.SetUnixFileMode(
                    Directory,
                    access | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute
                );
            }
            listener.Listen(4);
            _ = Serve(api, run, call, stop.Token);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private async Task Serve(
        ICommandRequests api,
        string run,
        string call,
        CancellationToken token
    )
    {
        try
        {
            for (int i = 0; i < 32; i++)
            {
                using Socket peer = await listener.AcceptAsync(token);
                byte[] credentials = new byte[12];
                // SOL_SOCKET / SO_PEERCRED yields pid, uid, gid.
                if (peer.GetRawSocketOption(1, 17, credentials) != credentials.Length
                    || BitConverter.ToUInt32(credentials, 4) != uid
                    || !Descendant(BitConverter.ToInt32(credentials)))
                    continue;
                using var stream = new NetworkStream(peer);
                await Respond(stream, api, run, call, token);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException
            or SocketException or ObjectDisposedException)
        {
            // A disconnected client cannot cause a replay.
        }
    }

    private static async Task Respond(
        NetworkStream stream,
        ICommandRequests api,
        string run,
        string call,
        CancellationToken token
    )
    {
        byte[] buffer = new byte[16385];
        int size = await stream.ReadAtLeastAsync(buffer, buffer.Length, false, token);
        if (size == buffer.Length)
            return;
        byte[] response;
        try
        {
            using JsonDocument json = JsonDocument.Parse(buffer.AsMemory(0, size));
            token.ThrowIfCancellationRequested();
            object result = api.Request(run, call, json.RootElement);
            response = JsonSerializer.SerializeToUtf8Bytes(
                new { result },
                JsonSerializerOptions.Web
            );
            if (response.Length > 32768)
                response = "{\"error\":\"response_limit\"}"u8.ToArray();
        }
        catch (Exception)
        {
            // Provider, SQL and configuration diagnostics belong outside the command.
            response = "{\"error\":\"request_rejected\"}"u8.ToArray();
        }
        await stream.WriteAsync(response, token);
    }

    public void Dispose()
    {
        stop.Cancel();
        listener.Dispose();
        stop.Dispose();
        File.Delete(Path.Combine(Directory, SocketName));
        System.IO.Directory.Delete(Directory);
    }
}
