using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
{
    internal sealed record Reminder(string Id, long Revision, string Scope, string Cue)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Expectation { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? ReconsiderWhen { get; init; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ExperienceSummary? CitedExperience { get; init; }

        internal Reminder Fit(int bytes)
        {
            if (Capacity.SerializedSize(this) <= bytes)
                return this;
            // Do not truncate a condition or strip a qualification from an expectation.
            Reminder compact = this with { Expectation = null, ReconsiderWhen = null };
            if (Capacity.SerializedSize(compact) <= bytes)
                return compact;
            return compact with { CitedExperience = null };
        }
    }

    // A presentation records selection only. It cannot authorise a revision or prove use.
    internal List<Reminder> Reminders(BrainReceipt item, string situation, int available)
    {
        lock (writer.Sync)
        {
            if (available <= 0 || item.RunId == null || string.IsNullOrWhiteSpace(situation))
                return [];
            (BrainReceipt current, BrainSettings settings, bool external) = Activation(item.RunId);
            if (external || current.EventId != item.EventId || settings.RecallLimit <= 0)
                return [];
            if (!IsOperatorEvent(item.EventId) && !IsDiscovery(item.EventId))
                return [];
            string[] words = Words(situation).Take(128).ToArray();
            if (words.Length == 0 || writer.Scalar("SELECT 1 FROM memory_terms LIMIT 1") == null)
                return [];
            string profile = IsDiscovery(item.EventId)
                ? OriginProfile(item.RunId) : CommandProfile(item.RunId) ?? "none";
            int allowance = Math.Min(EvidenceBudget / 8, 1024);
            List<Reminder> matches = Associated(words, profile, item.RunId);
            if (matches.Count == 0)
                return [];
            string? origin = IsDiscovery(item.EventId)
                ? DiscoveryOrigin(item.EventId) : item.EventId;
            return writer.Write(
                () => Present(
                    matches,
                    item.RunId,
                    settings.RecallLimit,
                    allowance,
                    available,
                    cue => CitedHistory(cue, origin, profile)
                )
            );
        }
    }

    // Discovery uses the environment of the original event, never its own command authority.
    private string OriginProfile(string run) => writer.Scalar(
        """
        SELECT substr(e.environment,2) FROM discovery_items i
        JOIN brain_inbox b ON b.event=i.origin JOIN runs r ON r.id=b.run
        JOIN session_environments e ON e.session=r.session WHERE i.run=$0
        """,
        run
    ) as string ?? "none";

    private List<Reminder> Associated(string[] words, string profile, string run) => writer.Rows(
        """
        WITH hits AS (
            SELECT id,count(*) AS matches,max(length(phrase)) AS specificity
            FROM memory_terms WHERE word IN (SELECT value FROM json_each($0))
                AND instr($1,' '||phrase||' ')>0 GROUP BY id
        )
        SELECT d.id,d.revision,json_extract(v.payload,'$.scope'),json_extract(v.payload,'$.cue'),
            CASE WHEN d.name=$3 THEN json_extract(v.payload,'$.expectation') END,
            CASE WHEN d.name=$3 THEN json_extract(v.payload,'$.reconsiderWhen') END
        FROM hits h JOIN documents d USING(id) JOIN document_versions v USING(id,revision)
        JOIN learned_documents l USING(id,revision)
        WHERE d.owner='local' AND d.personal=1
            AND coalesce(json_extract(v.payload,'$.profile'),$2)=$2
            AND NOT EXISTS(SELECT 1 FROM memory_challenges WHERE target=d.id)
            AND NOT EXISTS(SELECT 1 FROM memory_presentations p
                WHERE p.run=$4 AND p.id=d.id AND p.revision=d.revision)
        ORDER BY matches DESC,specificity DESC,json_extract(v.payload,'$.profile') IS NULL,
            v.created DESC,length(json_extract(v.payload,'$.cue')),d.rowid DESC LIMIT 32
        """,
        r => new Reminder(r.GetString(0), r.GetInt64(1), r.GetString(2), r.GetString(3))
        {
            Expectation = Text(r, 4),
            ReconsiderWhen = Text(r, 5),
        },
        JsonSerializer.Serialize(words.Distinct()),
        " " + string.Join(' ', words) + " ",
        profile,
        ProcedureMemory,
        run
    );

    private List<Reminder> Present(
        List<Reminder> matches,
        string run,
        int limit,
        int allowance,
        int available,
        Func<Reminder, ExperienceSummary?> history
    )
    {
        (int count, int spent) = writer.Rows(
            "SELECT count(*),coalesce(sum(bytes),0) FROM memory_presentations WHERE run=$0",
            r => (r.GetInt32(0), r.GetInt32(1)),
            run
        ).Single();
        // Reserve the JSON property, brackets and separators once per response.
        const int overhead = 24;
        int remaining = Math.Min(available, allowance - spent) - overhead;
        List<Reminder> selected = [];
        foreach (Reminder candidate in matches.DistinctBy(
            m => (m.Scope, m.Cue, m.Expectation, m.ReconsiderWhen)
        ))
        {
            if (count + selected.Count >= limit)
                break;
            Reminder enriched = candidate with { CitedExperience = history(candidate) };
            Reminder match = enriched.Fit(remaining - 1);
            int bytes = Capacity.SerializedSize(match);
            if (bytes + 1 > remaining)
                continue;
            writer.Exec(
                "INSERT INTO memory_presentations VALUES($0,$1,$2,$3)",
                run,
                match.Id,
                match.Revision,
                bytes + 1 + (selected.Count == 0 ? overhead : 0)
            );
            remaining -= bytes + 1;
            selected.Add(match);
        }
        return selected;
    }
}
