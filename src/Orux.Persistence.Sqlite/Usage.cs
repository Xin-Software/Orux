using static Orux.Persistence.Sqlite.SqliteAccounting;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteAccounting(
    SqliteWriteContext writer,
    ExecutionLimits limits,
    Func<string, bool> policyCurrent,
    Catalog catalog,
    bool captureEvidence,
    TimeProvider clock) : IResourceAccounting
{
    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; } = limits;
    public void SetReason(string run, string reason) =>
        _ = writer.Commands.Send<SetReasonCommand, int>(
            new SetReasonCommand(run, reason)).Value;

    public void RecordRefusal(
        string run,
        string reason,
        int limit,
        int requested,
        string unit) => _ = writer.Commands.Send<RecordRefusalCommand, int>(
            new RecordRefusalCommand(run, reason, limit, requested, unit, 0)).Value;

    public void RecordCompaction(
        string run,
        int omittedMessages,
        int beforeBytes,
        int afterBytes) => _ = writer.Commands.Send<RecordCompactionCommand, int>(
            new RecordCompactionCommand(run, omittedMessages, beforeBytes, afterBytes)).Value;

    public void RecordModelResponse(
        string run,
        string attempt,
        IReadOnlyList<PromptPart> response) =>
            _ = writer.Commands.Send<RecordModelResponseCommand, int>(
            new RecordModelResponseCommand(run, attempt, response)).Value;

    internal void CaptureModelEvidence(
        string attempt,
        string direction,
        IReadOnlyList<PromptPart>? parts)
    {
        JsonElement? original = captureEvidence && parts != null
            ? JsonSerializer.SerializeToElement(parts, JsonSerializerOptions.Web)
            : (JsonElement?)null;
        CapturedEvidence evidence = EvidenceCapture.Capture(
            captureEvidence,
            catalog.Secrets,
            original);
        writer.Usage.ModelEvidence.InsertCaptureModelEvidence(
            attempt,
            direction,
            evidence.Availability,
            evidence.Body);
    }

    internal void InitializeUsage() => writer.Write(
        () => writer.Execute(
        """
        CREATE TABLE IF NOT EXISTS attempts(
            id TEXT PRIMARY KEY, run TEXT NOT NULL REFERENCES runs(id),
            input_cap INTEGER NOT NULL, output_cap INTEGER NOT NULL, input INTEGER, output INTEGER,
            state TEXT NOT NULL,block TEXT,visit TEXT,started TEXT NOT NULL,settled TEXT,
            provider TEXT,model TEXT,duration REAL,finish TEXT,
            limit_source TEXT,
            reported INTEGER NOT NULL DEFAULT 0,
            cached INTEGER,
            reasoning INTEGER,
            cache_total INTEGER,
            cache_brief INTEGER,
            cache_extended INTEGER,
            previous TEXT,
            section TEXT,
            change_bytes INTEGER,
            report TEXT,
            proposal_tools TEXT,
            proposal_count INTEGER);
        CREATE TABLE IF NOT EXISTS budget_waits(
            run TEXT PRIMARY KEY REFERENCES runs(id),event TEXT NOT NULL,reset INTEGER NOT NULL);
        CREATE INDEX IF NOT EXISTS budget_events ON budget_waits(event);
        CREATE TABLE IF NOT EXISTS operating_admissions(
            root TEXT PRIMARY KEY REFERENCES runs(id),stimulus TEXT NOT NULL,
            period INTEGER NOT NULL,completed INTEGER NOT NULL DEFAULT 0) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS admitted_stimulus ON operating_admissions(stimulus);
        CREATE VIEW IF NOT EXISTS active_admissions AS
            SELECT root,stimulus,period FROM operating_admissions WHERE completed=0;
        CREATE TABLE IF NOT EXISTS operating_periods(
            period INTEGER PRIMARY KEY,tokens INTEGER,gbp_nano INTEGER);
        CREATE TABLE IF NOT EXISTS operating_holds(
            root TEXT PRIMARY KEY REFERENCES runs(id),released TEXT) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS weekly_charges(
            attempt TEXT PRIMARY KEY REFERENCES attempts(id),period INTEGER NOT NULL,
            price TEXT,ri INTEGER NOT NULL,ro INTEGER NOT NULL,
            verified_input INTEGER,verified_output INTEGER) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS weekly_period ON weekly_charges(period);
        CREATE VIEW IF NOT EXISTS weekly_attempts AS
        SELECT a.*,CASE WHEN a.state='reserved'
            AND r.state IN ('completed','cancelled','interrupted','uncertain','failed')
            THEN 'uncertain' ELSE a.state END AS billing_state
        FROM attempts a JOIN runs r ON r.id=a.run;
        CREATE TABLE IF NOT EXISTS model_evidence(
            attempt TEXT NOT NULL REFERENCES attempts(id),direction TEXT NOT NULL,
            availability TEXT NOT NULL,parts TEXT,PRIMARY KEY(attempt,direction));
        CREATE INDEX IF NOT EXISTS run_attempts ON attempts(run);
        CREATE INDEX IF NOT EXISTS recent_attempts ON attempts(started);
        CREATE TABLE IF NOT EXISTS recall_receipts(
            id INTEGER PRIMARY KEY,root TEXT NOT NULL REFERENCES runs(id),
            run TEXT NOT NULL REFERENCES runs(id),visit TEXT NOT NULL,digest TEXT NOT NULL,
            sources TEXT NOT NULL,UNIQUE(run,visit,digest));
        CREATE INDEX IF NOT EXISTS recall_root ON recall_receipts(root,digest);
        CREATE TABLE IF NOT EXISTS recall_deliveries(
            attempt TEXT REFERENCES attempts(id),receipt INTEGER REFERENCES recall_receipts(id),
            PRIMARY KEY(attempt,receipt)) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS delivered_receipts ON recall_deliveries(receipt);
        CREATE TABLE IF NOT EXISTS recall_ambiguities(
            attempt TEXT REFERENCES attempts(id),receipt INTEGER REFERENCES recall_receipts(id),
            PRIMARY KEY(receipt,attempt)) WITHOUT ROWID;
        """));

    public Usage GetUsage(string owner, string run, bool inclusive = true) =>
        writer.Queries.Get<GetUsageQuery, Usage>(
            new GetUsageQuery(owner, run, inclusive)).Value;

    public bool HasAttempts(string run) =>
        writer.Queries.Get<HasAttemptsQuery, bool>(
            new HasAttemptsQuery(run)).Value;

    public bool HasOpenAttempt(string run) =>
        writer.Queries.Get<HasOpenAttemptQuery, bool>(
            new HasOpenAttemptQuery(run)).Value;

    internal Usage UsageForRun(
        string run,
        bool inclusive = false) => writer.Usage.Attempts.UsageForRun(
            run,
            inclusive).Select(r => new Usage(
                r.Calls,
                r.ReservedInput,
                r.ReservedOutput,
                r.ReportedInput,
                r.ReportedOutput,
                r.Unsettled,
                r.ReportedCachedInput,
                r.ReportedReasoning)).Single();

    public string Reserve(
        string run,
        int inputCap,
        int outputCap,
        int? estimatedBytes = null,
        IReadOnlyList<PromptPart>? prompt = null) =>
             writer.Commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(
                     run,
                     inputCap,
                     new(outputCap, "fixed"),
                     prompt,
                     false)).Value.Attempt;

    public ModelReservation ReserveModel(
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt = null) =>
             writer.Commands.Send<ReserveAttemptCommand, ModelReservation>(
                 new ReserveAttemptCommand(run, inputCap, output, prompt, true)).Value;

    internal (string? Provider, string? Model) ReadModelBinding(string run, string? visit)
    {
        string? binding =
            writer.Execution.ActivityOccurrences.ReadModelBinding(visit, run) as string;
        JsonElement? configuration = binding == null
            ? (JsonElement?)null
            : JsonSerializer.Deserialize<JsonElement>(binding);
        string? Setting(string key) => configuration is { } value && value.TryGetProperty(
            key,
            out JsonElement property)
                && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
        return (Setting("provider"), Setting("model"));
    }

    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false) => SettleReported(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput,
            null);

    public bool SettleReported(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        double? elapsedMs,
        string? finish,
        bool estimatedInput,
        CacheWrites? writes) =>
        writer.Commands.Send<SettleReportedCommand, bool>(
            new SettleReportedCommand(
                run,
                attempt,
                input,
                output,
                cached,
                reasoning,
                elapsedMs,
                finish,
                estimatedInput,
                writes)).Value;

    internal OutputLimit CheckReservation(
        string run,
        int inputCap,
        OutputLimit output,
        bool allowReduction)
    {
        string root = writer.BudgetRoot(run);
        if (!policyCurrent(run))
            throw new InvalidOperationException("invocation_authority_changed");
        Usage used = UsageForRun(root, true);
        if (!OperationScope.CanAdmit(
            run,
            writer.Execution.Runs.GetStateById(run) as string) || inputCap < 1
                || output.Tokens < 1)
            throw new InvalidOperationException("provider_budget_unavailable");
        CheckUnsettledAttempts(run, root);
        CheckDiscoveryBudget(root);
        if (used.Calls >= Limits.Calls)
            throw new InvalidOperationException("provider_call_limit");
        if (Limits.CumulativeInput == null && Limits.CumulativeOutput == null)
            return output;
        (long chargedInput, long chargedOutput) = writer.Usage.Attempts.CheckReservation(
                                root,
                                Limits.ReuseSettledReservations)
                                    .Select(r => (r.Used, r.Reserved)).Single();
        if (chargedInput + inputCap > Limits.CumulativeInput)
            throw new InvalidOperationException("input_budget_limit");
        if (Limits.CumulativeOutput is not { } budget)
            return output;
        long remaining = budget - chargedOutput;
        if (remaining <= 0 || (!allowReduction && output.Tokens > remaining))
            throw new InvalidOperationException("output_budget_limit");
        return output.Narrow((int)remaining, "execution");
    }

    private void CheckUnsettledAttempts(string run, string root)
    {
        List<(string State, string? Visit)> unsettled =
            writer.Usage.Attempts.CheckUnsettledAttempts(run)
                .Select(r => (State: r.State, Visit: r.Visit)).ToList();
        if (unsettled.Any(
            a => a.State != "reserved" || !OperationScope.Allows(run)
                || !OperationScope.OtherActive(run, a.Visit))
                    || writer.Usage.Attempts.ReadCheckUnsettledAttempts(root) != null)
            throw new InvalidOperationException("usage_uncertain");
    }
}

internal sealed partial class SqliteExecutionRecords
{
    /// <summary>Returns available request or response evidence for a model attempt.</summary>
    public ModelValueEvidence ModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction) =>
        writer.Queries.Get<ModelEvidenceQuery, ModelValueEvidence>(
            new ModelEvidenceQuery(owner, run, attempt, direction)).Value;

    internal ModelValueEvidence ReadModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction)
    {
        if (direction is not ("request" or "response"))
            throw new ApiError(422, "invalid_evidence_reference");
        lock (writer.Sync)
        {
            Runs.Get(owner, run);
            if (writer.Usage.Attempts.ReadModelEvidence(run, attempt) == null)
                throw new ApiError(404, "unknown_model_invocation");
            return writer.Usage.ModelEvidence.ModelEvidence(attempt, direction)
                .Select(r => new ModelValueEvidence(
                    attempt,
                    direction,
                    r.Availability,
                    r.Parts is null ? null : JsonSerializer.Deserialize<JsonElement>(
    r.Parts!))).SingleOrDefault() ?? new(attempt, direction, "unavailable", null);
        }
    }

    /// <summary>Checks whether the run has any model attempts.</summary>
    public bool HasAttempts(string run) => accounting.HasAttempts(run);
    /// <summary>Checks whether the run has any unsettled model attempts.</summary>
    public bool HasOpenAttempt(string run) => accounting.HasOpenAttempt(run);
    /// <summary>Returns recorded model usage for a run.</summary>
    public Usage GetUsage(string owner, string run, bool inclusive = true) =>
        accounting.GetUsage(owner, run, inclusive);
    /// <summary>Reserves input and output budget for a model attempt.</summary>
    public string Reserve(string run, int inputCap, int outputCap, int? estimatedBytes = null) =>
        accounting.Reserve(run, inputCap, outputCap, estimatedBytes);
    /// <summary>Settles a model attempt and records its reported usage.</summary>
    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false) =>
        accounting.Settle(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput);
}

internal sealed record SetReasonCommand(string Run, string Reason)
    : ICommand<int>;

internal sealed class SetReasonHandler(SqliteWriteContext writer)
    : CommandHandler<SetReasonCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(SetReasonCommand message)
    {
        int inserted = writer.Execution.Runs.TrySetReason(message.Run, message.Reason);
        if (inserted != 0)
            writer.Changed(message.Run);
        return inserted;
    }
}

internal sealed record RecordRefusalCommand(
    string Run,
    string Reason,
    int Limit,
    int Requested,
    string Unit,
    long Remaining)
    : ICommand<int>;

internal sealed class RecordRefusalHandler(
    SqliteWriteContext writer,
    Catalog catalog)
    : CommandHandler<RecordRefusalCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordRefusalCommand message)
    {
        string run = message.Run;
        int added = writer.Execution.Runs.TrySetReason(run, message.Reason);
        if (added != 0 && catalog.CurrentBlock.Value is { } block && block.Run == run)
            writer.Execution.ActivityOccurrences.UpdateRecordRefusal(
                run,
                block.Visit,
                message.Limit,
                message.Requested,
                message.Unit,
                message.Remaining);
        writer.Changed(run);
        return added;
    }
}

internal sealed record RecordCompactionCommand(
    string Run,
    int OmittedMessages,
    int BeforeBytes,
    int AfterBytes)
    : ICommand<int>;

internal sealed class RecordCompactionHandler(
    Catalog catalog,
    SqliteWriteContext writer)
    : CommandHandler<RecordCompactionCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordCompactionCommand message)
    {
        string run = message.Run;
        int omittedMessages = message.OmittedMessages;
        int beforeBytes = message.BeforeBytes;
        int afterBytes = message.AfterBytes;
        (string Run, string Block, string Visit)? occurrence = catalog.CurrentBlock.Value;
        if (occurrence?.Run == run)
            writer.Execution.ActivityOccurrences.UpdateRecordCompaction(
                run,
                occurrence.Value.Visit,
                JsonSerializer.Serialize(
                    new { omittedMessages, beforeBytes, afterBytes }));
        writer.Changed(run);
        return 0;
    }
}

internal sealed record RecordModelResponseCommand(
    string Run,
    string Attempt,
    IReadOnlyList<PromptPart> Response)
    : ICommand<int>;

internal sealed class RecordModelResponseHandler(
    SqliteWriteContext writer,
    SqliteAccounting ledger)
    : CommandHandler<RecordModelResponseCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RecordModelResponseCommand message)
    {
        string attempt = message.Attempt;
        if (writer.Usage.Attempts.ReadModelEvidence(message.Run, attempt) == null)
            throw new InvalidOperationException("unknown_attempt");
        ledger.CaptureModelEvidence(attempt, "response", message.Response);
        ledger.RecordProposals(attempt, message.Response);
        writer.Changed(message.Run);
        return 0;
    }
}

internal sealed record GetUsageQuery(
    string Owner,
    string Run,
    bool Inclusive)
    : IQuery<Usage>;

internal sealed class GetUsageHandler(
    SqliteWriteContext writer,
    SqliteAccounting ledger)
    : QueryHandler<GetUsageQuery, Usage>
{
    /// <inheritdoc />
    protected override Usage Execute(GetUsageQuery message)
    {
        lock (writer.Sync)
        {
            if (writer.Execution.Runs.ReadGetUsage(message.Run, message.Owner) == null)
                throw new ApiError(404, "unknown_run");
            return ledger.UsageForRun(message.Run, message.Inclusive);
        }
    }
}

internal sealed record HasAttemptsQuery(string Run)
    : IQuery<bool>;

internal sealed class HasAttemptsHandler(
    SqliteWriteContext writer,
    SqliteAccounting ledger)
    : QueryHandler<HasAttemptsQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasAttemptsQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return ledger.UsageForRun(run).Calls > 0;
    }
}

internal sealed record HasOpenAttemptQuery(string Run)
    : IQuery<bool>;

internal sealed class HasOpenAttemptHandler(
    SqliteWriteContext writer,
    SqliteAccounting ledger)
    : QueryHandler<HasOpenAttemptQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(HasOpenAttemptQuery message)
    {
        string run = message.Run;
        lock (writer.Sync)
            return ledger.UsageForRun(run).Unsettled > 0;
    }
}

internal sealed record ReserveAttemptCommand(
    string Run,
    int InputCap,
    OutputLimit Output,
    IReadOnlyList<PromptPart>? Prompt,
    bool AllowReduction)
    : ICommand<ModelReservation>;

internal sealed class ReserveAttemptHandler(
    Catalog catalog,
    SqliteWriteContext writer,
    SqliteAccounting ledger)
    : CommandHandler<ReserveAttemptCommand, ModelReservation>
{
    /// <inheritdoc />
    protected override ModelReservation Execute(ReserveAttemptCommand message)
    {
        string run = message.Run;
        int inputCap = message.InputCap;
        OutputLimit output = message.Output;
        IReadOnlyList<PromptPart>? prompt = message.Prompt;
        string id = Guid.NewGuid().ToString("N");
        (string Run, string Block, string Visit)? block = catalog.CurrentBlock.Value;
        string? visit = block?.Run == run ? block?.Visit : null;
        (string? provider, string? model) = ledger.ReadModelBinding(run, visit);
        BudgetModel? tariff = null;
        long period = 0;
        if (ledger.Limits.Weekly is { } policy)
        {
            if (policy.Operating && !ledger.AdmitOperating(run))
                throw new InvalidOperationException(BudgetPolicy.HeldReason);
            (period, tariff, output) = ledger.Authorize(
                policy,
                provider,
                model,
                output);
            inputCap = tariff.InputBound;
        }
        OutputLimit effective = ledger.CheckReservation(
            run,
            inputCap,
            output,
            message.AllowReduction);
        writer.Usage.Attempts.InsertReserveAttempt(
            id,
            run,
            inputCap,
            effective.Tokens ?? 0,
            block?.Run == run ? block?.Block : null,
            visit,
            DateTimeOffset.UtcNow.ToString("O"),
            provider,
            model,
            effective.Source);
        ledger.RecordWindow(run, visit, id, output);
        if (tariff != null)
            writer.Usage.WeeklyCharges.InsertReserveAttempt(
                id,
                period,
                tariff.PriceVersion,
                Rate(tariff.InputPerMillion),
                Rate(tariff.OutputPerMillion));
        if (ledger.Limits.Weekly is { Operating: true } terms)
            writer.Usage.OperatingPeriods.InsertReserveAttempt(
                period,
                terms.OperatingTokens,
                (long?)(terms.OperatingGbp * Scale));
        ledger.CaptureModelEvidence(id, "request", prompt);
        ledger.ComparePrompt(id, run, provider, model, prompt);
        ledger.TraceRecall(run, id, prompt);
        writer.SharedCallBudgetChanged(run);
        return new ModelReservation(id, effective);
    }
}

internal sealed record SettleReportedCommand(
    string Run,
    string Attempt,
    long? Input,
    long? Output,
    long? Cached,
    long? Reasoning,
    double? ElapsedMs,
    string? Finish,
    bool EstimatedInput,
    CacheWrites? Writes)
    : ICommand<bool>;

internal sealed class SettleReportedHandler(
    SqliteWriteContext writer,
    Catalog catalog)
    : CommandHandler<SettleReportedCommand, bool>
{
    /// <inheritdoc />
    protected override bool Execute(SettleReportedCommand message)
    {
        string run = message.Run;
        string attempt = message.Attempt;
        long? input = message.Input;
        long? output = message.Output;
        long? cached = message.Cached;
        long? reasoning = message.Reasoning;
        CacheWrites? writes = message.Writes;
        string prior = writer.Usage.Attempts.ReadSettleReportedState(run, attempt) as string
        ?? throw new InvalidOperationException("unknown_attempt");
        if (prior != "reserved")
        {
            object? identical = writer.Usage.Attempts.ReadSettleReported(
                                attempt,
                                input,
                                output,
                                cached,
                                reasoning,
                                writes?.Total,
                                writes?.Short,
                                writes?.Extended);
            if (identical == null)
                throw new InvalidOperationException("settlement_conflict");
            return prior == "settled";
        }
        if (writer.Usage.WeeklyCharges.ReadSettleReported(attempt, input, output) != null)
            throw new InvalidOperationException("settlement_conflict");
        writer.Usage.Report(attempt, cached, reasoning, writes);
        bool settled = writer.Usage.Attempts.UpdateSettleReportedInput(
                       run,
                       attempt,
                       input,
                       output,
                       cached,
                       reasoning,
                       message.EstimatedInput
                           && writer.Usage.WeeklyCharges.HasAttempt(attempt) == null) == 1;
        if (!settled)
            writer.Usage.Attempts.UpdateSettleReportedState(run, attempt, input, output);
        writer.Usage.Attempts.UpdateSettleReported(
            run,
            attempt,
            settled ? DateTimeOffset.UtcNow.ToString("O") : null,
            message.ElapsedMs,
            message.Finish == null ? null : catalog.Secrets.Redact(message.Finish));
        writer.DescendantProjectionChanged(run);
        return settled;
    }
}

internal sealed record ModelEvidenceQuery(
    string Owner,
    string Run,
    string Attempt,
    string Direction) : IQuery<ModelValueEvidence>;

internal sealed class ModelEvidenceHandler(
    SqliteExecutionRecords ledger) : QueryHandler<ModelEvidenceQuery, ModelValueEvidence>
{
    /// <inheritdoc />
    protected override ModelValueEvidence Execute(ModelEvidenceQuery request) =>
        ledger.ReadModelEvidence(request.Owner, request.Run, request.Attempt, request.Direction);
}
