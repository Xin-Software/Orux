using System.Text.Json;
using Orux.Core;
namespace Orux.Persistence.Sqlite;

internal sealed partial class SqliteAccounting(
    SqliteWriteContext writer,
    ExecutionLimits limits,
    Func<string, bool> policyCurrent,
    Catalog catalog,
    bool captureEvidence,
    TimeProvider clock
) : IResourceAccounting
{
    /// <summary>Gets the execution limits for the current policy.</summary>
    public ExecutionLimits Limits { get; } = limits;
    public void SetReason(string run, string reason) => writer.Write(
        () =>
    {
        int inserted = writer.Exec("INSERT OR IGNORE INTO reasons VALUES($0,$1)", run, reason);
        if (inserted != 0)
            writer.Changed(run);
        return inserted;
    }
    );

    public void RecordRefusal(
        string run,
        string reason,
        int limit,
        int requested,
        string unit
    ) => RecordRefusal(run, reason, limit, requested, unit, 0);

    internal void RecordRefusal(
        string run,
        string reason,
        int limit,
        int requested,
        string unit,
        long remaining
    ) => writer.Write(
        () =>
        {
            int added = writer.Exec("INSERT OR IGNORE INTO reasons VALUES($0,$1)", run, reason);
            if (added != 0 && catalog.CurrentBlock.Value is { } block && block.Run == run)
                writer.Exec(
                    """
                    UPDATE activity_occurrences SET provenance=json_set(
                        coalesce(provenance,'{}'),'$.refusal',
                        json_object('limit',$2,'requested',$3,'unit',$4,'remaining',$5))
                    WHERE run=$0 AND visit=$1
                    """,
                    run,
                    block.Visit,
                    limit,
                    requested,
                    unit,
                    remaining
                );
            writer.Changed(run);
            return added;
        }
    );

    public void RecordCompaction(
        string run,
        int omittedMessages,
        int beforeBytes,
        int afterBytes
    ) => writer.Write(
        () =>
    {
        (string Run, string Block, string Visit)? occurrence = catalog.CurrentBlock.Value;
        if (occurrence?.Run == run)
            writer.Exec(
                """
                UPDATE activity_occurrences
                SET provenance=json_set(COALESCE(provenance,'{}'),'$.compaction',json($2))
                WHERE run=$0 AND visit=$1
                """,
                run,
                occurrence.Value.Visit,
                JsonSerializer.Serialize(
                    new { omittedMessages, beforeBytes, afterBytes }
                )
            );
        writer.Changed(run);
        return 0;
    }
    );

    public void RecordModelResponse(
        string run,
        string attempt,
        IReadOnlyList<PromptPart> response
    ) => writer.Write(
        () =>
    {
        if (writer.Scalar("SELECT 1 FROM attempts WHERE run=$0 AND id=$1", run, attempt) == null)
            throw new InvalidOperationException("unknown_attempt");
        CaptureModelEvidence(attempt, "response", response);
        RecordProposals(attempt, response);
        writer.Changed(run);
        return 0;
    }
    );

    private void CaptureModelEvidence(
        string attempt,
        string direction,
        IReadOnlyList<PromptPart>? parts
    )
    {
        JsonElement? original = captureEvidence && parts != null
            ? JsonSerializer.SerializeToElement(parts, JsonSerializerOptions.Web)
            : (JsonElement?)null;
        CapturedEvidence evidence = EvidenceCapture.Capture(
            captureEvidence,
            catalog.Secrets,
            original
        );
        writer.Exec(
            "INSERT INTO model_evidence VALUES($0,$1,$2,$3) "
                + "ON CONFLICT(attempt,direction) DO NOTHING",
            attempt,
            direction,
            evidence.Availability,
            evidence.Body
        );
    }

    internal void InitializeUsage() => writer.Write(
        () => writer.Exec(
        """
        CREATE TABLE IF NOT EXISTS section_reports(
            attempt TEXT PRIMARY KEY,report TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS prompt_changes(
            attempt TEXT PRIMARY KEY,previous TEXT,section TEXT,bytes INTEGER);
        CREATE TABLE IF NOT EXISTS cache_writes(
            attempt TEXT PRIMARY KEY,total INTEGER,brief INTEGER,extended INTEGER);
        CREATE TABLE IF NOT EXISTS usage_detail(
            attempt TEXT PRIMARY KEY,cached INTEGER,reasoning INTEGER);
        CREATE TABLE IF NOT EXISTS attempts(
            id TEXT PRIMARY KEY, run TEXT NOT NULL REFERENCES runs(id),
            input_cap INTEGER NOT NULL, output_cap INTEGER NOT NULL, input INTEGER, output INTEGER,
            state TEXT NOT NULL,block TEXT,visit TEXT,started TEXT NOT NULL,settled TEXT,
            provider TEXT,model TEXT,duration REAL,finish TEXT);
        CREATE TABLE IF NOT EXISTS brain_limits(
            run TEXT PRIMARY KEY REFERENCES runs(id),calls INTEGER,tools INTEGER,
            activities INTEGER) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS action_proposals(
            attempt TEXT PRIMARY KEY REFERENCES attempts(id),tools TEXT NOT NULL,
            count INTEGER NOT NULL) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS budget_waits(
            run TEXT PRIMARY KEY REFERENCES runs(id),event TEXT NOT NULL,reset INTEGER NOT NULL);
        CREATE INDEX IF NOT EXISTS budget_events ON budget_waits(event);
        CREATE TABLE IF NOT EXISTS command_digests(
            call TEXT PRIMARY KEY REFERENCES local_calls(id),digest TEXT NOT NULL) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS operating_admissions(
            root TEXT PRIMARY KEY REFERENCES runs(id),stimulus TEXT NOT NULL,
            period INTEGER NOT NULL) WITHOUT ROWID;
        CREATE INDEX IF NOT EXISTS admitted_stimulus ON operating_admissions(stimulus);
        CREATE TABLE IF NOT EXISTS completed_leases(
            root TEXT PRIMARY KEY REFERENCES operating_admissions(root)) WITHOUT ROWID;
        CREATE VIEW IF NOT EXISTS active_admissions AS
            SELECT a.* FROM operating_admissions a
            WHERE NOT EXISTS(SELECT 1 FROM completed_leases c WHERE c.root=a.root);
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
        CREATE TABLE IF NOT EXISTS output_limits(
            attempt TEXT PRIMARY KEY REFERENCES attempts(id),source TEXT NOT NULL);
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
        """
    )
    );

    public Usage GetUsage(string owner, string run, bool inclusive = true)
    {
        lock (writer.Sync)
        {
            if (writer.Scalar("SELECT 1 FROM runs WHERE id=$0 AND owner=$1", run, owner) == null)
                throw new ApiError(404, "unknown_run");
            return UsageForRun(run, inclusive);
        }
    }

    public bool HasAttempts(string run)
    {
        lock (writer.Sync)
            return UsageForRun(run).Calls > 0;
    }

    public bool HasOpenAttempt(string run)
    {
        lock (writer.Sync)
            return UsageForRun(run).Unsettled > 0;
    }

    internal Usage UsageForRun(string run, bool inclusive = false) => writer.Rows(
        """
        SELECT count(*),COALESCE(sum(input_cap),0),COALESCE(sum(output_cap),0),
            COALESCE(sum(input),0),COALESCE(sum(output),0),
            COALESCE(sum(CASE WHEN state<>'settled' THEN 1 ELSE 0 END),0),
            COALESCE(sum(cached),0),COALESCE(sum(reasoning),0)
        FROM attempts LEFT JOIN usage_detail ON usage_detail.attempt=attempts.id
        WHERE run=$0 OR ($1 AND run IN (SELECT child FROM run_lineage WHERE ancestor=$0))
        """,
        r => new Usage(
            r.GetInt64(0),
            r.GetInt64(1),
            r.GetInt64(2),
            r.GetInt64(3),
            r.GetInt64(4),
            r.GetInt64(5),
            r.GetInt64(6),
            r.GetInt64(7)
        ),
        run,
        inclusive
    ).Single();

    public string Reserve(
        string run,
        int inputCap,
        int outputCap,
        int? estimatedBytes = null,
        IReadOnlyList<PromptPart>? prompt = null
    ) => ReserveAttempt(run, inputCap, new(outputCap, "fixed"), prompt, false).Attempt;

    public ModelReservation ReserveModel(
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt = null
    ) => ReserveAttempt(run, inputCap, output, prompt, true);

    private (string? Provider, string? Model) ReadModelBinding(string run, string? visit)
    {
        string? binding = writer.Scalar(
            "SELECT binding FROM activity_occurrences WHERE visit=$0 AND run=$1",
            visit,
            run
        ) as string;
        JsonElement? configuration = binding == null
            ? (JsonElement?)null
            : JsonSerializer.Deserialize<JsonElement>(binding);
        string? Setting(string key) => configuration is { } value && value.TryGetProperty(
            key,
            out JsonElement property
        ) && property.ValueKind == JsonValueKind.String ? property.GetString() : null;
        return (Setting("provider"), Setting("model"));
    }

    private ModelReservation ReserveAttempt(
        string run,
        int inputCap,
        OutputLimit output,
        IReadOnlyList<PromptPart>? prompt,
        bool allowReduction
    ) => writer.Write(
        () =>
    {

        string id = Guid.NewGuid().ToString("N");
        (string Run, string Block, string Visit)? block = catalog.CurrentBlock.Value;
        string? visit = block?.Run == run ? block?.Visit : null;
        (string? provider, string? model) = ReadModelBinding(run, visit);
        BudgetModel? tariff = null;
        long period = 0;
        if (Limits.Weekly is { } policy)
        {
            if (policy.Operating && !AdmitOperating(run))
                throw new InvalidOperationException(RunStore.HeldReason);
            (period, tariff, output) = Authorize(
                policy,
                provider,
                model,
                output
            );
            inputCap = tariff.InputBound;
        }
        OutputLimit effective = CheckReservation(run, inputCap, output, allowReduction);
        writer.Exec(
            "INSERT INTO attempts "
                + "VALUES($0,$1,$2,$3,NULL,NULL,'reserved',$4,$5,$6,NULL,$7,$8,NULL,NULL)",
            id,
            run,
            inputCap,
            effective.Tokens ?? 0,
            block?.Run == run ? block?.Block : null,
            visit,
            DateTimeOffset.UtcNow.ToString("O"),
            provider,
            model
        );
        RecordWindow(run, visit, id, output);
        if (tariff != null)
            writer.Exec(
                "INSERT INTO weekly_charges(attempt,period,price,ri,ro) VALUES($0,$1,$2,$3,$4)",
                id,
                period,
                tariff.PriceVersion,
                Rate(tariff.InputPerMillion),
                Rate(tariff.OutputPerMillion)
            );
        if (Limits.Weekly is { Operating: true } terms)
            writer.Exec(
                "INSERT OR REPLACE INTO operating_periods VALUES($0,$1,$2)",
                period,
                terms.OperatingTokens,
                (long?)(terms.OperatingGbp * Scale)
            );
        CaptureModelEvidence(id, "request", prompt);
        ComparePrompt(id, run, provider, model, prompt);
        TraceRecall(run, id, prompt);
        writer.SharedCallBudgetChanged(run);
        writer.Exec("INSERT INTO output_limits VALUES($0,$1)", id, effective.Source);
        return new ModelReservation(id, effective);
    }
    );

    public bool Settle(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached = null,
        long? reasoning = null,
        double? elapsedMs = null,
        string? finish = null,
        bool estimatedInput = false
    ) => SettleReported(
        run,
        attempt,
        input,
        output,
        cached,
        reasoning,
        elapsedMs,
        finish,
        estimatedInput,
        null
    );

    private void RecordWrites(string attempt, CacheWrites? writes)
    {
        if (writes != null)
            writer.Exec(
                "INSERT INTO cache_writes VALUES($0,$1,$2,$3)",
                attempt,
                writes.Total,
                writes.Short,
                writes.Extended
            );
    }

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
        CacheWrites? writes
    ) =>
        writer.Write(
            () =>
    {
        string prior = writer.Scalar(
            "SELECT state FROM attempts WHERE run=$0 AND id=$1",
            run,
            attempt
        ) as string
            ?? throw new InvalidOperationException("unknown_attempt");
        if (prior != "reserved")
        {
            object? identical = writer.Scalar(
                """
                SELECT 1 FROM attempts a JOIN usage_detail d ON d.attempt=a.id
                LEFT JOIN cache_writes c ON c.attempt=a.id WHERE a.id=$0
                AND c.total IS $5 AND c.brief IS $6 AND c.extended IS $7
                AND a.input IS $1 AND a.output IS $2 AND d.cached IS $3 AND d.reasoning IS $4
                """,
                attempt,
                input,
                output,
                cached,
                reasoning,
                writes?.Total,
                writes?.Short,
                writes?.Extended
            );
            if (identical == null)
                throw new InvalidOperationException("settlement_conflict");
            return prior == "settled";
        }
        if (writer.Scalar(
            """
            SELECT 1 FROM weekly_charges WHERE attempt=$0 AND verified_input IS NOT NULL
                AND (verified_input IS NOT $1 OR verified_output IS NOT $2)
            """,
            attempt,
            input,
            output
        ) != null)
            throw new InvalidOperationException("settlement_conflict");
        RecordWrites(attempt, writes);
        writer.Exec("INSERT INTO usage_detail VALUES($0,$1,$2)", attempt, cached, reasoning);
        bool settled = writer.Exec(
            """
            UPDATE attempts SET input=$2,output=$3,state='settled'
            WHERE run=$0 AND id=$1 AND state='reserved'
            AND $2 BETWEEN 0 AND (CASE WHEN $6 THEN 2147483647 ELSE input_cap END) AND
                        $3 >= 0 AND (output_cap=0 OR $3 <= output_cap)
            AND ($4 IS NULL OR $4 BETWEEN 0 AND $2) AND ($5 IS NULL OR $5 BETWEEN 0 AND $3)
            """,
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            estimatedInput && writer.Scalar(
                "SELECT 1 FROM weekly_charges WHERE attempt=$0",
                attempt
            ) == null
        ) == 1;
        if (!settled)
            writer.Exec(
                "UPDATE attempts SET state='uncertain',input=$2,output=$3 "
                    + "WHERE run=$0 AND id=$1 AND state='reserved'",
                run,
                attempt,
                input,
                output
            );
        writer.Exec(
            "UPDATE attempts SET settled=$2,duration=$3,finish=$4 WHERE run=$0 AND id=$1",
            run,
            attempt,
            settled ? DateTimeOffset.UtcNow.ToString("O") : null,
            elapsedMs,
            finish == null ? null : catalog.Secrets.Redact(finish)
        );
        writer.DescendantProjectionChanged(run);
        return settled;
    }
    );

    private OutputLimit CheckReservation(
        string run,
        int inputCap,
        OutputLimit output,
        bool allowReduction
    )
    {
        string root = writer.BudgetRoot(run);
        if (!policyCurrent(run))
            throw new InvalidOperationException("invocation_authority_changed");
        Usage used = UsageForRun(root, true);
        if (!OperationScope.CanAdmit(
            run,
            writer.Scalar("SELECT state FROM runs WHERE id=$0", run) as string
        ) || inputCap < 1 || output.Tokens < 1)
            throw new InvalidOperationException("provider_budget_unavailable");
        CheckUnsettledAttempts(run, root);
        CheckDiscoveryBudget(root);
        if (used.Calls >= Limits.Calls)
            throw new InvalidOperationException("provider_call_limit");
        if (Limits.CumulativeInput == null && Limits.CumulativeOutput == null)
            return output;
        (long chargedInput, long chargedOutput) = writer
            .Rows(
                """
                SELECT coalesce(sum(CASE WHEN state<>'settled' THEN input_cap
                                      WHEN $1 THEN input ELSE max(input,input_cap) END),0),
                coalesce(sum(CASE WHEN state='settled' AND $1 THEN output ELSE
                           output_cap END),0)
                FROM attempts WHERE run IN (SELECT child FROM run_lineage WHERE ancestor=$0)
                """,
                r => (r.GetInt64(0), r.GetInt64(1)),
                root,
                Limits.ReuseSettledReservations
            )
            .Single();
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
        List<(string State, string? Visit)> unsettled = writer.Rows(
            "SELECT a.state,a.visit FROM attempts a WHERE a.run=$0 AND a.state<>'settled'",
            r => (State: r.GetString(0), Visit: r.IsDBNull(1) ? null : r.GetString(1)),
            run
        );
        if (unsettled.Any(
            a => a.State != "reserved" || !OperationScope.Allows(run)
                || !OperationScope.OtherActive(run, a.Visit)
        ) || writer.Scalar(
            "SELECT 1 FROM attempts WHERE state='uncertain' "
                    + "AND (run=$0 OR run IN (SELECT child FROM run_lineage WHERE ancestor=$0))",
            root
        ) != null)
            throw new InvalidOperationException("usage_uncertain");
    }

}

public sealed partial class RunStore
{
    /// <summary>Returns available request or response evidence for a model attempt.</summary>
    public ModelValueEvidence ModelEvidence(
        string owner,
        string run,
        string attempt,
        string direction
    )
    {
        if (direction is not ("request" or "response"))
            throw new ApiError(422, "invalid_evidence_reference");
        lock (writer.Sync)
        {
            Get(owner, run);
            if (writer.Scalar(
                "SELECT 1 FROM attempts WHERE run=$0 AND id=$1",
                run,
                attempt
            ) == null)
                throw new ApiError(404, "unknown_model_invocation");
            return writer.Rows(
                "SELECT availability,parts FROM model_evidence WHERE attempt=$0 AND direction=$1",
                r => new ModelValueEvidence(
                    attempt,
                    direction,
                    r.GetString(0),
                    r.IsDBNull(1) ? null : JsonSerializer.Deserialize<JsonElement>(
                    r.GetString(1)
                )
                ),
                attempt,
                direction
            ).SingleOrDefault() ?? new(attempt, direction, "unavailable", null);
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
        bool estimatedInput = false
    ) =>
        accounting.Settle(
            run,
            attempt,
            input,
            output,
            cached,
            reasoning,
            elapsedMs,
            finish,
            estimatedInput
        );
}
