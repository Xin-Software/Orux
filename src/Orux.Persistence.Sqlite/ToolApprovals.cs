using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    private (string Proposal, string Digest) ToolProposal(
        string run,
        string visit,
        Resource tool,
        JsonElement arguments
    )
    {
        DemandResource(run, tool.Type, tool.Id);
        ToolDescriptor descriptor = (ToolDescriptor)tool.Capabilities!;
        if (descriptor.Workspace == "environment")
        {
            EnvironmentAccess selected = ResolveEnvironment(run, false);
            string body = JsonSerializer.Serialize(
                new
                {
                    run,
                    visit,
                    tool = tool.Id,
                    tool.Revision,
                    arguments,
                    environment = selected.Environment,
                    environmentRevision = selected.Revision,
                    selected.Workspace,
                    access = AccessMode(selected),
                    descriptor.Network,
                },
                JsonSerializerOptions.Web
        );
            return (body, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body))));
        }
        string? workspace =
            descriptor.Workspace == "none"
                ? null
                : SelectedWorkspace(run, descriptor.Workspace == "write");
        string proposal = JsonSerializer.Serialize(
            new
            {
                run,
                visit,
                tool = tool.Id,
                tool.Revision,
                arguments,
                workspace,
                access = descriptor.Workspace,
                descriptor.Network
            },
            JsonSerializerOptions.Web
        );
        return (proposal, Convert.ToHexStringLower(
            SHA256.HashData(
            Encoding.UTF8.GetBytes(
            proposal
        )
        )
        ));
    }

    /// <summary>Stages a one-time approval for the proposed tool call.</summary>
    public void StageToolApproval(
        string run,
        string visit,
        string block,
        Resource tool,
        JsonElement arguments,
        string? operationId = null
    ) => writer.Write(
        () =>
    {
        string id = operationId ?? visit;
        (string? proposal, string? digest) = ToolProposal(run, id, tool, arguments);
        writer.Exec(
            "INSERT INTO block_questions VALUES($0,$1,$2,'confirm',$3,$4,$5," +
            "'staged',NULL,NULL,NULL,$6,$7,$8)",
            id,
            run,
            block,
            "Approve " + tool.Id + " once?",
            proposal,
            "[\"approve\",\"reject\"]",
            Now(),
            DateTimeOffset.UtcNow.AddHours(
                1
            ).ToString(
                "O"
            ),
            visit
        );
        writer.Exec("INSERT INTO tool_approvals VALUES($0,$1,NULL)", id, digest);
        writer.Changed(run);
        return 0;
    }
    );

    /// <summary>Consumes a matching approval before running a tool call.</summary>
    public void ConsumeToolApproval(
        string run,
        string call,
        Resource tool,
        JsonElement arguments
    ) => writer.Write(
        () =>
    {
        (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
        if (block?.Run != run)
            throw new InvalidOperationException("tool_approval_required");
        string id = ToolInvocationScope.ApprovalId ?? block.Value.Visit;
        (string _, string? digest) = ToolProposal(run, id, tool, arguments);
        if (!OperationAdmitted(run) || writer.Exec(
            """
            UPDATE tool_approvals SET call=$0
            WHERE call IS NULL AND digest=$1 AND visit=$2 AND EXISTS
            (SELECT 1 FROM block_questions q JOIN runs r ON r.id=q.run
             WHERE q.id=$2 AND q.run=$3 AND q.visit=$5 AND q.state='resolved'
            AND q.answer='approve' AND q.expires>$4)
            """,
            call,
            digest,
            id,
            run,
            Now(),
            block.Value.Visit
        ) != 1)
            throw new InvalidOperationException("tool_approval_required");
        writer.Changed(run);
        return 0;
    }
    );
}
