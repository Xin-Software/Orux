namespace Orux.Application.Runs.Commands;

internal sealed record AdmitCallsCommand(
    string Parent,
    string Visit,
    string Bookmark,
    IReadOnlyList<WorkflowCall> Calls,
    bool Tools,
    TaskPermit? Permit)
    : ICommand<List<Invocation>>;

internal sealed class AdmitCallsHandler(
    Catalog Catalog,
    EnvironmentSelection environmentSelection,
    LocalCallAdmission localCallAdmission,
    ResourceGrants resourceGrants,
    ReadInvocationsReader readInvocationsReader,
    IRunMetadataReader metadata,
    IInvocationStore invocationData,
    IExecutionChanges changes,
    RunCreation creation,
    ChildAdmission childAdmission,
    WorkflowValidation workflowValidation)
    : ISyncCommandHandler<AdmitCallsCommand, List<Invocation>>
{
    /// <inheritdoc />
    public Result<List<Invocation>> Handle(
        AdmitCallsCommand message,
        CancellationToken cancellation)
    {
        string parent = message.Parent;
        string visit = message.Visit;
        string bookmark = message.Bookmark;
        IReadOnlyList<WorkflowCall> calls = message.Calls;
        bool tools = message.Tools;
        if (
            calls.Count < 1
            || calls.Count > Catalog.CallLimits.Batch
            || calls.Select(c => c.Key).Distinct().Count() != calls.Count
        )
            throw new InvalidDataException("invalid_call_batch");
        if (!localCallAdmission.OperationAdmitted(
            parent))
            throw new InvalidOperationException(
                "caller_unavailable");
        string owner =
            metadata.GetOwnerById(parent)
            ?? throw new InvalidOperationException("caller_unavailable");
        string root =
            invocationData.GetRootByChild(parent)
            ?? parent;
        int depth =
            Convert.ToInt32(
                invocationData.GetDepthByChild(parent)) + 1;
        foreach (WorkflowCall call in calls)
        {
            CallableWorkflow target = workflowValidation.ValidateCall(parent, call);
            if (workflowValidation.ExistingCall(parent, visit, bookmark, call, target))
                continue;
            if (creation.Capacity.Rejection != null)
                throw new InvalidOperationException("invocation_limit");
            workflowValidation.CheckCallLimits(
                parent, invocationData.BudgetRoot(parent), depth, tools);
            var input = new Submission(
                target.Workflow,
                target.Version,
                call.Input,
                Guid.NewGuid().ToString("N"),
                null,
                target.Revision);
            Run child = creation.Insert(owner, input);
            resourceGrants.InheritProviderSnapshot(parent, child.RunId);
            invocationData.AdmitChild(
                child.RunId,
                parent,
                root,
                depth,
                visit,
                call.Key,
                target.Binding,
                target.Revision,
                bookmark,
                tools,
                System.Diagnostics.Activity.Current?.SpanId.ToString());
            (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
            resourceGrants.InheritScope(
                owner,
                parent,
                child.RunId,
                block?.Run == parent ? block.Value.Block : null,
                target);
            childAdmission.AssignChildContext(
                owner,
                parent,
                child,
                root,
                call,
                tools,
                block,
                message.Permit);
            environmentSelection.WriteResolution(
                parent,
                new("workflow", target.Name, 1, target.Revision, target.Description));
            changes.Changed(parent);
            changes.Changed(child.RunId);
        }
        return Result<List<Invocation>>.Success(
            readInvocationsReader.Read(
                new ReadInvocationsQuery(parent, visit, bookmark, After: null, Limit: null)));
    }
}
