namespace Orux.Persistence.Sqlite;

internal sealed class AttemptsMap(SqliteWriteContext db)
{
    internal sealed class ExecutionPressureRow
    {
        internal string? Block { get; init; }
        internal string Id { get; init; } = null!;
        internal string Tools { get; init; } = null!;
        internal int Count { get; init; }
    }

    internal sealed class ModelInvocationsRow
    {
        internal string? Visit { get; init; }
        internal string? Block { get; init; }
        internal string? Settled { get; init; }
        internal string? Provider { get; init; }
        internal string? Model { get; init; }
        internal long? Input { get; init; }
        internal long? Output { get; init; }
        internal long? Cached { get; init; }
        internal long? Reasoning { get; init; }
        internal string? Finish { get; init; }
        internal string? Availability { get; init; }
        internal string? OutputAvailability { get; init; }
        internal string? Source { get; init; }
        internal string? Price { get; init; }
        internal long? Brief { get; init; }
        internal long? Extended { get; init; }
        internal double? Duration { get; init; }
        internal string? Previous { get; init; }
        internal string? Report { get; init; }
        internal long? Total { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal string State { get; init; } = null!;
        internal string Started { get; init; } = null!;
        internal long InputCap { get; init; }
        internal long OutputCap { get; init; }
        internal string Section { get; init; } = null!;
        internal long Bytes { get; init; }
    }

    internal sealed class ChargesRow
    {
        internal string? Stimulus { get; init; }
        internal long? Tokens { get; init; }
        internal long? GbpNano { get; init; }
        internal string? Provider { get; init; }
        internal string? Model { get; init; }
        internal string? Price { get; init; }
        internal long? Input { get; init; }
        internal long? Output { get; init; }
        internal long? VerifiedInput { get; init; }
        internal long? VerifiedOutput { get; init; }
        internal string Id { get; init; } = null!;
        internal string Run { get; init; } = null!;
        internal long Period { get; init; }
        internal long Ri { get; init; }
        internal long Ro { get; init; }
        internal long InputCap { get; init; }
        internal long OutputCap { get; init; }
        internal string BillingState { get; init; } = null!;
    }

    internal sealed class CumulativeProgressRow
    {
        internal long Activations { get; init; }
        internal long Requests { get; init; }
        internal long InputTokens { get; init; }
        internal long OutputTokens { get; init; }
        internal long Unsettled { get; init; }
        internal long Commands { get; init; }
        internal long NonzeroExits { get; init; }
    }

    internal sealed class CheckUnsettledAttemptsRow
    {
        internal string? Visit { get; init; }
        internal string State { get; init; } = null!;
    }

    internal sealed class CheckReservationRow
    {
        internal long Used { get; init; }
        internal long Reserved { get; init; }
    }

    internal sealed class UsageForRunRow
    {
        internal long Calls { get; init; }
        internal long ReservedInput { get; init; }
        internal long ReservedOutput { get; init; }
        internal long ReportedInput { get; init; }
        internal long ReportedOutput { get; init; }
        internal long Unsettled { get; init; }
        internal long ReportedCachedInput { get; init; }
        internal long ReportedReasoning { get; init; }
    }

    internal List<string?> CanRecoverDecision(string runId) =>
        db.Query<string?>(
            "SELECT block FROM attempts WHERE run=@runId AND state!='settled'",
            new { runId });

    internal List<ChargesRow> Charges(string? cursor) =>
        db.Query<ChargesRow>(
            """
            SELECT a.id,a.run,a.provider,a.model,w.period,w.price,w.ri,w.ro, a.input_cap AS
                InputCap , a.output_cap AS OutputCap,a.input,a.output, v.billing_state AS
                BillingState , w.verified_input AS VerifiedInput, w.verified_output AS
                VerifiedOutput ,o.stimulus,p.tokens, p.gbp_nano AS GbpNano FROM attempts a JOIN
                weekly_charges w ON w.attempt=a.id
            JOIN weekly_attempts v ON v.id=a.id
            LEFT JOIN invocations i ON i.child=a.run
            LEFT JOIN operating_admissions o ON o.root=coalesce(i.root,a.run)
            LEFT JOIN operating_periods p ON p.period=w.period
            WHERE @cursor IS NULL OR a.rowid<(SELECT rowid FROM attempts WHERE id=@cursor)
            ORDER BY a.rowid DESC LIMIT 33
            """,
            new { cursor });

    internal List<CheckReservationRow> CheckReservation(
        string root,
        bool reuseSettledReservations) =>
        db.Query<CheckReservationRow>(
            """
            SELECT coalesce(sum(CASE WHEN state<>'settled' THEN input_cap
                                  WHEN @reuseSettledReservations THEN input ELSE max(input,
                input_cap) END),0) AS Used, coalesce(sum(CASE WHEN state='settled' AND
                @reuseSettledReservations THEN output ELSE
                       output_cap END),0) AS Reserved FROM attempts WHERE run IN (SELECT child
                FROM run_lineage WHERE ancestor=@root)
            """,
            new { root, reuseSettledReservations });

    internal List<CheckUnsettledAttemptsRow> CheckUnsettledAttempts(string run) =>
        db.Query<CheckUnsettledAttemptsRow>(
            """
            SELECT a.state,a.visit FROM attempts a WHERE a.run=@run AND a.state<>'settled'
            """,
            new { run });

    internal List<CumulativeProgressRow> CumulativeProgress(
        bool discovery,
        string item) =>
        db.Query<CumulativeProgressRow>(
            """
            WITH RECURSIVE roots AS (
                SELECT run FROM brain_origins WHERE @discovery AND discovery_item=@item
                UNION ALL SELECT run FROM brain_origins WHERE NOT @discovery AND event=@item
            ), included AS (
                SELECT run FROM roots UNION
                SELECT child FROM invocations JOIN included ON parent=included.run
            )
            SELECT (SELECT count(*) FROM roots) AS Activations, count(*) AS Requests,
                coalesce(sum(input),0) AS InputTokens, coalesce(sum(output),0) AS OutputTokens
                , count(*) FILTER (WHERE state!='settled') AS Unsettled, (SELECT count(*) FROM
                local_calls WHERE tool='shell' AND run IN included) AS Commands, (SELECT
                count(*) FROM local_calls c JOIN process_results p ON p.call=c.id
                    WHERE c.tool='shell' AND c.run IN included AND p.exit_code!=0) AS
                NonzeroExits FROM attempts WHERE run IN included
            """,
            new { discovery, item });

    internal List<ExecutionPressureRow> ExecutionPressure(string run) =>
        db.Query<ExecutionPressureRow>(
            """
            SELECT a.id,a.block,a.proposal_tools AS Tools,a.proposal_count AS Count
            FROM attempts a WHERE a.run=@run AND a.proposal_tools IS NOT NULL ORDER BY a.rowid
                DESC LIMIT 1
            """,
            new { run });

    internal List<ModelInvocationsRow> ModelInvocations(
        string run,
        long cursor,
        int pageLimit) =>
        db.Query<ModelInvocationsRow>(
            """
            SELECT a.id,a.run,a.visit,a.block,a.state,a.started,a.settled,a.provider,a.model,
                a.input_cap AS InputCap, a.output_cap AS OutputCap,a.input,a.output,a.cached,
                a.reasoning,
            a.duration,a.finish,p.availability, q.availability AS OutputAvailability,
                a.limit_source AS Source,
                a.cache_total AS Total,a.cache_brief AS Brief,a.cache_extended AS Extended,
                a.previous,a.section,a.change_bytes AS Bytes,w.price,a.report
            FROM attempts a
            LEFT JOIN weekly_charges w ON w.attempt=a.id
            LEFT JOIN model_evidence p ON p.attempt=a.id AND p.direction='request'
            LEFT JOIN model_evidence q ON q.attempt=a.id AND q.direction='response'
            WHERE a.run=@run AND a.rowid>@cursor ORDER BY a.rowid LIMIT @pageLimit
            """,
            new { run, cursor, pageLimit });

    internal long? ReadCheckUnsettledAttempts(string root) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM attempts WHERE state='uncertain' AND (run=@root OR run IN (SELECT
                child FROM run_lineage WHERE ancestor=@root))
            """,
            new { root });

    internal object? ReadExecutionPressure(string run) =>
        db.Scalar(
            """
            SELECT finish FROM attempts WHERE run=@run ORDER BY rowid DESC LIMIT 1
            """,
            new { run });

    internal long? ReadModelEvidence(string run, string attempt) =>
        db.Scalar<long?>(
            "SELECT 1 FROM attempts WHERE run=@run AND id=@attempt", new { run, attempt });

    internal long? ReadOperationUncertain(string run, string visit) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM attempts a WHERE a.run=@run AND (a.visit=@visit OR a.visit IS NULL)
                AND a.state<>'settled'
            """,
            new { run, visit });

    internal object? ReadRecentDiscoveryRequests(string started) =>
        db.Scalar(
            """
            SELECT count(*) FROM attempts a
            LEFT JOIN invocations i ON i.child=a.run
            JOIN brain_origins d ON d.run=coalesce(i.root,a.run) AND d.discovery_item IS NOT NULL
            WHERE a.started>@started
            """,
            new { started });

    internal object? ReadRecordCursor(string run, string after) =>
        db.Scalar("SELECT rowid FROM attempts WHERE run=@run AND id=@after", new { run, after });

    internal object? ReadRecordProposals(string attempt) =>
        db.Scalar(
            """
            SELECT r.version FROM attempts a JOIN runs r ON r.id=a.run WHERE a.id=@attempt
            """,
            new { attempt });

    internal long? ReadSettleReported(
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        long? total,
        long? brief,
        long? extended) =>
        db.Scalar<long?>(
            """
            SELECT 1 FROM attempts a WHERE a.reported=1 AND a.id=@attempt
            AND a.cache_total IS @total AND a.cache_brief IS @brief AND a.cache_extended IS
                @extended
            AND a.input IS @input AND a.output IS @output AND a.cached IS @cached AND
                a.reasoning IS @reasoning
            """,
            new { attempt, input, output, cached, reasoning, total, brief, extended });

    internal object? ReadSettleReportedState(string run, string attempt) =>
        db.Scalar(
            "SELECT state FROM attempts WHERE run=@run AND id=@attempt",
            new { run, attempt });

    internal List<UsageForRunRow> UsageForRun(string run, bool inclusive) =>
        db.Query<UsageForRunRow>(
            """
            SELECT count(*) AS Calls, COALESCE(sum(input_cap),0) AS ReservedInput,
                COALESCE(sum(output_cap),0) AS ReservedOutput, COALESCE(sum(input),0) AS
                ReportedInput , COALESCE(sum(output),0) AS ReportedOutput, COALESCE(sum(CASE
                WHEN state<>'settled' THEN 1 ELSE 0 END),0) AS Unsettled, COALESCE(sum(cached),
                0) AS ReportedCachedInput, COALESCE(sum(reasoning),0) AS ReportedReasoning
                FROM attempts
            WHERE run=@run OR (@inclusive AND run IN (SELECT child FROM run_lineage WHERE
                ancestor=@run))
            """,
            new { run, inclusive });

    internal int InsertReserveAttempt(
        string id,
        string run,
        int inputCap,
        int outputCap,
        string? block,
        string? visit,
        string started,
        string? provider,
        string? model,
        string source) =>
        db.Execute(
            """
            INSERT INTO attempts(id, run, input_cap, output_cap, input, output, state, block,
                visit, started, settled, provider, model, duration, finish, limit_source)
                    VALUES(@id,@run,
                @inputCap,@outputCap,NULL,NULL,'reserved',@block,@visit,@started,NULL,@provider,
                @model,NULL,NULL,@source)
            """,
            new { id, run, inputCap, outputCap, block, visit, started, provider, model, source });

    internal int UpdateSettleReported(
        string run,
        string attempt,
        string? settled,
        double? elapsedMs,
        string? finish) =>
        db.Execute(
            """
            UPDATE attempts SET settled=@settled,duration=@elapsedMs,finish=@finish WHERE
                run=@run AND id=@attempt
            """,
            new { run, attempt, settled, elapsedMs, finish });

    internal int UpdateSettleReportedInput(
        string run,
        string attempt,
        long? input,
        long? output,
        long? cached,
        long? reasoning,
        bool allowOverflow) =>
        db.Execute(
            """
            UPDATE attempts SET input=@input,output=@output,state='settled'
            WHERE run=@run AND id=@attempt AND state='reserved'
            AND @input BETWEEN 0 AND (CASE WHEN @allowOverflow THEN 2147483647 ELSE input_cap END)
                AND
                        @output >= 0 AND (output_cap=0 OR @output <= output_cap)
            AND (@cached IS NULL OR @cached BETWEEN 0 AND @input) AND (@reasoning IS NULL OR
                @reasoning BETWEEN 0 AND @output)
            """,
            new { run, attempt, input, output, cached, reasoning, allowOverflow });

    internal int UpdateSettleReportedState(string run, string attempt, long? input, long? output) =>
        db.Execute(
            """
            UPDATE attempts SET state='uncertain',input=@input,output=@output WHERE run=@run
                AND id=@attempt AND state='reserved'
            """,
            new { run, attempt, input, output });

    internal int RecordPromptChange(string attempt, string previous, string section, long bytes) =>
        db.Execute(
            "UPDATE attempts SET previous=@previous,section=@section,change_bytes=@bytes " +
            "WHERE id=@attempt",
            new { attempt, previous, section, bytes });

    internal int RecordWindow(string attempt, string? report) =>
        db.Execute("UPDATE attempts SET report=@report WHERE id=@attempt", new { attempt, report });

    internal int RecordProposals(string attempt, string tools, int callsLength) =>
        db.Execute(
            "UPDATE attempts SET proposal_tools=@tools,proposal_count=@callsLength " +
            "WHERE id=@attempt AND proposal_tools IS NULL",
            new { attempt, tools, callsLength });

    internal int Report(
        string attempt,
        long? cached,
        long? reasoning,
        long? total,
        long? brief,
        long? extended) =>
        db.Execute(
            """
            UPDATE attempts SET reported=1,cached=@cached,reasoning=@reasoning,
                cache_total=@total,cache_brief=@brief,cache_extended=@extended
            WHERE id=@attempt AND state='reserved' AND reported=0
            """,
            new { attempt, cached, reasoning, total, brief, extended });
}
