using System.Security.Cryptography;
using System.Text;

namespace Orux.Application.ToolExecution;

/// <summary>Provides ledger tool operations operations.</summary>
internal sealed partial class ToolOperations
{
    /// <summary>Prevents replay of the same completed command after a weekly wait.</summary>
    public string BeginCommand(string run, string command) =>
        commands.Send<BeginCommandCommand, string>(
            new BeginCommandCommand(run, command)).Require();

    internal static string CommandDigest(string command) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(command)));
}
