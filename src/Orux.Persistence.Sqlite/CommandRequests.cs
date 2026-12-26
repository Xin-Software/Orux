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
                || writer.Dispatch.LocalCalls.ReadRequest(run, call, config.Active.SessionId) ==
                    null)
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

    private object TaskInteractions(long offset) =>
        writer.Execution.Invocations.TaskInteractions(offset).Select(r => new
        {
            runId = r.Id,
            interactionId = r.Question,
            kind = r.Kind,
            title = r.Title,
            description = r.Description,
            conversationId = r.Thread,
        }).ToList();

    private object TaskStatus(long offset, string? parent, string? key) =>
        writer.Execution.Invocations.TaskStatus(offset, WorkflowPrefix, parent, key).Select(r => new
        {
            runId = r.Id,
            workflow = r.Workflow,
            version = r.Version,
            state = r.State,
            sessionId = r.Session,
            outcome = r.Outcome,
            interactionId = r.Interaction,
            conversationId = r.Thread,
            eventId = r.Event,
            contextId = r.Focus,
            parent = r.Parent,
            key = r.CallKey,
            input = r.Input,
            receipt = AcceptedTask(
                r.Id,
                r.Parent,
                r.Session!,
                r.ParentSession,
                r.Version),
        }).ToList();
}
