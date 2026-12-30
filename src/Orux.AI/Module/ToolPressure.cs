using Orux.Application.Accounting;
using Orux.Application.Ports;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace Orux.AI;

internal static class ToolPressure
{
    // Local functions may run repeatedly without returning control to the workflow activity.
    // Admission still checks every proposed call against the shared tree limit.
    internal static void Apply(
        IBrainGuidance brain,
        string run,
        ExecutionLimits limits,
        ChatOptions options,
        ChatMessage[] messages)
    {
        if (options.Tools is not { Count: > 0 })
            return;
        if (brain.EffortFor(run) is { } effort)
            options.Instructions += "\n" + effort;
        string reason;
        if (brain.ToolBudgetSpent(run))
            reason = $"Tool allowance exhausted ({limits.Tools} admissions, zero remaining).";
        else if (limits.Weekly != null && RepeatedFailure(messages))
        {
            if (limits.Weekly.Operating)
            {
                options.Instructions += "\nFour identical calls returned the same failure. "
                    + "Check progress and decide whether to change approach.";
                return;
            }
            reason = "Four identical tool calls failed without progress.";
        }
        else
            return;
        options.Tools = null;
        options.ToolMode = null;
        options.Instructions += "\n" + reason + " No tools left this turn. Report actual progress.";
    }

    private static bool RepeatedFailure(ChatMessage[] messages)
    {
        if (messages.Length < 8)
            return false;
        string? previous = null;
        for (int index = messages.Length - 1;
index > messages.Length - 8;
index -= 2)
        {
            if (messages[index].Contents is not [FunctionResultContent result]
                || messages[index - 1].Contents is not [FunctionCallContent call]
                || result.CallId != call.CallId)
                return false;
            string? failure = Failure(result.Result?.ToString());
            if (failure == null)
                return false;
            string key = JsonSerializer.Serialize(new { call.Name, call.Arguments, failure });
            if (previous != null && previous != key)
                return false;
            previous = key;
        }
        return true;
    }

    private static string? Failure(string? result)
    {
        if (result == null || result.StartsWith("Error:", StringComparison.Ordinal))
            return result;
        try
        {
            using var document = JsonDocument.Parse(result);
            JsonElement value = document.RootElement;
            if (value.ValueKind != JsonValueKind.Object
                || !value.TryGetProperty("exitCode", out JsonElement code)
                || code.ValueKind != JsonValueKind.Number || !code.TryGetInt32(out int exit))
                return null;
            if (exit != 0 && value.TryGetProperty("stdout", out JsonElement stdout)
                && value.TryGetProperty("stderr", out JsonElement stderr))
                return JsonSerializer.Serialize(new { exit, stdout, stderr });
        }
        catch (JsonException)
        {
            // An ordinary text result does not establish failure.
        }
        return null;
    }
}
