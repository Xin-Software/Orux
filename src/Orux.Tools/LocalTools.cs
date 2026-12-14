using Orux.Core;
using Orux.Workflows;
using Microsoft.Extensions.Configuration;
using System.Text;
using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;

namespace Orux.Tools;

/// <summary>Configures a local command tool and its network policy.</summary>
/// <param name="Name">The command tool name.</param>
/// <param name="Executable">The executable to run.</param>
/// <param name="Arguments">The configured command arguments.</param>
/// <param name="Network">The configured network policy.</param>
/// <param name="Targets">The optional allowed network targets.</param>
/// <param name="AllowArguments">Whether the caller can provide command arguments.</param>
public sealed record CommandDefinition(
    string Name,
    string Executable,
    string[] Arguments,
    string Network,
    NetworkTarget[]? Targets = null,
    [property: System.Text.Json.Serialization.JsonIgnore(
        Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault
    )] bool AllowArguments = false
);
/// <summary>Registers and invokes local workspace and command tools.</summary>
public sealed class LocalTools : ILocalToolRunner
{
    private readonly Dictionary<string, CommandDefinition> commands = new(StringComparer.Ordinal);
    private readonly string workspaces;
    private readonly SemaphoreSlim slot = new(1, 1);

    internal List<IRegisteredTool> Capabilities { get; } = [];
    internal bool CommandsEnabled { get; }
    /// <summary>Checks whether a configured command tool exists.</summary>
    public bool Contains(string name) => commands.ContainsKey(name);
    private readonly ProtectedValues secrets;
    /// <summary>Loads local tool configuration and registers its resources.</summary>
    public LocalTools(string? path, string state, Catalog catalog, IConfiguration config)
    {
        CommandsEnabled = path != null;
        secrets = catalog.Secrets;
        if (Environment.UserName == "root")
            throw new InvalidOperationException("Local tools require a non-root service identity");
        workspaces = Path.Combine(state, "workspaces");
        Directory.CreateDirectory(workspaces);
        new CommandRegistry(this, catalog, commands).Register(path, state, config);
    }

    /// <summary>Attaches a text file to a session workspace.</summary>
    public async Task<object> AttachAsync(
        RunSession session,
        JsonElement input,
        CancellationToken token
    )
    {
        if (!session.Workspace)
            throw new ApiError(403, "workspace_unavailable");
        string name;
        try
        {
            name = LocalToolInvocation.FileName(input);
        }
        catch (InvalidDataException)
        {
            throw new ApiError(422, "invalid_file_name");
        }
        string text = Fields.Text(input, "text", 8192) ?? throw new ApiError(422, "missing_text");
        if (Encoding.UTF8.GetByteCount(text) > 8192)
            throw new ApiError(422, "file_size_limit");
        secrets.Reject(text);
        secrets.Reject(name);
        await slot.WaitAsync(token);
        try
        {
            string dir = Path.Combine(workspaces, session.SessionId);
            Directory.CreateDirectory(dir);
            Skills.CheckPath(dir);
            string target = Path.Combine(dir, name);
            if (File.Exists(target))
            {
                if (Encoding.UTF8.GetString(
                    Skills.ReadFile(target, 8192)
                ) != text)
                    throw new ApiError(409, "file_already_exists");
            }
            else
            {
                if (Directory.EnumerateFiles(dir).Take(32).Count() == 32)
                    throw new ApiError(429, "workspace_file_limit");
                string temp = Path.Combine(dir, "." + Guid.NewGuid().ToString("N"));
                try
                {
                    await File.WriteAllTextAsync(temp, text, token);
                    File.Move(temp, target);
                }
                finally { File.Delete(temp); }
            }
            return new { name };
        }
        catch (Exception e)
            when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new ApiError(409, "workspace_unavailable");
        }
        finally { slot.Release(); }
    }

    /// <summary>Executes a local tool within the active run.</summary>
    public async Task<string> Invoke(
        string prompt,
        string run,
        IToolOperations store,
        CancellationToken ct,
        string? toolName = null
    )
    {
        await slot.WaitAsync(ct);
        try
        {
            string call = store.BeginLocalCall(run, toolName);
            using System.Diagnostics.Activity? span = Observability.Source.StartActivity(
                "tool.call"
            );
            try
            {
                var invocation = new LocalToolInvocation(workspaces, commands);
                string result = await invocation.Execute(prompt, run, store, call, ct);
                store.EndLocalCall(run, call, true);
                return result;
            }
            catch
            {
                store.EndLocalCall(run, call, false);
                throw;
            }
        }
        finally { slot.Release(); }
    }
}

file sealed class LocalToolInvocation(
    string workspaces,
    Dictionary<string, CommandDefinition> commands
)
{
    internal async Task<string> Execute(
        string prompt,
        string run,
        IToolOperations store,
        string call,
        CancellationToken ct
    )
    {
        using JsonDocument json = JsonDocument.Parse(prompt);
        JsonElement p = json.RootElement;
        string? op = Fields.Text(p, "operation", 32);
        string workspace = store.Workspace(run);
        string dir = Path.Combine(workspaces, workspace);
        Directory.CreateDirectory(dir);
        Skills.CheckPath(dir);
        switch (op)
        {
            case "list":
                store.DemandResource(run, "tool", "list_files");
                Fields.Object(p, "operation");
                return JsonSerializer.Serialize(
                    Directory.EnumerateFiles(dir).Select(Path.GetFileName).Order().Take(32)
                );
            case "read":
                store.DemandResource(run, "tool", "read_file");
                Fields.Object(p, "operation", "name");
                return new UTF8Encoding(false, true).GetString(
                    Skills.ReadFile(
                    Path.Combine(
                    dir,
                    FileName(p)
                ),
                    8192
                )
                );
            case "write":
                store.DemandResource(run, "tool", "write_file");
                Fields.Object(p, "operation", "name", "text");
                string file = Path.Combine(dir, FileName(p));
                string value = Fields.Text(p, "text", 4096)
                    ?? throw new ApiError(422, "missing_text");
                if (Encoding.UTF8.GetByteCount(value) > 8192)
                    throw new InvalidOperationException("file_size_limit");
                if (File.Exists(file))
                    Skills.CheckPath(file);
                else if (Directory.EnumerateFiles(dir).Take(32).Count() == 32)
                    throw new InvalidOperationException("workspace_file_limit");
                string temp = Path.Combine(dir, "." + Guid.NewGuid().ToString("N"));
                store.LocalIntent(run, call);
                try
                {
                    using (var stream = new FileStream(
                        temp,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None
                    ))
                    {
                        stream.Write(Encoding.UTF8.GetBytes(value));
                        stream.Flush(true);
                    }
                    File.Move(temp, file, true);
                }
                finally { File.Delete(temp); }
                return "written";
            case "command":
                Fields.Object(p, "operation", "command", "stdin");
                if (!commands.TryGetValue(
                    Fields.Text(p, "command", 64) ?? "",
                    out CommandDefinition? command
                ))
                    throw new InvalidOperationException("command_denied");
                store.DemandResource(run, "command", command.Name);
                string stdin = Fields.Text(p, "stdin", 4096) ?? "";
                ProcessObservation result = await SandboxProcess.RunProcess(
                    dir,
                    command,
                    stdin,
                    ct,
                    new SandboxCall(store, run, call, workspace)
                );
                if (result.ExitCode != 0)
                    throw new InvalidOperationException("sandbox_command_failed");
                return result.Stdout;
            default: throw new InvalidOperationException("operation_denied");
        }
    }

    internal static string FileName(JsonElement p)
    {
        string? name = Fields.Text(p, "name", 64);
        if (string.IsNullOrEmpty(name) || !char.IsAsciiLetterOrDigit(
            name[0]
        ) || !name.All(
            c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_'
        ))
            throw new InvalidDataException("Invalid workspace file name");
        return name;
    }
}

/// <summary>Invokes a local tool from a workflow activity.</summary>
[Activity("Orux")]
[Elsa.Workflows.Activities.Flowchart.Attributes.FlowNode("Done")]
public sealed class LocalTool : ModuleActivity<string, string>
{
    /// <inheritdoc />
    protected override async ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input
    )
    {
        string run = context.ExecutionRunId();
        IToolOperations store = context.GetRequiredService<IToolOperations>();
        string result = await context.GetRequiredService<LocalTools>().Invoke(
            input,
            run,
            store,
            OperationTokens.Token(context)
        );
        return (result, "Done");
    }
}
