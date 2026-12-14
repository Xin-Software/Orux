using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Orux.Core;

namespace Orux.Tools;

internal sealed class CommandRegistry(
    LocalTools local,
    Catalog catalog,
    Dictionary<string, CommandDefinition> commands
)
{
    internal void Register(string? path, string state, IConfiguration config)
    {
        var text = new CallValue("string");
        Add(
            new("tool", "list_files", 1, "v1", "List session attachments"),
            "list",
            new("array", Items: text),
            "session-read",
            "none"
        );
        Add(
            new("tool", "read_file", 1, "v1", "Read a session attachment"),
            "read",
            text,
            "session-read",
            "none",
            "name"
        );
        if (local.CommandsEnabled)
            Add(
                new("tool", "write_file", 1, "v1", "Write a session attachment"),
                "write",
                text,
                "session-write",
                "none",
                "name",
                "text"
            );
        if (path == null)
            return;
        CommandDefinition[] entries =
            JsonSerializer.Deserialize<CommandDefinition[]>(
                Skills.ReadFile(path, 16384),
                JsonSerializerOptions.Web
            ) ?? throw new InvalidDataException("Missing commands");
        if (entries.Length > 16)
            throw new InvalidDataException("Too many commands");
        string ceiling = config["ORUX_NETWORK"] ?? "none";
        if (ceiling is not ("none" or "whitelist" or "yes"))
            throw new InvalidDataException("Unknown host network policy");
        string[] allowed = (config["ORUX_NETWORK_TARGETS"] ?? "").Split(
            ',',
            StringSplitOptions.RemoveEmptyEntries
        );
        foreach (CommandDefinition c in entries)
        {
            ValidateNetwork(c, ceiling, allowed);
            ValidateCommand(c);
            commands.Add(c.Name, c);
            string digest = Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(c))
            );
            Add(
                new("command", c.Name, 1, digest, $"Named command with {c.Network} network access"),
                "command",
                text,
                "session-read",
                c.Network,
                "stdin"
            );
        }
        RegisterProcessTool(state, config);
        if (entries.Length == 0)
            return;
        foreach (string required in new[] { "/usr/bin/bwrap", "/usr/bin/prlimit" })
            if (!File.Exists(required))
                throw new InvalidDataException($"Missing required local tool {required}");
    }

    private void RegisterProcessTool(string state, IConfiguration config)
    {
        CommandDefinition[] flexible = commands.Values.Where(c => c.AllowArguments).ToArray();
        if (flexible.Any(c => c.Network != "none"))
            throw new InvalidDataException(
                "Commands allowing caller arguments require isolated networking."
            );
        if (flexible.Length > 0)
        {
            var processTool = new ProcessTool(state, flexible, catalog, SandboxLimits.From(config));
            catalog.AddResource(processTool.Resource, requiresExplicitGrant: true);
            local.Capabilities.Add(processTool);
        }
    }

    private static void ValidateNetwork(CommandDefinition c, string ceiling, string[] allowed)
    {
        NetworkTarget[] targets = c.Targets ?? [];
        bool validPolicy = c.Network switch
        {
            "none" => targets.Length == 0,
            "yes" => ceiling == "yes" && targets.Length == 0,
            "whitelist" => ceiling != "none" && targets.Length is > 0 and <= 8,
            _ => false,
        };
        if (
            !validPolicy
            || targets.Select(t => t.Name).Distinct().Count() != targets.Length
            || targets
                .Select(t => t.Endpoint().ToString())
                .Any(t => ceiling != "yes" && !allowed.Contains(t))
        )
            throw new InvalidDataException("Command exceeds host network policy");
    }

    private static void ValidateCommand(CommandDefinition c)
    {
        if (c.Name.Length is 0 or > 64 || !c.Name.All(char.IsAsciiLetterOrDigit))
            throw new InvalidDataException("Invalid command configuration");
        if (
            !c.Executable.StartsWith("/usr/bin/", StringComparison.Ordinal)
            || Path.GetFileName(c.Executable) != c.Executable[9..]
            || !File.Exists(c.Executable)
        )
            throw new InvalidDataException("Invalid command configuration");
        if (c.Arguments.Length > 32 || c.Arguments.Any(a => a.Length > 512))
            throw new InvalidDataException("Invalid command configuration");
    }

    private void Add(
        Resource resource,
        string operation,
        CallValue output,
        string access,
        string network,
        params string[] fields
    )
    {
        var schema = new CallValue(
            "object",
            fields.ToDictionary(f => f, _ => JsonSerializer.SerializeToElement("string"))
        );
        var tool = new NativeTool(
            resource,
            schema,
            output,
            access,
            network,
            (args, run, ledger, token) =>
            {
                Dictionary<string, object?> payload = args.Deserialize<
                    Dictionary<string, object?>
                >()!;
                payload["operation"] = operation;
                if (operation == "command")
                    payload["command"] = resource.Id;
                return local.Invoke(
                    JsonSerializer.Serialize(payload),
                    run,
                    ledger,
                    token,
                    operation == "command" ? "command:" + resource.Id : resource.Id
                );
            }
        );
        local.Capabilities.Add(tool);
        catalog.AddResource(
            tool.Resource,
            requiresExplicitGrant: resource.Type == "command"
                && commands[resource.Id].AllowArguments
        );
    }
}
