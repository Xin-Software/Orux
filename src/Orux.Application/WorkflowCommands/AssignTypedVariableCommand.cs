using System.Text.Json;
using Orux.Core;

namespace Orux.Application.WorkflowCommands;

internal sealed record AssignTypedVariableCommand(
    string Run,
    string Visit,
    WorkflowVariable Variable,
    JsonElement Operand,
    bool Add)
    : ICommand<string>;

internal sealed class AssignTypedVariableHandler(
    LedgerSessions Sessions,
    ContextTables contextTables,
    ExecutionTables executionTables,
    Catalog Catalog,
    LedgerBlockState ledger)
    : ICommandHandler<AssignTypedVariableCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(AssignTypedVariableCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        WorkflowVariable variable = message.Variable;
        JsonElement operand = message.Operand;
        if (ledger.PriorMutation(run, message.Visit, variable.Key) is string prior)
            return Result<string>.Success(prior);
        string context = Sessions.ContextId(run);
        bool scoped =
        variable.Scope == "session"
        && contextTables.Contexts.HasId(context) != null;
        ValueSchema schema = ValueSchema.Compile(variable.Schema);
        if (message.Add)
        {
            string current =
                (
                    scoped
                        ? Sessions.ReadContext(context, variable.Key)
                        : executionTables.BlockValues
                            .ReadAssignTypedVariable(run, variable.Key) as string
                ) ?? throw new InvalidDataException("Uninitialised arithmetic operand.");
            JsonElement left = JsonSerializer.Deserialize<JsonElement>(current);
            schema.Validate(left, variable.Key);
            operand = TypedWorkflow.Add(left, operand, schema.Type);
        }
        schema.Validate(operand, variable.Key, Capacity.Current);
        string output = operand.GetRawText();
        Catalog.Secrets.Reject(output);
        if (scoped)
            Sessions.WriteContext(
                context,
                variable.Key,
                JsonSerializer.Serialize(variable.Schema),
                output);
        else
            executionTables.BlockValues.InsertAssignTypedVariable(run, variable.Key, output);
        executionTables.MutationReceipts.InsertAssignTypedVariable(
            run,
            message.Visit,
            variable.Key,
            output);
        return Result<string>.Success(output);
    }
}
