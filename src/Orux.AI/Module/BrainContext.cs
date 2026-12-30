using Orux.Application.Resources.Commands;
using Orux.Application.Accounting;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Brain;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Orux.Workflows;

namespace Orux.AI;

internal static class BrainManager
{
    // The supplied manager is a wire. Do not allocate a child execution and copy
    // the transcript for each tool round. Edited graphs use ordinary durable calls.
    internal static bool PassThrough(
        ActivityExecutionContext c,
        Catalog catalog,
        ContextWorkflowAssignment manager)
    {
        IResourceUse resources = c.GetRequiredService<IResourceUse>();
        string run = c.ExecutionRunId();
        if (c.GetService<IBrainGuidance>() is not { } brain || brain.InstructionsFor(run) == null)
            return false;
        if (!catalog.TryCallable(manager.Binding, out CallableWorkflow? target)
            || !catalog.Available(target) || target.Grants.Length != 0)
            return false;
        if (!Identity(catalog.DesignFor(target.Version), manager.Outcome))
            return false;
        if (c.GetProperty<bool>("contextRecorded"))
            return true;
        resources.RecordResource(
            run,
            new("workflow", target.Name, 1, target.Revision, target.Description));
        c.SetProperty("contextRecorded", true);
        return true;
    }

    private static bool Identity(WorkflowDesign? graph, string outcome)
    {
        if (graph is not { Id: "manage-context", Rows: [var input, var result] }
            || graph.Data?.Variables.Length != 0)
            return false;
        if (input.Kind != "Workflow Input" || input.Id != graph.Start
            || input.Routes is not [{ Output: null, Grants: null } route])
            return false;
        return route.To == result.Id && result.Outcome == outcome
            && result is
            {
                Kind: "Return",
                Routes: [{ To: "$finish", Output: null, Grants: null }],
                Value: { Kind: "reference", Source: string source },
            }
            && source == $"ports.{input.Id}.{route.Id}";
    }
}

internal static class CustomContext
{
    internal static string RequestInput(ActivityExecutionContext c, WorkflowRow row)
    {
        JsonElement current = WorkflowValues.WorkingContext(c, row.Id);
        ContextContract.Validate(current, allowPendingCalls: false, policy: Capacity.Current);
        return current.GetRawText();
    }

    // A full checkpoint can fail before the next manager invocation. Only the
    // default pass-through policy permits automatic eviction at this boundary.
    internal static JsonElement Fit(
        ActivityExecutionContext c,
        JsonElement prior,
        JsonElement combined)
    {
        int limit = Capacity.Current.ContextBytes;
        int before = JsonMarshal.GetRawUtf8Value(combined).Length;
        int count = combined.GetProperty("messages").GetArrayLength();
        if (!c.GetProperty<bool>("contextRecorded")
            || (before <= limit && count <= ContextContract.MaximumMessages))
            return combined;
        ChatMessage[] history = ContextMessages.Read(prior, forRequest: false).ToArray();
        JsonElement[] messages = combined.GetProperty("messages").EnumerateArray().ToArray();
        int bytes = before;
        var omitted = new HashSet<int>();
        foreach (Range exchange in RequestCost.Removable(history, compactTools: true))
        {
            for (int i = exchange.Start.Value;
i < exchange.End.Value;
i++)
                if (history[i].Role != ChatRole.System && omitted.Add(i))
                    bytes -= JsonMarshal.GetRawUtf8Value(messages[i]).Length + 1;
            if (bytes <= limit && count - omitted.Count <= ContextContract.MaximumMessages)
                break;
        }
        if (bytes > limit || count - omitted.Count > ContextContract.MaximumMessages)
            return combined;
        JsonElement reduced = JsonSerializer.SerializeToElement(
            new { messages = messages.Where((_, i) => !omitted.Contains(i)) });
        c.GetRequiredService<ICommandBus>().RecordCompaction(
            c.ExecutionRunId(),
            omitted.Count,
            before,
            bytes);
        ContextOrigins.Retain(c, reduced);
        return ContextMessages.WithSkills(combined, reduced);
    }

    // A provider can reuse a call ID in a later response. Context identities must
    // be unique throughout the transcript. The response itself was validated first.
    internal static JsonElement Correlate(
        ActivityExecutionContext c,
        WorkflowRow row,
        IReadOnlyList<ChatMessage> response)
    {
        JsonElement reply = ContextMessages.Write(response);
        if (row.Kind != "Custom Agent"
            || c.GetService<IBrainGuidance>() is not { } guidance
            || guidance.InstructionsFor(c.ExecutionRunId()) == null)
            return reply;
        int calls = response.Sum(m => m.Contents.OfType<FunctionCallContent>().Count());
        if (calls == 0)
            return reply;
        guidance.RequireToolCapacity(c.ExecutionRunId(), calls);
        JsonElement prior = WorkflowValues.WorkingContext(c, row.Id);
        HashSet<string> used = ContextOrigins.CallIds(prior);
        bool changed = false;
        foreach (ChatMessage message in response)
            for (int i = 0;
i < message.Contents.Count;
i++)
            {
                if (message.Contents[i] is not FunctionCallContent call || used.Add(call.CallId))
                    continue;
                changed = true;
                int next = used.Count;
                string key;
                do
                    key = "orux_" + next++;
                while (!used.Add(key));
                message.Contents[i] = new FunctionCallContent(key, call.Name, call.Arguments);
            }
        return changed ? ContextMessages.Write(response) : reply;
    }

    internal static async Task<JsonElement> Initial(
        ActivityExecutionContext c,
        WorkflowRow row,
        string input)
    {
        JsonElement value = JsonSerializer.Deserialize<JsonElement>(input);
        if (ModelTools.Shell(c, row) == null || !c.GetServices<IEnvironmentFiles>().Any())
            return value;
        Dictionary<string, string> files = await LoadText.ReadFiles(c, null);
        if (files.Count == 0)
            return value;
        List<ChatMessage> messages = ContextMessages.Read(value).ToList();
        if (files.Remove("AGENTS.md", out string? guidance))
            messages.Insert(0, new(ChatRole.System, guidance));
        SkillDefinition[] skills = SkillLoading.FromContext(value)
            .Concat(files.Values.Select(LoadSkill.Parse)).DistinctBy(s => s.Name).ToArray();
        JsonElement source = JsonSerializer.SerializeToElement(new { skills }, WorkflowDesign.Json);
        return ContextMessages.WithSkills(source, ContextMessages.Write(messages));
    }
}
