using Orux.Core;

namespace Orux.Application.RunManagement;

internal interface IRunSessionPolicy
{
    void CheckSession(string owner, Submission input);
}

// Child runs inherit the calling workflow's context instead of selecting a root session.
internal sealed class RunSessionPolicy(
    ISessionStateStore tables,
    Catalog Catalog,
    IQueryBus queries,
    BrainProfiles profiles) : IRunSessionPolicy
{
    private void CheckWithoutEnvironment(string version)
    {
        string? error = null;
        foreach (WorkflowRow row in Catalog.DesignFor(version)?.Rows ?? [])
        {
            foreach (string? key in (row.Tools ?? []).Append(row.ToolContract?.Binding))
            {
                if (key == null || Catalog.ToolResource(key)?.Capabilities is not ToolDescriptor
                    { Workspace: "environment" } tool)
                    continue;
                if (tool.Protocol == "command")
                    throw new ApiError(422, "shell_requires_environment");
                error = "tool_requires_environment";
            }
        }
        if (error != null)
            throw new ApiError(422, error);
    }

    public void CheckSession(string owner, Submission input)
    {
        if (input.SessionId == null)
        {
            CheckWithoutEnvironment(input.Version);
            return;
        }
        if (tables.IsChildSession(input.SessionId))
            throw new ApiError(409, "delegated_session_requires_parent");
        if (input.BrainEvent == null
            && tables.HasSession(input.SessionId))
            throw new ApiError(403, "protected_brain_session");
        RunSession session = queries.Get<GetSessionQuery, RunSession>(
            new(owner, input.SessionId)).Require();
        if (session.EnvironmentId is { } environment)
            profiles.CheckEnvironmentRevision(owner, environment, session.SessionId);
        else
            CheckWithoutEnvironment(input.Version);
        if (
            session.Draft
                ? session.Workflow != input.Workflow || session.WorkflowVersion != input.Version
                : Catalog.Version(input.Workflow) != input.Version
        )
            throw new ApiError(409, "session_workflow_mismatch");
    }
}
