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
    SessionsReader sessionsReader,
    SessionContexts sessionContexts,
    IContextStore contextStore,
    IExecutionStore executionStore,
    Catalog Catalog,
    BlockMutations blockMutations)
    : ISyncCommandHandler<AssignTypedVariableCommand, string>
{
    /// <inheritdoc />
    public Result<string> Handle(AssignTypedVariableCommand message, CancellationToken cancellation)
    {
        string run = message.Run;
        WorkflowVariable variable = message.Variable;
        JsonElement operand = message.Operand;
        if (blockMutations.PriorMutation(run, message.Visit, variable.Key) is string prior)
            return Result<string>.Success(prior);
        string context = sessionsReader.ContextId(run);
        bool scoped =
        variable.Scope == "session"
        && contextStore.HasId(context);
        ValueSchema schema = ValueSchema.Compile(variable.Schema);
        if (message.Add)
        {
            string current =
                (
                    scoped
                        ? sessionContexts.ReadContext(context, variable.Key)
                        : executionStore.ReadAssignTypedVariable(run, variable.Key)
                ) ?? throw new InvalidDataException("Uninitialised arithmetic operand.");
            JsonElement left = JsonSerializer.Deserialize<JsonElement>(current);
            schema.Validate(left, variable.Key);
            operand = TypedWorkflow.Add(left, operand, schema.Type);
        }
        schema.Validate(operand, variable.Key, Capacity.Current);
        string output = operand.GetRawText();
        Catalog.Secrets.Reject(output);
        if (scoped)
            sessionContexts.WriteContext(
                context,
                variable.Key,
                JsonSerializer.Serialize(variable.Schema),
                output);
        else
            executionStore.SetBlockVariable(run, variable.Key, output);
        executionStore.RecordVariableMutation(
            run,
            message.Visit,
            variable.Key,
            output);
        return Result<string>.Success(output);
    }
}
