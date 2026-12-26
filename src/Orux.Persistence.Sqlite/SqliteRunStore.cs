using System.Text.Json;
using Orux.Core;
using Orux.Core.Messaging;

namespace Orux.Persistence.Sqlite;

internal sealed class SqliteRunStore(
    SqliteWriteContext writer,
    Catalog Catalog,
    GrantAuthority Access,
    EffortHistory Effort,
    BrainAdmission AdmissionQueue,
    SessionCheckouts checkouts,
    SqliteToolOperations Tools,
    SqliteSessions Sessions,
    BrainProfiles profiles,
    Action wake) : IRunStore
{
    /// <inheritdoc />
    public Run? Prior(string owner, string key, string fingerprint) =>
        writer.Queries.Get<FindPriorRunQuery, Run?>(
            new FindPriorRunQuery(owner, key, fingerprint)).Value;

    /// <inheritdoc />
    public Run InsertRun(string owner, Submission input)
    {
        Catalog.Access.Providers?.Refresh();
        string id = Guid.NewGuid().ToString("N");
        writer.Execution.Runs.InsertRun(
            id,
            owner,
            input.Key,
            input.Workflow,
            input.Version,
            input.Prompt,
            SqliteRunLifecycle.Now(),
            input.SessionId,
            input.Fingerprint,
            Catalog.RunPolicyRevision);
        if (input.GrantId != null)
            Access.BindGrant(input, id);
        if (input.BrainEvent != null)
        {
            Effort.PinExecutionLimits(id);
            AdmissionQueue.AttachActivation(input, id);
        }
        if (input.SessionId != null)
            checkouts.Request(id, input.SessionId);
        if (Catalog.DesignFor(input.Version) is { Data: { } data })
        {
            foreach (
                WorkflowVariable? variable in data.Variables.Where(
                    v =>
                    input.SessionId == null
                    && v.InitialValue.ValueKind != JsonValueKind.Undefined
                    && v.Scope == "session"))
                writer.Execution.BlockValues.InsertRun(
                    id,
                    variable.Key,
                    variable.InitialValue.GetRawText());
        }

        if (Catalog.Access.For(owner) is { } grants)
            Tools.SaveScope(id, "", grants);
        Tools.SaveProviderSnapshot(id, owner);
        writer.Changed(id);
        writer.AfterCommit(wake);
        return writer.Queries.Get<GetRunQuery, Run>(new GetRunQuery(owner, id)).Value;
    }

    /// <inheritdoc />
    public void CheckAdmission(string owner, Submission input)
    {
        if (Convert.ToInt64(
            writer.Execution.Runs.ReadCheckAdmission()) >= 256)
            throw new ApiError(429, "capacity");
        if (Convert.ToInt64(writer.Execution.Runs.Count()) >= 10000)
            throw new ApiError(429, "retained_run_capacity");
        CheckSession(owner, input);
    }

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

    private void CheckSession(string owner, Submission input)
    {
        if (input.SessionId == null)
        {
            CheckWithoutEnvironment(input.Version);
            return;
        }
        if (
            writer.Session.ChildSessions.HasSession(input.SessionId)
            != null
        )
            throw new ApiError(409, "delegated_session_requires_parent");
        if (input.BrainEvent == null
            && writer.Session.Sessions.HasSession(input.SessionId) != null)
            throw new ApiError(403, "protected_brain_session");
        RunSession session = Sessions.Session(owner, input.SessionId);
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
