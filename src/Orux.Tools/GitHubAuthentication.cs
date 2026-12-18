using System.ComponentModel;
using System.Diagnostics;

namespace Orux.Tools;

internal static class GitHubAuthentication
{
    internal static async Task<string> Read(CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
            throw new SandboxFailure("cancelled");
        var start = new ProcessStartInfo("gh", "auth token --hostname github.com")
        {
            UseShellExecute = false,
            WorkingDirectory = "/",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // Resolve the service account's login, never an unrelated CI or server token.
        start.Environment.Remove("GH_TOKEN");
        start.Environment.Remove("GITHUB_TOKEN");
        start.Environment["GH_PROMPT_DISABLED"] = "1";
        start.Environment["GH_NO_UPDATE_NOTIFIER"] = "1";
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using Process process = Process.Start(start) ?? throw Unavailable();
            process.StandardInput.Close();
            try
            {
                Task<string> output = process.StandardOutput.ReadToEndAsync(deadline.Token);
                Task errors = process.StandardError.BaseStream.CopyToAsync(
                    Stream.Null,
                    deadline.Token
                );
                await Task.WhenAll(output, errors, process.WaitForExitAsync(deadline.Token));
                string token = (await output).TrimEnd('\r', '\n');
                if (process.ExitCode != 0 || token.Length is 0 or > 4096
                    || token.Any(c => c is < '!' or > '~'))
                    throw Unavailable();
                return token;
            }
            finally
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch (Exception error) when (error is (InvalidOperationException
                    or Win32Exception) && process.HasExited)
                { /* The process exited between the check and Kill. */
                }
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            throw new SandboxFailure("cancelled");
        }
        catch (Exception e) when (e is Win32Exception or IOException
            or InvalidOperationException or OperationCanceledException)
        {
            throw Unavailable();
        }
    }

    private static SandboxFailure Unavailable() => new("github_auth_unavailable");
}
