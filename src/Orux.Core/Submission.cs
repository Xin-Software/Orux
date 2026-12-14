using System.Security.Cryptography;
using System.Text.Json;

namespace Orux.Core;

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
    string Fingerprint
)
{
    /// <summary>Validates the request and resolves its workflow and revision.</summary>
    public static Submission Parse(
        JsonElement data,
        string? key,
        string? fallback,
        IRunAdmission db,
        string owner,
        bool operatorEntry = false
    )
    {
        Fields.Object(data, "workflow", "workflowVersion", "input", "idempotencyKey", "sessionId");
        string? sessionId = Fields.Text(data, "sessionId", 64);
        string? requestedWorkflow = Fields.Text(data, "workflow", 128);
        string? requestedVersion = Fields.Text(data, "workflowVersion", 128);
        (string? supplied, bool typed, JsonElement input) = ReadInput(data);
        string prompt = supplied ?? "";
        db.Catalog.Secrets.Reject(prompt);
        string? bodyKey = Fields.Text(data, "idempotencyKey", 128);
        if (key != null && bodyKey != null && key != bodyKey)
            throw new ApiError(422, "inconsistent_key");
        string stableKey = Fields.Key(key ?? bodyKey);
        string fingerprint = (typed ? "json-" : "") + Convert.ToHexString(
            SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(
                    new { requestedWorkflow, requestedVersion, prompt, sessionId }
                )
            )
        );
        if (db.Prior(owner, stableKey, fingerprint) is { } prior)
            return new(
                prior.Workflow,
                prior.WorkflowVersion,
                prompt,
                stableKey,
                sessionId,
                fingerprint
            );
        RunSession? session = sessionId == null ? null : db.Session(owner, sessionId);
        (string workflow, string version) = Resolve(
            requestedWorkflow,
            session,
            db,
            owner,
            fallback
        );
        if (db.Catalog.DesignFor(version) is { } graph)
            ValidateEntry(graph, typed, prompt, supplied, input, operatorEntry);
        else if (typed || supplied == null)
            throw new ApiError(422, "prompt_required");
        if (requestedVersion != null && requestedVersion != version)
            throw new ApiError(422, "unknown_version");
        return new(workflow, version, prompt, stableKey, sessionId, fingerprint);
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
            if (supplied?.Length > (typed ? 131072 : 8192))
                throw new ApiError(422, "input_limit");
        }
        return (supplied, typed, input);
    }

    private static (string, string) Resolve(
        string? requestedWorkflow,
        RunSession? session,
        IRunAdmission db,
        string owner,
        string? fallback
    )
    {
        string workflow = requestedWorkflow
            ?? session?.Workflow
            ?? db.Default(owner)
            ?? fallback
            ?? throw new ApiError(422, "workflow_required");
        if (session != null && workflow != session.Workflow)
            throw new ApiError(409, "session_workflow_mismatch");
        string version = session?.WorkflowVersion ?? db.Catalog.Version(workflow);
        if (session != null
            && db.Catalog.Builtins.GetValueOrDefault(workflow) != version
            && !db.Catalog.Known(version))
            throw new ApiError(409, "workflow_version_unavailable");
        return (workflow, version);
    }

    private static void ValidateEntry(
        WorkflowDesign graph,
        bool typed,
        string prompt,
        string? supplied,
        JsonElement input,
        bool operatorEntry
    )
    {
        WorkflowRow entry = graph.Entry;
        switch (entry)
        {
            case var _ when graph.Data != null && graph.Callable is { } callable &&
                callable.Input.Type == "schema":
                ValidateCallable(callable, typed, prompt, entry);
                break;
            case { Kind: "Text input", ResponseSchema: { } answer }:
                ValidateAnswer(typed, input, answer);
                break;
            case var _ when typed:
                throw new ApiError(422, "unexpected_typed_input");
            case { Kind: var kind } when WorkflowDesign.Human(kind):
                ValidateHuman(entry, supplied, prompt, operatorEntry);
                break;
            case var _ when supplied != null:
                throw new ApiError(422, "entry_requires_start");
            default:
                break;
        }
    }

    private static void ValidateCallable(
        CallableContract callable,
        bool typed,
        string prompt,
        WorkflowRow entry
    )
    {
        if (!typed)
            throw new ApiError(422, "typed_input_required");
        try
        {
            callable.Input.Validate(prompt);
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
            ValueSchema.Compile(answer)
                .Validate(input.GetProperty("value"), "input.value");
        }
        catch (InvalidDataException e)
        {
            throw new ApiError(422, e.Message);
        }
    }

    private static void ValidateHuman(
        WorkflowRow entry,
        string? supplied,
        string prompt,
        bool operatorEntry
    )
    {
        if (string.IsNullOrWhiteSpace(supplied))
            throw new ApiError(422, "entry_answer_required");
        if (entry.Kind == "Confirmation" && !operatorEntry)
            throw new ApiError(403, "operator_required");
        if (entry.Kind != "Text input" && !entry.Routes.Any(
            r => r.Label == prompt && r.Id is not ("failed" or "operational")
        ))
            throw new ApiError(422, "invalid_choice");
    }
}
