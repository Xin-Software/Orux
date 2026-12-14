using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;
using Orux.Core;

namespace Orux.Tools;

internal sealed class ProcessTool : GovernedTool
{
    private readonly string state;
    private readonly SandboxLimits limits;
    private readonly Dictionary<
        string,
        (CommandDefinition Command, Resource Resource, string Digest)
    > programs = new();
    protected override CallValue Input { get; }
    public override Resource Resource { get; }
    public override ToolDescriptor Descriptor { get; }

    internal ProcessTool(
        string state,
        CommandDefinition[] commands,
        Catalog catalog,
        SandboxLimits limits
    ) : base(
        catalog.Secrets,
        new SemaphoreSlim(
        1,
        1
    )
    )
    {
        this.state = state;
        this.limits = limits;
        foreach (CommandDefinition command in commands)
        {
            string digest = ToolPackage.SystemDigest(Path.GetFileName(command.Executable));
            string revision = Convert.ToHexStringLower(
                SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(
                new { command, digest }
            )
            )
            );
            var resource = new Resource(
                "process",
                command.Name,
                1,
                revision,
                "Run this configured program with caller-supplied arguments "
                    + "in an isolated workspace snapshot."
            );
            catalog.AddResource(resource, requiresExplicitGrant: true);
            programs.Add(command.Name, (command, resource, digest));
        }
        Input = new(
            "object",
            JsonSerializer.SerializeToElement(
            new
            {
                executable = "string",
                arguments = new { type = "array", items = new { type = "string" } },
                workingDirectory = "string",
                stdin = "string",
                timeoutSeconds = "number"
            }
        ).Deserialize<Dictionary<string, JsonElement>>()
        );
        Descriptor = new(
            "run_process",
            "1",
            "process",
            "native",
            Input.ToolParameters(),
            ProcessObservation.Schema,
            "command",
            "read",
            "none",
            30
        );
        string policy = Convert.ToHexStringLower(
            SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(
            limits
        )
        )
        );
        Resource = new(
            "tool",
            "run_process",
            1,
            policy,
            "Run a granted program by its process resource name with structured arguments "
                + "in the selected workspace."
        )
        { Capabilities = Descriptor };
    }

    protected override async Task<string> Dispatch(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation
    )
    {
        if (!programs.TryGetValue(
            arguments.GetProperty(
            "executable"
        ).GetString()!,
            out (CommandDefinition Command, Resource Resource, string Digest) program
        ))
            throw new InvalidDataException("process_unavailable");
        ledger.RecordResource(run, program.Resource);
        if (ToolPackage.SystemDigest(
            Path.GetFileName(
            program.Command.Executable
        )
        ) != program.Digest)
            throw new InvalidDataException("tool_runtime_revision_changed");
        string workspace = ledger.SelectedWorkspace(run, false);
        if (ledger.WorkspaceDirectory(run) != null)
            throw new InvalidOperationException("tool_requires_full_workspace");
        string directory = arguments.GetProperty("workingDirectory").GetString()!;
        if (directory != ".")
            ContainedFile.Validate(directory);
        string[] argv = arguments.GetProperty(
            "arguments"
        ).EnumerateArray().Select(
            a => a.GetString()!
        ).ToArray();
        int deadline = arguments.GetProperty("timeoutSeconds").GetInt32();
        if (deadline is < 1 or > 30 || argv.Length > 32 || argv.Any(
            a => a.Length > 512 || a.Contains(
            '\0'
        )
        ))
            throw new InvalidDataException("process_argument_limit");
        DirectoryInfo temp = Directory.CreateTempSubdirectory("orux-process-");
        try
        {
            string source = WorkspaceFiles.Source(state, workspace);
            ContainedFile.CopyTree(source, temp.FullName, cancellation);
            using SafeFileHandle check = ContainedFile.DirectoryHandle(temp.FullName, directory);
            CommandDefinition cmd = program.Command with
            {
                Arguments = [.. program.Command.Arguments, .. argv]
            };
            long sequence = 0;
            ProcessObservation observation = await SandboxProcess.RunProcess(
                temp.FullName,
                cmd,
                arguments.GetProperty(
                "stdin"
            ).GetString()!,
                cancellation,
                new SandboxCall(ledger, run, call, workspace),
                deadline,
                outputLimit: 32768,
                packaged: true,
                limits: limits,
                workingDirectory: directory,
                preview: text => ledger.Previews.Update(
                    run,
                    call,
                    Interlocked.Increment(
                    ref sequence
                ),
                    text,
                    process: true
                )
            );
            return observation.Result(ledger, run, call);
        }
        finally { ledger.Previews.Clear(run, call); temp.Delete(true); }
    }
}
