using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Text;
using System.Text.Json;

namespace Orux.Tools;

/// <summary>Validates tool calls and records their execution under applicable approvals.</summary>
/// <param name="secrets">The protected values that must not appear in tool data.</param>
/// <param name="slot">The semaphore limiting concurrent tool execution.</param>
public abstract class GovernedTool(ProtectedValues secrets, SemaphoreSlim? slot = null)
    : IRegisteredTool
{
    /// <inheritdoc/>
    public abstract Resource Resource { get; }
    internal virtual string RuntimeRevision => Resource.Revision;

    /// <inheritdoc/>
    public abstract ToolDescriptor Descriptor { get; }
    /// <summary>The callable schema used to validate the tool input.</summary>
    protected abstract CallValue Input { get; }

    /// <inheritdoc/>
    public void ValidateInput(JsonElement arguments)
    {
        string input = arguments.GetRawText();
        Capacity.Check("tool input", Encoding.UTF8.GetByteCount(input), Capacity.ToolArgumentBytes);
        ValueSchema.Compile(Descriptor.InputSchema).Validate(arguments, Descriptor.Name + ".input");
        Input.Validate(input);
        RejectSecrets(arguments);
        ValidateArguments(arguments);
    }

    // Check program-specific constraints before staging an approval.
    private protected virtual void ValidateArguments(JsonElement arguments)
    {
    }

    /// <inheritdoc/>
    public Task<string> InvokeAsync(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        CancellationToken cancellation) =>
        Invoke(arguments, run, ledger, cancellation);

    /// <inheritdoc/>
    public async Task<JsonElement> InvokeValueAsync(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        CancellationToken cancellation) =>
        JsonSerializer.Deserialize<JsonElement>(
            await InvokeAsync(
            arguments,
            run,
            ledger,
            cancellation));

    private async Task<string> Invoke(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        CancellationToken cancellation)
    {
        ValidateInput(arguments);
        ledger.RecordResource(run, Resource);
        if (slot != null)
            await slot.WaitAsync(cancellation);
        try
        {
            string call = Descriptor.Name == BuiltInTools.Shell
                ? ledger.BeginCommand(run, arguments.GetProperty("command").GetString()!)
                : ledger.BeginLocalCall(run, Descriptor.Name);
            try
            {
                if (Descriptor.RequiresApproval)
                    ledger.ConsumeToolApproval(
                    run,
                    call,
                    Resource,
                    arguments);
                string result = await Dispatch(arguments, run, ledger, call, cancellation);
                Capacity.Check(
                    "tool_result",
                    Encoding.UTF8.GetByteCount(result),
                    Capacity.Current.ToolBytes);
                using JsonDocument document = ReadOutput(result);
                RejectSecrets(document.RootElement);
                ledger.EndLocalCall(
                    run,
                    call,
                    true,
                    Evidence(arguments, "result", document.RootElement));
                return result;
            }
            catch (Exception error)
            {
                string reason = error switch
                {
                    TimeoutException => "timeout",
                    OperationCanceledException => "cancelled",
                    JsonException => "invalid_json",
                    InvalidDataException or InvalidOperationException => error.Message,
                    _ => "tool_execution_failed"
                };
                ledger.EndLocalCall(
                    run,
                    call,
                    false,
                    Evidence(arguments, "reason", reason));
                throw;
            }
        }
        finally
        {
            slot?.Release();
        }
    }

    private Dictionary<string, object> Evidence(JsonElement arguments, string field, object value)
    {
        var evidence = new Dictionary<string, object>
        {
            ["tool"] = Resource.Id,
            ["revision"] = Resource.Revision,
            [field] = value,
        };
        if (Descriptor.Name == BuiltInTools.Shell)
            evidence["command"] = arguments.GetProperty("command");
        return evidence;
    }

    private protected JsonDocument ReadOutput(string result)
    {
        JsonDocument? document = null;
        try
        {
            document = JsonDocument.Parse(result);
            ValueSchema
                .Compile(Descriptor.OutputSchema)
                .Validate(document.RootElement, Descriptor.Name + ".output", Capacity.Current);
            return document;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            document?.Dispose();
            error.Data["orux.diagnostic"] = "tool_output";
            throw;
        }
    }

    private void RejectSecrets(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                secrets.Reject(value.GetString()!);
                break;
            case JsonValueKind.Object:
                foreach (JsonProperty property in value.EnumerateObject())
                {
                    secrets.Reject(property.Name);
                    RejectSecrets(property.Value);
                }
                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in value.EnumerateArray())
                    RejectSecrets(item);
                break;
            case JsonValueKind.Undefined:
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Null:
                return;
            default:
                throw new InvalidDataException("Cannot inspect an unknown JSON value kind.");
        }
    }

    /// <summary>Executes the tool and returns its serialized result.</summary>
    protected abstract Task<string> Dispatch(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation);
}
