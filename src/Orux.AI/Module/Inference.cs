using Orux.Application.Resources.Commands;
using Orux.Application.Accounting;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Brain;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Runs;
using Orux.Application.Workflows;
using System.ClientModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Orux.AI;

internal sealed class GuardedClient(
    IChatClient client,
    ICommandBus store,
    ExecutionLimits runLimits,
    string run,
    RequestAdmission admission,
    Action? release = null,
    float? temperature = null,
    string? reasoning = null,
    bool disableReasoningWithTools = false,
    Action<ChatOptions>? configure = null) : DelegatingChatClient(client)
{
    internal Action<ChatOptions, ChatMessage[]>? PrepareTools { get; set; }
    internal ExecutionPreviews? Previews { get; set; }
    internal JsonElement? ResponseSchema { get; set; }
    internal RequestAdmission Admission => admission;

    internal bool CompactTools { get; set; }
    internal bool CompactHistory { get; set; }
    internal bool AuthoritativeContext { get; set; }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options = options?.Clone() ?? new ChatOptions();
        configure?.Invoke(options);
        ChatMessage[] request = messages.ToArray();
        PrepareTools?.Invoke(options, request);
        ConfigureLimits(options);
        if (admission.Manager?.Sections != null)
            admission.Summarise = SummariseAsync;
        (string attempt, ChatMessage[] history, int estimate, int reservation) =
            await admission.ReserveAsync(
                request,
                options,
                AuthoritativeContext,
                CompactHistory,
                CompactTools,
                ResponseSchema,
                cancellationToken);
        using System.Diagnostics.Activity? span = Observability.Source.StartActivity(
            "provider.call");
        span?.SetTag("orux.attempt.id", attempt);
        span?.SetTag("orux.input.estimated", estimate);
        span?.SetTag("orux.input.reserved", reservation);
        using CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(runLimits.ProviderSeconds));
        long started = Stopwatch.GetTimestamp();
        ChatResponse response;
        try
        {
            if (Previews == null)
                response = await base.GetResponseAsync(history, options, deadline.Token);
            else
                response = await Stream(history, options, deadline.Token, attempt);
        }
        catch (Exception ex)
        {
            string reason = ProviderFailure.Reason(ex, cancellationToken);
            double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (reason == "provider_access_denied")
            {
                // The provider rejected authentication before model work could start.
                store.Settle(run, attempt, 0, 0, elapsedMs: elapsed, finish: reason);
                store.SetReason(run, reason);
                throw new InvalidOperationException(reason);
            }
            store.Settle(run, attempt, null, null, elapsedMs: elapsed, finish: reason);
            store.SetReason(run, reason);
            throw new InvalidOperationException("provider_outcome_uncertain");
        }
        ResponseSettlement.Accept(
            store,
            run,
            response,
            attempt,
            started,
            admission.EstimatedInput,
            AuthoritativeContext);
        span?.SetTag("orux.input.reported", response.Usage?.InputTokenCount);
        return response;
    }

    private async Task<string?> SummariseAsync(
        ChatMessage[] messages,
        int cap,
        CancellationToken cancellation)
    {
        using var helper = new GuardedClient(
            InnerClient,
            store,
            runLimits,
            run,
            admission.ForSummary(cap),
            temperature: temperature,
            reasoning: reasoning,
            configure: configure);
        ChatResponse response = await helper.GetResponseAsync(messages, new(), cancellation);
        return response.Messages is [{ Role: var role, Contents: [TextContent text] }]
            && role == ChatRole.Assistant ? text.Text : null;
    }

    private void ConfigureLimits(ChatOptions options)
    {
        if (temperature.HasValue)
            options.Temperature = temperature;
        if (disableReasoningWithTools
            && options.Tools is { Count: > 0 }
            && reasoning is not (null or "none"))
        {
            store.SetReason(run, "unsupported_reasoning_with_tools");
            throw new InvalidDataException("unsupported_reasoning_with_tools");
        }
        string? effort = disableReasoningWithTools && options.Tools is { Count: > 0 }
            ? "none"
            : reasoning;
        if (effort != null)
            options.Reasoning = new() { Effort = Enum.Parse<ReasoningEffort>(effort, true) };
    }

    private async Task<ChatResponse> Stream(
        ChatMessage[] history,
        ChatOptions options,
        CancellationToken cancellationToken,
        string attempt)
    {
        try
        {
            return await ResponsePreview.Read(
                base.GetStreamingResponseAsync(history, options, cancellationToken),
                this,
                run,
                attempt);
        }
        finally
        {
            Previews!.Clear(run, attempt);
        }
    }
    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    // The host owns the shared underlying client.
    private Action? onRelease = release;
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Interlocked.Exchange(ref onRelease, null)?.Invoke();
    }
}

file static class ResponseSettlement
{
    internal static void Accept(
        ICommandBus store,
        string run,
        ChatResponse response,
        string attempt,
        long started,
        bool estimatedInput,
        bool authoritativeContext)
    {
        string? rejection = RequestContext.Rejection(response);
        if (!store.SettleReported(
            run,
            attempt,
            response.Usage?.InputTokenCount,
            response.Usage?.OutputTokenCount,
            response.Usage?.CachedInputTokenCount,
            response.Usage?.ReasoningTokenCount,
            Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                rejection ?? response.FinishReason?.Value,
                estimatedInput,
                CacheReporting.Read(response))
        )
        {
            store.SetReason(run, "usage_uncertain");
            throw new InvalidOperationException("usage_uncertain");
        }
        if (rejection != null)
        {
            store.SetReason(run, rejection);
            throw new InvalidOperationException(rejection);
        }
        if (authoritativeContext)
            RequestContext.Validate(response);
        store.RecordModelResponse(run, attempt, ModelEvidence.Response(response));
        if (response.FinishReason == ChatFinishReason.Length
            || response.FinishReason == ChatFinishReason.ContentFilter)
        {
            store.SetReason(run, "incomplete_completion");
            throw new InvalidOperationException("incomplete_completion");
        }
    }
}

file static class ProviderFailure
{
    internal static string Reason(Exception ex, CancellationToken cancellationToken)
    {
        string reason =
            ex.GetBaseException() is ProviderTransport.ResponseLimitException
                ? "provider_response_limit"
                : ex switch
                {
                    ClientResultException { Status: 401 or 403 } => "provider_access_denied",
                    ClientResultException { Status: 404 } => "provider_model_unavailable",
                    ClientResultException { Status: 429 } => "provider_rate_limited",
                    ClientResultException { Status: 400 or 422 } => "provider_request_rejected",
                    OperationCanceledException when !cancellationToken.IsCancellationRequested =>
                        "provider_timeout",
                    _ => "usage_uncertain",
                };
        return reason;
    }
}

file sealed class ResponsePreview
{
    internal static async Task<ChatResponse> Read(
        IAsyncEnumerable<ChatResponseUpdate> stream,
        GuardedClient client,
        string run,
        string attempt)
    {
        var updates = new List<ChatResponseUpdate>();
        var preview = new ResponsePreview();
        int bytes = 0;
        await foreach (ChatResponseUpdate update in stream)
        {
            bytes += JsonSerializer.SerializeToUtf8Bytes(update.Contents).Length;
            if (updates.Count >= 16384 || bytes > Capacity.Current.ResponseBytes)
                throw new InvalidDataException("stream_response_limit");
            updates.Add(update);
            preview.Append(update, client.Previews!, run, attempt, updates.Count);
        }
        ChatResponse response = updates.ToChatResponse();
        if (response.FinishReason == null)
            throw new InvalidDataException("incomplete_stream");
        return response;
    }
    private readonly StringBuilder preview = new();
    private bool expose = true;
    private long nextPreview;

    internal void Append(
        ChatResponseUpdate update,
        ExecutionPreviews previews,
        string run,
        string attempt,
        int count)
    {
        // Expose only assistant text, excluding reasoning and function arguments.
        if (update.Role != null && update.Role != ChatRole.Assistant)
            expose = false;
        if (expose)
            foreach (TextContent part in update.Contents.OfType<TextContent>())
            {
                if (preview.Length + part.Text.Length > 8192)
                {
                    expose = false;
                    break;
                }
                preview.Append(part.Text);
            }
        if (
            expose
            && update.Contents.OfType<TextContent>().Any()
            && Environment.TickCount64 >= nextPreview)
        {
            string text = preview.ToString();
            if (text.Contains("<think", StringComparison.OrdinalIgnoreCase))
                expose = false;
            if (expose)
                previews.Update(run, attempt, count, text);
            nextPreview = Environment.TickCount64 + 75;
        }
    }
}

internal sealed class RequestAdmission(
    ICommandBus store,
    ExecutionLimits runLimits,
    string run,
    int? outputCap,
    int? inputCap,
    int contextBytes,
    Func<CancellationToken, Task<InferenceCapabilities>> discover,
    ContextSections? profile = null)
{
    internal ContextWorkflowAssignment? Manager { get; set; }

    internal SummaryRequest? Summarise { get; set; }

    internal RequestAdmission ForSummary(int cap) => new(
        store,
        runLimits,
        run,
        Math.Min(outputCap ?? cap, cap),
        inputCap,
        contextBytes,
        discover);

    internal bool EstimatedInput => inputCap == null;

    internal async Task<(string, ChatMessage[], int, int)> ReserveAsync(
        ChatMessage[] history,
        ChatOptions options,
        bool authoritative,
        bool compact,
        bool compactTools,
        JsonElement? schema,
        CancellationToken cancellationToken)
    {
        InferenceCapabilities model = await discover(cancellationToken);
        if (runLimits.Weekly != null && model.UsageReporting != "reported")
        {
            store.SetReason(run, "weekly_unsupported_provider");
            throw new InvalidOperationException("weekly_unsupported_provider");
        }
        int? contextTokens = model.ContextTokens;
        OutputLimit output = SelectOutput(model);
        var request = new RequestContext(
            store,
            run,
            contextBytes,
            inputCap,
            contextTokens,
            outputCap == null ? 1 : output.Tokens ?? 1,
            compactTools)
        { Sections = Manager?.Sections?.Resolve(profile, contextTokens) };
        (history, int estimate) = await request.PrepareAsync(
            history,
            options,
            authoritative,
            compact,
            schema,
            Summarise,
            cancellationToken);
        int reservation = inputCap ?? estimate;
        cancellationToken.ThrowIfCancellationRequested();
        int? remaining = contextTokens - estimate;
        if (remaining < model.MaxOutputTokens || model.MaxOutputTokens == null)
            output = output.Narrow(remaining, "context");
        ModelReservation reserved = Reserve(
            output with { Context = (estimate, contextTokens), Sections = Report(request.Report) },
            reservation,
            ModelEvidence.Prompt(history, options));
        options.MaxOutputTokens = reserved.Output.Tokens;
        return (reserved.Attempt, history, estimate, reservation);
    }

    private SectionReport? Report(SectionReport? report) =>
        report != null ? report with { ManagerRevision = Manager?.Revision } : null;

    private OutputLimit SelectOutput(InferenceCapabilities model)
    {
        var output = new OutputLimit(outputCap, outputCap == null ? "provider" : "configured");
        bool bounded = runLimits.CumulativeOutput != null || runLimits.Weekly != null;
        if (outputCap != null || model.RequiresOutputLimit || bounded)
            output = output.Narrow(model.MaxOutputTokens, "model");
        if (model.RequiresOutputLimit && output.Tokens == null && model.ContextTokens == null
            && !bounded)
            throw new InvalidDataException("missing_model_output_limit");
        return output;
    }

    private ModelReservation Reserve(
        OutputLimit output,
        int reservation,
        List<PromptPart> prompt)
    {
        try
        {
            return store.ReserveModel(run, reservation, output, prompt);
        }
        catch (InvalidOperationException ex)
        {
            if (ex.Message == "output_budget_limit")
            {
                store.SetReason(run, ex.Message);
                throw RequestContext.TokenLimit(
                    "The execution has no remaining output tokens.");
            }
            if (ex.Message == "input_budget_limit")
            {
                store.SetReason(run, ex.Message);
                throw RequestContext.TokenLimit(
                    $"Cannot reserve {reservation} input tokens within the remaining "
                        + "execution budget.");
            }
            store.SetReason(
                run,
                ex.Message is "provider_call_limit" or "usage_uncertain"
                    or "discovery_request_limit" || ex.Message.StartsWith(
                        "weekly_",
                        StringComparison.Ordinal)
                    ? ex.Message
                    : "budget_exhausted");
            throw;
        }
    }
}

file sealed class RequestContext(
    ICommandBus store,
    string run,
    int contextBytes,
    int? inputCap,
    int? contextTokens,
    int outputCap,
    bool compactTools = false)
{
    internal ContextSections? Sections { get; init; }
    internal SectionReport? Report { get; private set; }

    internal static InvalidDataException TokenLimit(string message)
    {
        InvalidDataException error = ValueSchema.Error("inference", message);
        error.Data["orux.diagnostic"] = "capacity:" + message;
        return error;
    }

    internal async Task<(ChatMessage[], int)> PrepareAsync(
        ChatMessage[] history,
        ChatOptions options,
        bool authoritative,
        bool compact,
        JsonElement? schema,
        SummaryRequest? summarise,
        CancellationToken cancellation)
    {
        if (authoritative)
            Validate(options, compact);
        int byteLimit = Math.Min(contextBytes, Capacity.Current.RequestBytes);
        JsonElement? providerSchema = schema is { } response
            ? ValueSchema.Compile(response).ProviderSchema()
            : null;
        if (providerSchema is { } declaredResponse)
            options.ResponseFormat = ChatResponseFormat.ForJsonSchema(
                declaredResponse,
                "workflow_response");
        var cost = RequestCost.Declarations(options, providerSchema);
        foreach (ChatMessage message in history)
            cost += RequestCost.Message(message);
        int ceiling = Math.Min(
            inputCap ?? int.MaxValue,
            contextTokens - outputCap ?? int.MaxValue);
        if (Sections != null)
        {
            var plan = new SectionPlan(history, ref cost, Sections);
            int count = plan.ProjectedCount;
            int prior = cost.Bytes;
            if (summarise != null && plan.Local)
            {
                var rolling = new RollingSummary(store, run, summarise, byteLimit, ceiling);
                cost = await plan.CompactAsync(rolling, cost, cancellation);
            }
            history = plan.Render(byteLimit, ceiling, ref cost);
            Report = plan.Report();
            if (history.Length < count)
                store.RecordCompaction(run, count - history.Length, prior, cost.Bytes);
        }
        else if (compact || compactTools)
        {
            RequestCost before = cost;
            int count = history.Length;
            history = RequestCost.Select(
                history,
                ref cost,
                byteLimit,
                ceiling,
                compactTools);
            if (history.Length < count)
                store.RecordCompaction(run, count - history.Length, before.Bytes, cost.Bytes);
        }
        int requestBytes = cost.Bytes;
        Observability.RequestBytes.Record(requestBytes);
        if (requestBytes > byteLimit)
        {
            store.RecordRefusal(run, "context_limit", byteLimit, requestBytes, "bytes");
            Capacity.Check("inference request", requestBytes, byteLimit);
        }
        return (history, EstimateTokens(history, cost));
    }

    private int EstimateTokens(ChatMessage[] history, RequestCost cost)
    {
        int images = history.Sum(m => m.Contents.OfType<DataContent>().Count());
        if (images > 0 && (contextTokens != null || inputCap != null))
        {
            store.SetReason(run, "image_cost_unknown");
            throw RequestContext.TokenLimit(
                "Unknown image token cost with a configured token window or input cap.");
        }
        int estimate = checked(cost.Tokens + 1024 * images);
        if (inputCap is { } cap && estimate > cap)
        {
            store.RecordRefusal(run, "profile_input_limit", cap, estimate, "tokens");
            throw RequestContext.TokenLimit(
                $"Estimated input {estimate} exceeds profile input cap {cap} tokens.");
        }
        int reserve = Sections == null ? 1 : outputCap;
        if (contextTokens is { } window && estimate > window - reserve)
        {
            store.RecordRefusal(run, "token_window_limit", window, estimate, "tokens");
            throw RequestContext.TokenLimit(
                $"Estimated input {estimate} plus {outputCap} reserved output exceeds "
                    + $"model window {window} tokens.");
        }
        return estimate;
    }

    private static void Validate(ChatOptions options, bool compact)
    {
        if (options.ConversationId != null || options.ContinuationToken != null
            || options.Instructions != null || compact)
            throw ValueSchema.Error(
                "context",
                "Provider-managed history and injected instructions are unavailable " +
                "for Custom activities.");
    }

    internal static string? Rejection(ChatResponse response) =>
        (response.RawRepresentation as StatelessResponses.Receipt)?.Rejection;

    private static bool Supported(object? raw) =>
        raw is StatelessResponses.Receipt || ContextMessages.PortableRaw(raw);

    internal static void Validate(ChatResponse response)
    {
        if (response.ConversationId != null || response.ContinuationToken != null
            || response.AdditionalProperties is { Count: > 0 }
            || !Supported(response.RawRepresentation))
            throw ValueSchema.Error(
                "context",
                "This provider returned unsupported metadata or opaque continuation state.");
    }
}

file static class ModelEvidence
{
    internal static List<PromptPart> Prompt(ChatMessage[] history, ChatOptions options)
    {
        var prompt = new List<PromptPart>();
        if (options.Instructions != null)
            prompt.Add(new("instructions", options.Instructions));
        AddMessages(prompt, history, includeOmissions: true);
        foreach (AIFunctionDeclaration tool in options.Tools?.OfType<AIFunctionDeclaration>() ?? [])
            prompt.Add(
                new(
                    "tool definition",
                    tool.Name,
                    JsonSerializer.SerializeToElement(
                        new { tool.Description, parameters = tool.JsonSchema })));
        return prompt;
    }
    // Optional inspection evidence is separate from the mandatory attempt and
    // conversation checkpoint. Hidden reasoning and provider internals are excluded.
    internal static List<PromptPart> Response(ChatResponse response)
    {
        var parts = new List<PromptPart>();
        AddMessages(parts, response.Messages, includeOmissions: false);
        return parts;
    }

    private static void AddMessages(
        List<PromptPart> prompt,
        IEnumerable<ChatMessage> history,
        bool includeOmissions)
    {
        foreach (ChatMessage message in history)
            foreach (AIContent part in message.Contents)
            {
                switch (part)
                {
                    case TextContent text:
                        prompt.Add(new(message.Role.Value, text.Text));
                        break;
                    case FunctionCallContent call:
                        prompt.Add(
                            new(
                                message.Role.Value,
                                "Tool call",
                                JsonSerializer.SerializeToElement(
                                    new { call.CallId, call.Name, call.Arguments })));
                        break;
                    case FunctionResultContent result:
                        prompt.Add(
                            new(
                                message.Role.Value,
                                "Tool result",
                                JsonSerializer.SerializeToElement(
                                    new
                                    {
                                        result.CallId,
                                        result.Result,
                                        InvocationRun = result.AdditionalProperties?
                                            .GetValueOrDefault("orux.invocation"),
                                    })));
                        break;
                    default:
                        if (includeOmissions)
                            prompt.Add(new(message.Role.Value, $"[{part.GetType().Name} omitted]"));
                        break;
                }
            }
    }
}
internal sealed class FixtureClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ChatMessage last = messages.Last();
        if (last.Text == "fixture.wait")
            return WaitForCancellation(cancellationToken);
        ChatMessage message = Reply(last, messages, options);
        return Task.FromResult(
            new ChatResponse(message)
            {
                Usage = last.Text == "fixture.missing_usage"
                    ? null
                    : new UsageDetails
                    {
                        InputTokenCount = 24,
                        OutputTokenCount = 12,
                        CachedInputTokenCount = 2,
                        ReasoningTokenCount = 1,
                    },
            });
    }

    private static ChatMessage Reply(
        ChatMessage last,
        IEnumerable<ChatMessage> messages,
        ChatOptions? options)
    {
        if (last.Role != ChatRole.Tool && options?.Tools?.OfType<AIFunctionDeclaration>()
            .FirstOrDefault(t => t is not AIFunction) is { } callable)
            return InvokeWorkflow(callable, last);
        if (last.Role != ChatRole.Tool && options?.Tools?.OfType<RegisteredFunction>()
            .FirstOrDefault(t => t.FixtureJson) is { } registered)
            return InvokeRegistered(registered, last);
        if (last.Contents.OfType<FunctionResultContent>()
            .FirstOrDefault(t => t.CallId == "fixture-registered") is { } observed)
            return new(ChatRole.Assistant, observed.Result?.ToString() ?? "");
        return ReplyToTool(last, messages, options);
    }

    private static ChatMessage InvokeWorkflow(AIFunctionDeclaration callable, ChatMessage last)
    {
        JsonElement fields = callable.JsonSchema.GetProperty("properties");
        bool text = fields.TryGetProperty("input", out JsonElement input)
            && input.TryGetProperty("type", out JsonElement type)
            && type.ValueKind == JsonValueKind.String && type.ValueEquals("string");
        // A plain operator request does not supply arguments for a structured tool.
        if (!text && last.Text?.TrimStart().StartsWith('{') != true)
            return new(ChatRole.Assistant, "fixture: " + last.Text);
        Dictionary<string, object?> arguments = text
            ? new Dictionary<string, object?> { ["input"] = last.Text }
            : JsonSerializer.Deserialize<Dictionary<string, object?>>(last.Text!)!;
        // An orientation is a stimulus, not an argument list for the first available tool.
        if (arguments.ContainsKey("stage") && arguments.ContainsKey("eventId")
            && arguments.TryGetValue("message", out object? message)
            && !fields.TryGetProperty("eventId", out _))
            return new(ChatRole.Assistant, "fixture: " + message);
        return new(
            ChatRole.Assistant,
            [new FunctionCallContent("fixture-workflow", callable.Name, arguments)]);
    }

    private static ChatMessage InvokeRegistered(RegisteredFunction registered, ChatMessage last)
    {
        return new(
            ChatRole.Assistant,
            [
                new FunctionCallContent(
                    "fixture-registered",
                    registered.Name,
                    JsonSerializer.Deserialize<Dictionary<string, object?>>(last.Text!)!),
            ]);
    }

    private static ChatMessage ReplyToTool(
        ChatMessage last,
        IEnumerable<ChatMessage> messages,
        ChatOptions? options)
    {
        if (options?.Tools?.Any(t => t.Name == "service_name") == true
            && last.Role != ChatRole.Tool)
            return new(
                ChatRole.Assistant,
                [new FunctionCallContent("fixture-name", "service_name")]);
        if (last.Contents.OfType<FunctionResultContent>()
            .FirstOrDefault(t => t.CallId == "fixture-workflow") is { } receipt)
            return Receipt(receipt, options, messages);
        // The offline fixture deliberately keeps the supplied pin on comparison turns.
        if (last.Text?.StartsWith("{\"stage\":\"attention\",", StringComparison.Ordinal) == true)
            return new(ChatRole.Assistant, "{}");
        string reply = last.Role == ChatRole.Tool ? "orux" : "fixture: " + last.Text;
        return new(ChatRole.Assistant, reply);
    }

    private static ChatMessage Receipt(
        FunctionResultContent receipt,
        ChatOptions? options,
        IEnumerable<ChatMessage> messages)
    {
        // Simulate a model selecting the logical child value for a requested
        // structured response. Text-mode fixtures retain the complete tool receipt.
        string result = receipt.Result?.ToString() ?? "";
        bool structured = options?.ResponseFormat is ChatResponseFormatJson || messages.Any(
                m => m.Role == ChatRole.System
                    && m.Text?.StartsWith(
                        "Return a JSON value matching this schema: ",
                        StringComparison.Ordinal) == true);
        if (structured
            && JsonSerializer.Deserialize<JsonElement>(result) is
            { ValueKind: JsonValueKind.Object } envelope
            && envelope.TryGetProperty("outcome", out _)
            && envelope.TryGetProperty("value", out JsonElement value))
            result = value.GetRawText();
        return new(ChatRole.Assistant, result);
    }
    private static async Task<ChatResponse> WaitForCancellation(CancellationToken ct)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        throw new InvalidOperationException("unreachable");
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public object? GetService(Type type, object? key = null) => null;
    public void Dispose()
    {
    }
}
