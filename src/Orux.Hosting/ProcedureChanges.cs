using Orux.Application;
using System.Text.Json.Nodes;
using System.Text.Json;
using Orux.Core;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed class ProcedureChanges(
    ICommandBus commands,
    IQueryBus queries,
    WorkflowLibrary library)
{
    internal object Available(BrainReceipt item) =>
        queries.Get<AvailableProceduresQuery, List<ProcedureOffer>>(
        new AvailableProceduresQuery(item.RunId!)).Require();

    internal async Task Revise(
        BrainReceipt item,
        string decision,
        JsonElement request)
    {
        if (request.ValueKind != JsonValueKind.Object
            || Fields.Text(request, "id", 64) is not string id)
            throw new ApiError(422, "invalid_procedure");
        string proposal = decision + request.GetRawText();
        if (queries.Get<PublishedProcedureQuery, bool>(
            new PublishedProcedureQuery(item.RunId!, proposal)).Require())
            return;
        string grant = queries.Get<ProcedureGrantQuery, string>(
            new ProcedureGrantQuery(item.RunId!, id, Create: false)).Require();
        _ = commands.Send<PrepareProcedureCommand, bool>(
            new PrepareProcedureCommand(item.RunId!, id, grant, proposal, decision)).Require();
        await library.Manage("revise", request, Protocol.Owner, grant, item.RunId);
    }

    private sealed record Proposal(JsonObject Decision, JsonObject Design, JsonArray Tests)
    {
        internal bool Create => (bool?)Design["create"] ?? false;
        internal string Id => Fields.Key((string?)Design["id"]);
        internal JsonElement Request => JsonSerializer.SerializeToElement(Design);

        internal string Settlement()
        {
            var body = (JsonObject)Decision.DeepClone();
            RecordJson.OperationId(body, replace: false);
            body.Remove("learning");
            body.Remove("reflect");
            body.Remove("compare");
            string decision = body.ToJsonString();
            if (!body.ContainsKey("disposition")
                || BrainDisposition.Read(decision).State != "handled")
                throw new ApiError(422, "invalid_brain_disposition");
            return decision;
        }

        internal static Proposal Read(string input)
        {
            JsonObject decision = JsonNode.Parse(input)!.AsObject();
            JsonObject design = decision["procedure"]!.AsObject();
            decision.Remove("procedure");
            if (design["tests"] is not JsonArray { Count: >= 1 and <= 8 } tests)
                throw new ApiError(422, "invalid_procedure_tests");
            foreach (JsonNode? test in tests)
                if (test is not JsonObject sample || !sample.ContainsKey("input")
                    || !sample.ContainsKey("expected"))
                    throw new ApiError(422, "invalid_procedure_tests");
            design.Remove("tests");
            return new(decision, design, tests);
        }
    }

    private string PrepareDecision(string run, string input, Proposal proposal)
    {
        string grant = queries.Get<ProcedureGrantQuery, string>(
            new ProcedureGrantQuery(run, proposal.Id, proposal.Create)).Require();
        _ = commands.Send<PrepareProcedureCommand, bool>(
            new PrepareProcedureCommand(
                run,
                proposal.Id,
                grant,
                input,
                proposal.Settlement())).Require();
        return grant;
    }

    internal async Task<WorkflowCall[]> Prepare(string run, string input)
    {
        Proposal proposal = Proposal.Read(input);
        string grant = PrepareDecision(run, input, proposal);
        var target = (CallableWorkflow)await library.Manage(
            "trial",
            proposal.Request,
            Protocol.Owner,
            grant,
            run);
        _ = commands.Send<PermitTrialCommand, int>(
            new PermitTrialCommand(run, target, grant, proposal.Create)).Require();
        return proposal.Tests.Select(
            (test, index) => new WorkflowCall(
                $"test-{index}",
                target.Binding,
                target.Input.Encode(JsonSerializer.SerializeToElement(test!["input"])))).ToArray();
    }

    internal async Task<string> Publish(
        string run,
        string input,
        Func<IReadOnlyList<Invocation>> consume)
    {
        Proposal proposal = Proposal.Read(input);
        if (queries.Get<PublishedProcedureQuery, bool>(
            new PublishedProcedureQuery(run, input)).Require())
            return proposal.Decision.ToJsonString();
        IReadOnlyList<Invocation> trials = consume();
        if (trials.Count != proposal.Tests.Count)
            throw new ApiError(409, "missing_procedure_tests");
        for (int i = 0;
i < trials.Count;
i++)
            Check(trials[i], proposal.Tests[i]!.AsObject(), i);
        string grant = PrepareDecision(run, input, proposal);
        proposal.Design["testedVersion"] = queries.Get<GetRunQuery, Run>(
            new(Protocol.Owner, trials[0].Child)).Require()
            .WorkflowVersion;
        string evidence = Fields.Text(proposal.Request, "evidence", 1024)!;
        proposal.Design["evidence"] = JsonSerializer.Serialize(
            new { reason = evidence, tests = trials.Select(t => t.Child) });
        await library.Manage("tested", proposal.Request, Protocol.Owner, grant, run);
        return proposal.Decision.ToJsonString();
    }

    private static void Check(Invocation trial, JsonObject test, int index)
    {
        if (trial.State != "completed" || trial.Output == null || trial.Key != $"test-{index}"
            || !JsonNode.DeepEquals(test["expected"], JsonNode.Parse(trial.Output)))
            throw new ApiError(422, "procedure_test_failed");
    }
}
