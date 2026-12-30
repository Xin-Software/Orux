using System.Security.Cryptography;
using System.Text.Json;

namespace Orux.Application.Runs;

/// <summary>A validated request to start a workflow run.</summary>
/// <param name="Workflow">The selected workflow identifier.</param>
/// <param name="Version">The workflow revision selected for execution.</param>
/// <param name="Prompt">The submitted prompt or serialized input value.</param>
/// <param name="Key">The idempotency key for the submission.</param>
/// <param name="SessionId">The session associated with the run, when supplied.</param>
/// <param name="Fingerprint">A digest of the requested workflow, input, and session.</param>
public sealed record Submission(
    string Workflow,
    string Version,
    string Prompt,
    string Key,
    string? SessionId,
    string Fingerprint)
{
    /// <summary>Gets the grant identifier.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? GrantId { get; init; }
    /// <summary>Gets the brain event.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? BrainEvent { get; init; }

    /// <summary>Validates the request and resolves its workflow and revision.</summary>
    public static Submission Parse(
        JsonElement data,
        string? key,
        string? fallback,
        IQueryBus queries,
        Catalog catalog,
        string owner) => ParseForGrant(data, key, queries, catalog, owner, null, fallback);

    /// <summary>Parses a submission for grant validation.</summary>
    public static Submission ParseForGrant(
        JsonElement data,
        string? key,
        IQueryBus queries,
        Catalog catalog,
        string owner,
        string? grantId,
        string? fallback = null)
    {
        Fields.Object(data, "workflow", "workflowVersion", "input", "idempotencyKey", "sessionId");
        string? sessionId = Fields.Text(data, "sessionId", 64);
        string? requestedWorkflow = Fields.Text(data, "workflow", 128);
        string? requestedVersion = Fields.Text(data, "workflowVersion", 128);
        (string? supplied, bool typed, JsonElement input) = ReadInput(data);
        string prompt = supplied ?? "";
        catalog.Secrets.Reject(prompt);
        string? bodyKey = Fields.Text(data, "idempotencyKey", 128);
        if (key != null && bodyKey != null && key != bodyKey)
            throw new ApiError(422, "inconsistent_key");
        string stableKey = Fields.Key(key ?? bodyKey);
        if (grantId != null)
            stableKey = grantId + " " + stableKey;
        string fingerprint = (typed ? "json-" : "") + Convert.ToHexString(
            SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(
                    new { requestedWorkflow, requestedVersion, prompt, sessionId })));
        if (queries.Get<FindPriorRunQuery, Run?>(
            new(owner, stableKey, fingerprint)).Require() is { } prior)
            return new(
                prior.Workflow,
                prior.WorkflowVersion,
                prompt,
                stableKey,
                sessionId,
                fingerprint)
            { GrantId = grantId };
        RunSession? session = sessionId == null ? null :
            queries.Get<GetSessionQuery, RunSession>(new(owner, sessionId)).Require();
        (string workflow, string version) = Resolve(
            requestedWorkflow,
            session,
            queries,
            catalog,
            owner,
            fallback);
        if (catalog.DesignFor(version) is { } graph)
            ValidateEntry(graph, typed, prompt, supplied, input);
        else if (typed || supplied == null)
            throw new ApiError(422, "prompt_required");
        if (requestedVersion != null && requestedVersion != version)
            throw new ApiError(422, "unknown_version");
        return new(workflow, version, prompt, stableKey, sessionId, fingerprint)
        {
            GrantId = grantId,
        };
    }

    private static (string?, bool, JsonElement) ReadInput(JsonElement data)
    {
        string? supplied = null;
        bool typed = false;
        if (data.TryGetProperty("input", out JsonElement input))
        {
            typed = input.TryGetProperty("value", out JsonElement value);
            Fields.Object(input, typed ? "value" : "prompt");
            supplied = typed ? value.GetRawText() : Fields.Text(input, "prompt", 8192);
        }
        return (supplied, typed, input);
    }

    private static (string, string) Resolve(
        string? requestedWorkflow,
        RunSession? session,
        IQueryBus queries,
        Catalog catalog,
        string owner,
        string? fallback)
    {
        string workflow =
            requestedWorkflow
            ?? (session?.Workflow is { Length: > 0 } preferred ? preferred : null)
            ?? queries.Get<DefaultQuery, string?>(new(owner)).Require()
            ?? fallback
            ?? throw new ApiError(422, "workflow_required");
        if (session is { Draft: true } && workflow != session.Workflow)
            throw new ApiError(409, "draft_workflow_mismatch");
        if (session is { Draft: false, WorkflowVersion: null } && workflow == session.Workflow)
            throw new ApiError(409, "workflow_version_unavailable");
        string version = session is { Draft: true }
            ? session.WorkflowVersion!
            : catalog.Version(workflow);
        if (
            session != null
            && catalog.Builtins.GetValueOrDefault(workflow) != version
            && !catalog.Known(version))
            throw new ApiError(409, "workflow_version_unavailable");
        return (workflow, version);
    }

    private static void ValidateEntry(
        WorkflowDesign graph,
        bool typed,
        string prompt,
        string? supplied,
        JsonElement input)
    {
        WorkflowRow entry = graph.Entry;
        if (graph.Data != null && graph.Callable is { Input.Type: "schema" } callable)
            ValidateCallable(callable, typed, prompt, entry);
        else if (entry is { Kind: "Text input", ResponseSchema: { } answer })
            ValidateAnswer(typed, input, answer);
        else if (typed)
            throw new ApiError(422, "unexpected_typed_input");
        else if (WorkflowDesign.Human(entry.Kind))
            ValidateHuman(entry, supplied, prompt);
        else if (supplied != null)
            throw new ApiError(422, "entry_requires_start");
    }

    private static void ValidateCallable(
        CallableContract callable,
        bool typed,
        string prompt,
        WorkflowRow entry)
    {
        if (!typed)
            throw new ApiError(422, "typed_input_required");
        try
        {
            callable.Input.Validate(prompt, Capacity.Current);
        }
        catch (InvalidDataException e)
        {
            throw new ApiError(422, e.Message);
        }
        if (WorkflowDesign.Human(entry.Kind))
            throw new ApiError(422, "typed_input_requires_data_entry");
    }

    private static void ValidateAnswer(bool typed, JsonElement input, JsonElement answer)
    {
        if (!typed)
            throw new ApiError(422, "typed_input_required");
        try
        {
            ValueSchema
                .Compile(answer)
                .Validate(input.GetProperty("value"), "input.value", Capacity.Current);
        }
        catch (InvalidDataException e)
        {
            throw new ApiError(422, e.Message);
        }
    }

    private static void ValidateHuman(
        WorkflowRow entry,
        string? supplied,
        string prompt)
    {
        if (string.IsNullOrWhiteSpace(supplied))
            throw new ApiError(422, "entry_answer_required");
        if (entry.Kind != "Text input" && !entry.Routes.Any(
            r => r.Label == prompt && r.Id is not ("failed" or "operational")))
            throw new ApiError(422, "invalid_choice");
    }
}
