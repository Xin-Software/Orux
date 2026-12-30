using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunManagement;

internal sealed class RunSetup(
    ICommitActions commits,
    IExecutionChanges executionChanges,
    IExecutionStore executionData,
    Catalog Catalog,
    GrantAuthority Access,
    ExecutionLimitPinning Effort,
    BrainAdmission AdmissionQueue,
    ISessionStateStore checkouts,
    ResourceGrants resourceGrants,
    RunSignals runSignals) : IRunSetup
{
    public string? RefreshPolicy()
    {
        Catalog.Access.Providers?.Refresh();
        return Catalog.RunPolicyRevision;
    }

    public void Initialize(string owner, Submission input, string id)
    {
        if (input.GrantId != null)
            Access.BindGrant(input, id);
        if (input.BrainEvent != null)
        {
            Effort.PinExecutionLimits(id);
            AdmissionQueue.AttachActivation(input, id);
        }
        if (input.SessionId != null)
            checkouts.RequestCheckout(id, input.SessionId);
        if (input.SessionId == null && Catalog.DesignFor(input.Version) is { Data: { } data })
        {
            foreach (WorkflowVariable variable in data.Variables.Where(
                v => v.InitialValue.ValueKind != JsonValueKind.Undefined && v.Scope == "session"))
                executionData.InitializeVariable(
                    id,
                    variable.Key,
                    variable.InitialValue.GetRawText());
        }

        if (Catalog.Access.For(owner) is { } grants)
            resourceGrants.SaveScope(id, "", grants);
        resourceGrants.SaveProviderSnapshot(id, owner);
        executionChanges.Changed(id);
        commits.AfterCommit(runSignals.Wake);
    }
}

internal interface IRunSetup
{
    string? RefreshPolicy();
    void Initialize(string owner, Submission input, string id);
}
