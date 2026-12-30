using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunManagement;

internal sealed partial class RunDispatch
{
    /// <summary>Claims the next dispatchable run and returns its prompt.</summary>
    public (Run Run, string Prompt)? Next() => commands.Send<ClaimCommand, (Run, string)?>(
        new ClaimCommand(false, Discovery: null)).Require();

    /// <inheritdoc/>
    public (Run Run, string Prompt)? NextForeground() =>
        commands.Send<ClaimCommand, (Run, string)?>(new ClaimCommand(true, false)).Require();

    /// <summary>Waits until work is available for dispatch.</summary>
    public Task WaitForWork(
        CancellationToken token) =>
        runSignals.WaitForWork(token);

    /// <summary>Releases the dispatcher claim for the run.</summary>
    public void Release(string run)
    {
        _ = commands.Send<ReleaseCommand, int>(
            new ReleaseCommand(run)).Require();
    }

    internal static JsonElement? ReadResult(string? result) =>
        result == null ? null : JsonSerializer.Deserialize<JsonElement>(result);

    internal static string Now() => DateTimeOffset.UtcNow.ToString("O");

    internal static void ValidateResponse(Decision interaction, string response)
    {
        if (interaction.ResponseSchema is { } schema)
        {
            try
            {
                ValueSchema.Compile(schema).Validate(
                    JsonSerializer.Deserialize<JsonElement>(response),
                        "response",
                        Capacity.Current);
            }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
                throw new ApiError(422, "Response does not match its declared schema.");
            }
        }
        if (interaction.Options.Length != 0 && !interaction.Options.Contains(response))
            throw new ApiError(
                422,
                "invalid_choice");
    }

    internal static bool IsTerminal(string state) => Domain.Runs.Run.IsTerminal(state);

    /// <summary>Lists runs marked as running when recovery begins.</summary>
    public List<Run> RunningRecoveries() =>
        queries.Get<RunningRecoveriesQuery, List<Run>>(new()).Require();

    /// <summary>Lists runs in the suspended state.</summary>
    public List<Run> Suspended() =>
        queries.Get<SuspendedQuery, List<Run>>(new SuspendedQuery()).Require();

    /// <summary>Records a state observed by the dispatcher.</summary>
    public void Observe(Run run, string state, JsonElement? result = null) =>
        _ = commands.Send<ObserveCommand, int>(new(run, state, result)).Require();

    /// <summary>Marks a run for resumption after a native operation.</summary>
    public void ResumeOperation(string run) =>
        _ = commands.Send<ResumeOperationCommand, int>(
            new ResumeOperationCommand(run)).Require();

    /// <summary>Indicates whether the run still matches the current execution policy.</summary>
    public bool PolicyCurrent(Run run) =>
        queries.Get<PolicyCurrentQuery, bool>(
            new PolicyCurrentQuery(run)).Require();

    InvocationOrigin IRunDispatch.TraceParent(string run) =>
        queries.Get<TraceParentQuery, InvocationOrigin>(
        new(run)).Require();
    bool IRunDispatch.HasAttempts(string run) => queries.Get<HasAttemptsQuery, bool>(
        new(run)).Require();
    bool IRunDispatch.HasOpenAttempt(string run) => queries.Get<HasOpenAttemptQuery, bool>(
        new(run)).Require();
    bool IRunDispatch.HasExternalIntent(string run) => queries.Get<HasExternalIntentQuery, bool>(
        new(run)).Require();
    bool IRunDispatch.LocalUncertain(string run) => queries.Get<LocalUncertainQuery, bool>(
        new(run)).Require();
    string IRunDispatch.CancellationOutcome(string run) =>
        queries.Get<CancellationOutcomeQuery, string>(
        new(run)).Require();
}
