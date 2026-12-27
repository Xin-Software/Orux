using Orux.Core;

namespace Orux.Application.WorkflowCommands;

/// <summary>Requests the permit trial operation.</summary>
public sealed record PermitTrialCommand(
    string Parent,
    CallableWorkflow Target,
    string Grant,
    bool Create)
    : ICommand<int>;

internal sealed class PermitTrialHandler(
    Catalog Catalog,
    ProcedureGrantReader procedureGrantReader,
    WorkflowTables workflowTables)
    : ICommandHandler<PermitTrialCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(PermitTrialCommand message, CancellationToken cancellation)
    {
        CallableWorkflow target = message.Target;
        if (procedureGrantReader.Read(new ProcedureGrantQuery(
                message.Parent,
                target.Workflow,
                message.Create)) != message.Grant
            || !ManagedPublication.Pure(Catalog.DesignFor(target.Version)))
            throw new ApiError(403, "forbidden");
        return Result<int>.Success(workflowTables.ProcedureTrials.InsertPermitTrial(
                   message.Parent,
                   target.Binding,
                   message.Grant,
                   message.Create));
    }
}
