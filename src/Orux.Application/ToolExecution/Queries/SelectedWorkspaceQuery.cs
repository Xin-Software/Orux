namespace Orux.Application.ToolExecution.Queries;

internal sealed record SelectedWorkspaceQuery(string Run, bool Write)
    : IQuery<string>;

internal sealed class SelectedWorkspaceHandler(WorkspaceAccessReader reader)
    : ISyncQueryHandler<SelectedWorkspaceQuery, string>
{
    /// <inheritdoc />
    public Result<string> Handle(SelectedWorkspaceQuery message, CancellationToken cancellation)
        => Result<string>.Success(reader.Read(message));
}

internal sealed class WorkspaceAccessReader(
    IRunMetadataReader metadata,
    IInvocationReader invocationData,
    SessionsReader Sessions,
    Catalog Catalog,
    ResourceAccessReader resources)
{
    internal string Read(SelectedWorkspaceQuery message)
    {
        string run = message.Run;
        var association =
            metadata.SelectedWorkspace(Sessions.SessionRun(run)).Select(row => new
            {
                Id = row.Workspace,
                Revision = row.Revision,
                Holder = row.Holder,
                Environment = row.Environment,
            }).SingleOrDefault()
                ?? throw new InvalidOperationException("workspace_required");
        if (association.Holder != (invocationData.TraceParent(run).SingleOrDefault()?.Root ?? run))
            throw new InvalidOperationException("workspace_checkout_required");
        if (Catalog.Access.Find("workspace", association.Id)?.Revision != association.Revision)
            throw new InvalidOperationException("workspace_revision_changed");
        resources.Read(new(run, "workspace", association.Id));
        if (message.Write)
        {
            if (Sessions.DelegatedReadOnly(run) || association.Environment is string environment
                && Catalog.Access.Find("environment", environment)?.Capabilities
                    is not EnvironmentPolicy { Access: "write" })
                throw new InvalidOperationException("workspace_read_only");
            resources.Read(new(run, "workspace-write", association.Id));
        }
        return association.Id;
    }
}
