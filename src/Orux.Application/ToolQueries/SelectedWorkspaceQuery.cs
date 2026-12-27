using Orux.Core;

namespace Orux.Application.ToolQueries;

internal sealed record SelectedWorkspaceQuery(string Run, bool Write)
    : IQuery<string>;

internal sealed class SelectedWorkspaceHandler(
    IExecutionReader executionReader,
    ILedgerReader ledgerReader,
    LedgerSessions Sessions,
    Catalog Catalog,
    LedgerToolOperations ledger)
    : ISyncQueryHandler<SelectedWorkspaceQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(SelectedWorkspaceQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        lock (ledgerReader.Sync)
        {
            var association =
                executionReader.SelectedWorkspace(Sessions.SessionRun(run)).Select(row => new
                {
                    Id = row.Workspace,
                    Revision = row.Revision,
                    Holder = row.Holder,
                    Environment = row.Environment,
                }).SingleOrDefault()
                    ?? throw new InvalidOperationException("workspace_required");
            if (association.Holder != ledger.Calls.TraceParent(run).Root)
                throw new InvalidOperationException("workspace_checkout_required");
            if (Catalog.Access.Find("workspace", association.Id)?.Revision != association.Revision)
                throw new InvalidOperationException("workspace_revision_changed");
            ledger.DemandResource(run, "workspace", association.Id);
            if (message.Write)
            {
                if (Sessions.DelegatedReadOnly(run) || association.Environment is string environment
                    && Catalog.Access.Find("environment", environment)?.Capabilities
                        is not EnvironmentPolicy { Access: "write" })
                    throw new InvalidOperationException("workspace_read_only");
                ledger.DemandResource(run, "workspace-write", association.Id);
            }
            return Result<string>.Success(association.Id);
        }
    }
}
