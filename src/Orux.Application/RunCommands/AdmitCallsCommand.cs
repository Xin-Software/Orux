using Orux.Core;

namespace Orux.Application.RunCommands;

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
    LedgerToolOperations Tools,
    ReadInvocationsReader readInvocationsReader,
    ExecutionTables executionTables,
    GrantTables grantTables,
    LedgerStorage writer,
    RunCreation creation,
    WorkflowCalls ledger)
    : ICommandHandler<AdmitCallsCommand, List<Invocation>>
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
        if (!Tools.OperationAdmitted(
            parent))
            throw new InvalidOperationException(
                "caller_unavailable");
        string owner =
            executionTables.Runs.GetOwnerById(parent)
                as string
            ?? throw new InvalidOperationException("caller_unavailable");
        string root =
            executionTables.Invocations.GetRootByChild(parent) as string
            ?? parent;
        int depth =
            Convert.ToInt32(
                executionTables.Invocations.GetDepthByChild(parent)) + 1;
        foreach (WorkflowCall call in calls)
        {
            CallableWorkflow target = ledger.ValidateCall(parent, call);
            if (ledger.ExistingCall(parent, visit, bookmark, call, target))
                continue;
            if (creation.Capacity.Rejection != null)
                throw new InvalidOperationException("invocation_limit");
            ledger.CheckCallLimits(parent, writer.BudgetRoot(parent), depth, tools);
            var input = new Submission(
                target.Workflow,
                target.Version,
                call.Input,
                Guid.NewGuid().ToString("N"),
                null,
                target.Revision);
            Run child = creation.Insert(owner, input);
            Tools.InheritProviderSnapshot(parent, child.RunId);
            executionTables.Invocations.InsertAdmitCalls(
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
            grantTables.GrantRuns.InsertAdmitCalls(child.RunId, parent);
            IEnumerable<string[]> inherited = new[]
            {
                    Tools.Scope(parent, ""),
                    block?.Run == parent ? Tools.Scope(parent, block.Value.Block) : null,
                    Catalog.Access.For(owner)?.ToArray(),
                }.OfType<string[]>();
            Tools.SaveScope(
                child.RunId,
                "",
                inherited.Aggregate(target.Grants.AsEnumerable(), (a, b) => a.Intersect(b)));
            ledger.AssignChildContext(
                owner,
                parent,
                child,
                root,
                call,
                tools,
                block,
                message.Permit);
            Tools.WriteResolution(
                parent,
                new("workflow", target.Name, 1, target.Revision, target.Description));
            writer.Changed(parent);
            writer.Changed(child.RunId);
        }
        return Result<List<Invocation>>.Success(
            readInvocationsReader.Read(
                new ReadInvocationsQuery(parent, visit, bookmark, After: null, Limit: null)));
    }
}
