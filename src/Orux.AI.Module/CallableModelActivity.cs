using Orux.Core;
using Orux.Workflows;
using System.Text.Json;
using System.Text.Json.Nodes;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Models;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Orux.AI;

/// <summary>
/// Runs model turns with local tools and uses a durable bookmark to wait for workflow calls.
/// </summary>
public abstract class CallableModelActivity : DynamicModuleActivity
{
    /// <summary>Defers execution when the model can invoke a workflow.</summary>
    protected override async ValueTask<bool> Defer(
        ActivityExecutionContext context,
        WorkflowRow row,
        string input
    )
    {
        if (row.Kind != "Intelligent Dispatch"
            && row.Tools?.Any(t => t.StartsWith("workflow:", StringComparison.Ordinal)) != true)
            return false;
        List<ChatMessage> messages = context.GetRequiredService<WorkflowModel>()
            .Messages(row, input, context.ExecutionRunId());
        await Turn(context, row, messages, 0);
        return true;
    }

    /// <summary>Invokes the configured model and returns its result on the done port.</summary>
    public override async ValueTask<(string, string)> InvokeAsync(
        ActivityExecutionContext context,
        string input
    ) =>
        (
            await context.GetRequiredService<IWorkflowModel>().Invoke(Row(context), input, context),
            "done"
        );

    private async ValueTask<ModelTurn> RequestTurn(
        ActivityExecutionContext c,
        WorkflowRow row,
        List<ChatMessage> messages
    )
    {
        string run = c.ExecutionRunId();
        Catalog catalog = c.GetRequiredService<Catalog>();
        IResourceUse resources = c.GetRequiredService<IResourceUse>();
        WorkflowModel model = c.GetRequiredService<WorkflowModel>();
        using GuardedClient client = model.OpenClient(row, run, c);
        var targets = new Dictionary<string, CallableWorkflow>(StringComparer.Ordinal);
        var tools = new List<AITool>();
        foreach (string grant in row.Tools!)
        {
            if (catalog.TryCallable(grant, out CallableWorkflow? target))
            {
                resources.DemandResource(run, "workflow", target.Name);
                targets.Add(target.Name, target);
                tools.Add(
                    AIFunctionFactory.CreateDeclaration(
                        target.Name,
                        target.Description,
                        ModelParameters(target.Input, row.ArgumentsFor(grant)),
                        null
                    )
                );
            }
            else
                tools.Add(model.Bind(grant, c));
        }
        if (tools.Select(t => t.Name).Distinct().Count() != tools.Count)
            throw new InvalidDataException("duplicate_tool_name");
        IReadOnlyList<ChatMessage> response;
        string? checkpoint = null;
        if (row.Kind == "Intelligent Dispatch")
        {
            response = (
                await client.GetResponseAsync(
                    messages,
                    new ChatOptions
                    {
                        Tools = tools,
                        ToolMode = tools.Count > 0 ? ChatToolMode.RequireAny : null,
                        AllowMultipleToolCalls = false
                    },
                    OperationTokens.Token(c)
                )
            ).Messages.ToArray();
        }
        else
        {
            // This MAF version supports external declarations alongside locally invoked functions.
#pragma warning disable MAAI001
            var agent = new ChatClientAgent(
                client,
                new ChatClientAgentOptions
                {
                    ChatOptions = new ChatOptions { Tools = tools },
                    EnableInvocableFunctionBypassing = true,
                }
            );
#pragma warning restore MAAI001
            string? prior = c.GetProperty<string>("agentSession")
                ?? model.PriorAgentSession(row, c);
            using JsonDocument? doc = prior == null ? null : JsonDocument.Parse(prior);
            AgentSession session =
                doc == null
                    ? await agent.CreateSessionAsync(OperationTokens.Token(c))
                    : await agent.DeserializeSessionAsync(
                        doc.RootElement,
                        cancellationToken: OperationTokens.Token(c)
                    );
            AgentResponse turn = await agent.RunAsync(
                messages,
                session,
                cancellationToken: OperationTokens.Token(c)
            );
            response = turn.Messages.ToArray();
            checkpoint = (
                await agent.SerializeSessionAsync(
                    session,
                    cancellationToken: OperationTokens.Token(c)
                )
            ).GetRawText();
        }
        if (response.SelectMany(m => m.Contents)
            .OfType<FunctionCallContent>()
            .Any(call => call.Exception != null))
        {
            throw ValueSchema.Error(
                "arguments",
                "The provider returned malformed function arguments."
            );
        }
        return new(response.ToArray(), checkpoint);
    }

    private sealed record ModelTurn(ChatMessage[] Messages, string? Checkpoint);

    private async ValueTask Turn(
        ActivityExecutionContext c,
        WorkflowRow row,
        List<ChatMessage> messages,
        int round
    )
    {
        c.SetProperty("operationRound", round);
        if (Operation != null)
        {
            c.SetProperty("modelOperation", true);
            await StartOperation(c, row, JsonSerializer.Serialize(messages, WorkflowDesign.Json));
            return;
        }
        await CompleteTurn(c, row, await RequestTurn(c, row, messages), round);
    }

    internal override async ValueTask<OperationOutput> ExecuteOperation(
        ActivityExecutionContext c,
        string input
    )
    {
        if (!c.GetProperty<bool>("modelOperation"))
            return await base.ExecuteOperation(c, input);
        List<ChatMessage> messages = JsonSerializer.Deserialize<List<ChatMessage>>(
            input,
            WorkflowDesign.Json
        )!;
        string output = JsonSerializer.Serialize(
            await RequestTurn(c, Row(c), messages),
            WorkflowDesign.Json
        );
        return new(output, "$model");
    }

    internal override ValueTask CompleteOperation(
        ActivityExecutionContext c,
        OperationOutput output
    ) =>
        output.Outcome == "$model"
            ? CompleteTurn(
                c,
                Row(c),
                JsonSerializer.Deserialize<ModelTurn>(output.Value, WorkflowDesign.Json)!,
                c.GetProperty<int>("operationRound")
            )
            : base.CompleteOperation(c, output);

    private async ValueTask CompleteTurn(
        ActivityExecutionContext c,
        WorkflowRow row,
        ModelTurn turn,
        int round
    )
    {
        string run = c.ExecutionRunId();
        Catalog catalog = c.GetRequiredService<Catalog>();
        WorkflowModel model = c.GetRequiredService<WorkflowModel>();
        Dictionary<string, CallableWorkflow> targets = (row.Tools ?? [])
            .Where(t => catalog.TryCallable(t, out _))
            .Select(
                t =>
                {
                    catalog.TryCallable(t, out CallableWorkflow? target);
                    return target!;
                }
            )
            .ToDictionary(t => t.Name);
        ChatMessage[] response = turn.Messages;
        string? checkpoint = turn.Checkpoint;
        FunctionCallContent[] pending =
            (
                row.Kind == "Intelligent Dispatch"
                    ? response.SelectMany(m => m.Contents)
                    : response.LastOrDefault()?.Contents ?? []
            ).OfType<FunctionCallContent>().ToArray();
        if (pending.Length == 0)
        {
            if (row.Kind == "Intelligent Dispatch")
                throw ValueSchema.Error(
                    "dispatch",
                    "Select exactly one assigned callable workflow."
                );
            string text = response.LastOrDefault()?.Text ?? "";
            model.ValidateResult(row, text);
            if (checkpoint != null)
                model.SaveAgentSession(row, c, checkpoint);
            await Follow(c, row, text, ["done"]);
            return;
        }
        if (row.Kind == "Intelligent Dispatch"
            && pending.Length > 1
            && catalog.UsesTypedData(c.GetRequiredService<IBlockState>().BlockVersion(run)))
        {
            throw new InvalidDataException("dispatch_requires_single_call")
            {
                Data = { ["orux.diagnostic"] = "call_count" }
            };
        }
        if (checkpoint != null)
            catalog.Secrets.Reject(checkpoint);
        if (checkpoint != null && System.Text.Encoding.UTF8.GetByteCount(checkpoint) > 65536)
            throw new InvalidDataException("session_limit");
        WorkflowCall[] batch = pending
            .Select(
                call =>
                {
                    if (
                        string.IsNullOrEmpty(call.CallId)
                        || !targets.TryGetValue(call.Name, out CallableWorkflow? target)
                    )
                        throw ValueSchema.Error(
                            "dispatch",
                            "The response selected an unknown callable."
                        );
                    JsonElement args = JsonSerializer.SerializeToElement(call.Arguments);
                    if (row.ArgumentsFor(target.Binding) is { } bound)
                    {
                        IBlockState db = c.GetRequiredService<IBlockState>();
                        var typed = new TypedWorkflow(
                            catalog.DesignFor(db.BlockVersion(run))!,
                            catalog
                        );
                        OperationalLookup values = WorkflowValues.ReadOperational(c);
                        Dictionary<string, JsonElement> fields =
                            args.Deserialize<Dictionary<string, JsonElement>>()
                            ?? throw new InvalidDataException("invalid_tool_arguments");
                        if (bound.Keys.Any(fields.ContainsKey))
                            throw ValueSchema.Error(
                                "arguments",
                                "A model cannot supply workflow-owned arguments."
                            );
                        foreach ((string key, ValueBinding binding) in bound)
                            fields.Add(key, typed.ResolveValue(binding, values));
                        args = JsonSerializer.SerializeToElement(fields);
                    }
                    return new WorkflowCall(
                        round + "/" + call.CallId,
                        target.Binding,
                        target.Input.ToolInput(args)
                    );
                }
            )
            .ToArray();
        string bookmark = WorkflowCall.WaitId(run, c.Id, round);
        c.GetRequiredService<IWorkflowInvocations>().BeginCalls(run, c.Id, bookmark, batch, true);
        c.SetProperty("agentSession", checkpoint);
        c.SetProperty("callRound", round);
        c.CreateBookmark(new CreateBookmarkArgs { BookmarkId = bookmark, Callback = ResumeTools });
    }

    internal static JsonElement ModelParameters(
        CallValue input,
        Dictionary<string, ValueBinding>? bound
    )
    {
        JsonElement parameters = input.ToolParameters();
        if (bound == null)
            return parameters;
        JsonObject schema = JsonNode.Parse(parameters.GetRawText())!.AsObject();
        if (schema["enum"] != null)
            throw new InvalidDataException("Cannot project enumerated objects.");
        foreach (string key in bound.Keys)
            schema["properties"]!.AsObject().Remove(key);
        if (schema["required"] is JsonArray required)
            for (int i = required.Count - 1; i >= 0; i--)
                if (bound.ContainsKey(required[i]!.GetValue<string>()))
                    required.RemoveAt(i);
        return JsonSerializer.SerializeToElement(schema);
    }

    private async ValueTask ResumeTools(ActivityExecutionContext c)
    {
        WorkflowRow row = Row(c);
        IWorkflowInvocations calls = c.GetRequiredService<IWorkflowInvocations>();
        IReadOnlyList<Invocation> receipts = calls.Consume(c.ExecutionRunId(), c.Id);
        if (row.Kind == "Intelligent Dispatch"
            && receipts is [var operationalReceipt]
            && operationalReceipt.Operational is { } operation)
        {
            if (operationalReceipt.State is not ("failed" or "cancelled")
                || operationalReceipt.InvalidOutput)
                throw new InvalidDataException("Invalid operational receipt.");
            await Propagate(c, row, operation);
            return;
        }
        if (receipts.Count == 0 || receipts.Any(
            r => r.InvalidOutput
                || r.State is "uncertain" or "interrupted"
                || r.Operational != null && r.State is not ("failed" or "cancelled")
        ))
            throw new InvalidDataException("workflow_tool_integrity_failure");
        try
        {
            if (receipts.Any(r => r.State != "completed" && r.Operational == null))
                throw new InvalidDataException("workflow_tool_execution_terminated");
            if (receipts.Any(
                r => r.State != "completed"
                    && !(row.Kind == "Managed Agent"
                        && (r.State == "failed" || r.State == "cancelled" && r.Operational != null))
            ))
                throw new InvalidDataException("workflow_tool_failed");
            if (row.Kind == "Intelligent Dispatch")
            {
                Catalog catalog = c.GetRequiredService<Catalog>();
                if (receipts is not [var receipt]
                    || !catalog.TryCallable(receipt.Binding, out CallableWorkflow? target))
                    throw new InvalidDataException("invalid_inference_receipt");
                JsonElement value = JsonSerializer.SerializeToElement(
                    target.DecodeResult(receipt.Outcome, receipt.Output!)
                );
                string assignment = row.ToolAssignmentIds?.GetValueOrDefault(receipt.Binding)
                    ?? throw new InvalidDataException("unknown_callable_assignment");
                string outcome = receipt.Outcome
                    ?? throw new InvalidDataException("missing_callable_outcome");
                await Follow(
                    c,
                    row,
                    value.GetRawText(),
                    [WorkflowOutcome.PortId(assignment, outcome)]
                );
                return;
            }
            var content = receipts
                .Select(
                    r =>
                    (AIContent)
                        new FunctionResultContent(
                            ProviderCallId(r),
                            r.Operational is { } operationResult
                                ? ModelOperation(operationResult)
                                : c.GetRequiredService<Catalog>().TryCallable(
                                    r.Binding,
                                    out CallableWorkflow? target
                                )
                                    ? target.ModelResult(r.Outcome, r.Output!)
                                    : throw new InvalidDataException("callable_unavailable")
                        )
                )
                .ToList();
            await Turn(c, row, [new(ChatRole.Tool, content)], c.GetProperty<int>("callRound") + 1);
        }
        catch (Exception e)
            when (KnownOperational(e)
                && !OperationTokens.Token(c).IsCancellationRequested
            )
        {
            await Fail(
                c,
                row,
                e.GetType().Name,
                e.Data.Contains("orux.value") ? "contract_invalid" : "activity_failed",
                e.Data["orux.diagnostic"] as string
            );
        }
    }

    internal static JsonElement ModelOperation(OperationalValue<JsonElement> operation) =>
        operation switch
        {
            OperationalFailure failure => JsonSerializer.SerializeToElement(
                new { status = "failure", failure },
                WorkflowDesign.Json
            ),
            OperationalCancelled cancelled => JsonSerializer.SerializeToElement(
                new { status = "cancelled", evidence = cancelled.Evidence },
                WorkflowDesign.Json
            ),
            _ => throw new InvalidDataException("Invalid operational tool result.")
        };

    private static string ProviderCallId(Invocation receipt) =>
        receipt.Key[(receipt.Key.IndexOf('/') + 1)..];
}
