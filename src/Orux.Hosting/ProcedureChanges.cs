using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed class ProcedureChanges(RunStore store, WorkflowLibrary library)
{
    internal object Available(BrainReceipt item) => store.AvailableProcedures(item.RunId!);

    internal async Task Revise(
        BrainReceipt item,
        BrainDisposition? decision,
        JsonElement request
    )
    {
        if (decision == null)
            throw new ApiError(403, "forbidden");
        if (request.ValueKind != JsonValueKind.Object
            || Fields.Text(request, "id", 64) is not string id)
            throw new ApiError(422, "invalid_procedure");
        string grant = store.ProcedureGrant(item.RunId!, id);
        // Reject a conflicting prediction before publishing the revision.
        store.RecordPlan(item, decision);
        await library.Manage("revise", request, Protocol.Owner, grant, item.RunId);
    }

    private sealed record Proposal(JsonObject Decision, JsonObject Design, JsonArray Tests)
    {
        internal bool Create => (bool?)Design["create"] ?? false;
        internal string Id => Fields.Key((string?)Design["id"]);
        internal JsonElement Request => JsonSerializer.SerializeToElement(Design);

        internal static Proposal Read(string input)
        {
            JsonObject decision = JsonNode.Parse(input)!.AsObject();
            JsonObject design = decision["procedure"]!.AsObject();
            decision.Remove("procedure");
            if (design["tests"] is not JsonArray { Count: >= 1 and <= 8 } tests)
                throw new ApiError(422, "invalid_procedure_tests");
            design.Remove("tests");
            return new(decision, design, tests);
        }
    }

    internal async Task<WorkflowCall[]> Prepare(string run, string input)
    {
        BrainReceipt item = store.Activation(run).Item;
        Proposal proposal = Proposal.Read(input);
        string grant = store.ProcedureGrant(run, proposal.Id, proposal.Create);
        proposal.Decision.Remove("operationId");
        proposal.Decision.Remove("learning");
        proposal.Decision.Remove("reflect");
        BrainDisposition decision = BrainDisposition.Read(proposal.Decision.ToJsonString());
        if (decision.State != "handled" || !proposal.Decision.ContainsKey("disposition"))
            throw new ApiError(422, "invalid_brain_disposition");
        store.RecordPlan(item, decision);
        var target = (CallableWorkflow)await library.Manage(
            "trial",
            proposal.Request,
            Protocol.Owner,
            grant,
            run
        );
        store.PermitTrial(run, target, grant, proposal.Create);
        return proposal.Tests.Select(
            (test, index) => new WorkflowCall(
                $"test-{index}",
                target.Binding,
                target.Input.Encode(JsonSerializer.SerializeToElement(test!["input"]))
            )
        ).ToArray();
    }

    internal async Task<string> Publish(
        string run,
        string input,
        IReadOnlyList<Invocation> trials
    )
    {
        Proposal proposal = Proposal.Read(input);
        if (trials.Count != proposal.Tests.Count)
            throw new ApiError(409, "missing_procedure_tests");
        for (int i = 0; i < trials.Count; i++)
            Check(trials[i], proposal.Tests[i]!.AsObject(), i);
        string grant = store.ProcedureGrant(run, proposal.Id, proposal.Create);
        proposal.Design["testedVersion"] = store.Get(Protocol.Owner, trials[0].Child)
            .WorkflowVersion;
        string evidence = Fields.Text(proposal.Request, "evidence", 1024)!;
        proposal.Design["evidence"] = JsonSerializer.Serialize(
            new { reason = evidence, tests = trials.Select(t => t.Child) }
        );
        await library.Manage("tested", proposal.Request, Protocol.Owner, grant, run);
        return proposal.Decision.ToJsonString();
    }

    private static void Check(Invocation trial, JsonObject test, int index)
    {
        if (!test.ContainsKey("input") || !test.ContainsKey("expected"))
            throw new ApiError(422, "invalid_procedure_tests");
        if (trial.State != "completed" || trial.Output == null || trial.Key != $"test-{index}"
            || !JsonNode.DeepEquals(test["expected"], JsonNode.Parse(trial.Output)))
            throw new ApiError(422, "procedure_test_failed");
    }
}
