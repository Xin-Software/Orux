using System.Text.Json;
using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore : ICommandRequests
{
    bool ICommandRequests.CanConnect(string run)
    {
        lock (writer.Sync)
            return CommandProfile(run) != null;
    }

    object ICommandRequests.Request(string run, string call, JsonElement request)
    {
        Fields.Object(request, "method", "params");
        string method = Argument(request, "method");
        JsonElement data = request.GetProperty("params");
        lock (writer.Sync)
        {
            BrainConfig config = RequireBrain();
            if (!config.Enabled || !OperationAdmitted(run) || CommandProfile(run) == null
                || writer.Scalar(
                    """
                    SELECT 1 FROM local_calls c JOIN runs r ON r.id=c.run
                    WHERE c.run=$0 AND c.id=$1 AND c.intent=1 AND c.done=0
                        AND c.tool='shell' AND r.session=$2
                    """,
                    run,
                    call,
                    config.Active.SessionId
                ) == null)
                throw Denied();
            DemandResource(run, "tool", BuiltInTools.Shell);
            string brain = config.Active.Version;
            if (method == "predict")
                return Forecast(run, call, data);
            if (method == "delegate")
                return AttemptTask(run, call, brain, data);
            if (method == "observe")
                return ObserveEffect(run, call, data);
            return ReadCommand(brain, method, data);
        }
    }

    private object ReadCommand(string brain, string method, JsonElement data)
    {
        if (method == "document")
        {
            Fields.Object(data, "id");
            StoredDocument item = ReadDocument("local", Argument(data, "id"));
            if (!item.Personal)
                throw Denied();
            return item;
        }
        long offset = Fields.Number(data, "offset", 0);
        if (method == "search")
            return SearchEvidence(data, offset);
        if (method == "work")
        {
            Fields.Object(data, "offset", "parent", "key");
            string? parent = Fields.Text(data, "parent", 128);
            string? key = Fields.Text(data, "key", 128);
            return TaskStatus(offset, parent, key);
        }
        Fields.Object(data, "offset");
        return method switch
        {
            "interactions" => TaskInteractions(offset),
            "workflows" => DiscoverTasks(brain, offset),
            "promises" => Promises(null, offset).Take(4),
            _ => throw Denied(),
        };
    }

    private object SearchEvidence(JsonElement data, long offset)
    {
        Fields.Object(data, "query", "offset");
        string query = Argument(data, "query");
        return new
        {
            notes = SearchMemories("local", query, null, offset).Items.Take(4),
            documents = MatchDocuments(new("local", true), query, out _)
                .Skip((int)Math.Min(offset, int.MaxValue)).Take(4)
                .Select(id => ReadDocument("local", id))
                .Select(d => new { d.Id, d.Revision, d.Name, d.RunId, d.EvidenceEvents })
                .ToList(),
        };
    }

    // Only independent work descended from an operator activation is visible.
    // A subscription alone does not confer access to another execution's result.
    private const string OperatorTasks = """
        WITH tasks AS (
            SELECT i.child AS id,b.thread,b.event,i.parent,i.call_key,i.visit FROM invocations i
            JOIN run_lineage l ON l.child=i.parent
            JOIN brain_origins o ON o.run=l.ancestor
            JOIN brain_inbox b ON b.event=o.event
            WHERE i.child=i.root AND instr(o.event,' ')=0
        )

        """;

    private object TaskInteractions(long offset) =>
        writer.Rows(
            OperatorTasks + """
            SELECT t.id,q.id,q.kind,substr(q.title,1,256),substr(q.description,1,512),t.thread
            FROM tasks t JOIN run_tree tree ON t.id=tree.ancestor
            JOIN block_questions q ON q.run=tree.child
            WHERE q.state='pending' ORDER BY q.rowid LIMIT 4 OFFSET $0
            """,
            r => new
            {
                runId = r.GetString(0),
                interactionId = r.GetString(1),
                kind = r.GetString(2),
                title = Text(r, 3),
                description = Text(r, 4),
                conversationId = r.GetString(5),
            },
            offset
        );

    private object TaskStatus(long offset, string? parent, string? key) =>
        writer.Rows(
            OperatorTasks + """
            SELECT r.id,r.workflow,r.version,r.state,r.session,substr(r.result,1,1024),
                (SELECT q.id FROM block_questions q JOIN run_tree t ON t.child=q.run
                 WHERE t.ancestor=r.id AND q.state='pending' LIMIT 1),tasks.thread,
                tasks.event,s.focus,tasks.parent,tasks.call_key,substr(r.prompt,1,128),p.session
            FROM tasks JOIN runs r ON r.id=tasks.id JOIN runs p ON p.id=tasks.parent
            LEFT JOIN followup_subjects s ON s.work=$1||tasks.id
            WHERE r.owner='local' AND ($2 IS NULL OR tasks.parent=$2)
                AND ($3 IS NULL OR (tasks.visit='command' AND tasks.call_key=$3))
            ORDER BY r.rowid DESC LIMIT 8 OFFSET $0
            """,
            r => new
            {
                runId = r.GetString(0),
                workflow = r.GetString(1),
                version = r.GetString(2),
                state = r.GetString(3),
                sessionId = Text(r, 4),
                outcome = Text(r, 5),
                interactionId = Text(r, 6),
                conversationId = r.GetString(7),
                eventId = r.GetString(8),
                contextId = Text(r, 9),
                parent = r.GetString(10),
                key = r.GetString(11),
                input = Text(r, 12),
                receipt = AcceptedTask(
                    r.GetString(0),
                    r.GetString(10),
                    r.GetString(4),
                    Text(r, 13),
                    r.GetString(2)
                ),
            },
            offset,
            WorkflowPrefix,
            parent,
            key
        );
}
