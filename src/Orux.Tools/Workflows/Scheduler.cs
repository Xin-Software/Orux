using System.Reflection;
using System.Text.Json;
using Orux.Core;

namespace Orux.Workflows;

internal enum WorkflowSubStatus { Executing, Suspended, Finished, Faulted, Cancelled }

internal sealed class WorkflowState(string definitionVersionId)
{
    public string DefinitionVersionId { get; } = definitionVersionId;
    public long Revision { get; set; }
    public WorkflowSubStatus SubStatus { get; set; }
    public Dictionary<string, object> Output { get; init; } = [];
    public Dictionary<string, MemoryBlock> Slots { get; init; } = [];
    public Dictionary<string, JsonElement> Properties { get; init; } = [];
    public Dictionary<string, JsonElement> Shared { get; init; } = [];
    public List<Bookmark> Bookmarks { get; init; } = [];
    public List<Visit> Visits { get; set; } = [];
    public Dictionary<string, HashSet<string>> Arrivals { get; init; } = [];

    // Recovery needs the pinned outcome. Only a live execution can read working memory.
    internal WorkflowState Checkpoint()
    {
        if (SubStatus is WorkflowSubStatus.Executing or WorkflowSubStatus.Suspended)
            return this;
        return new WorkflowState(DefinitionVersionId)
        {
            Revision = Revision,
            SubStatus = SubStatus,
            Output = Output,
            Properties = Properties
                .Where(pair => pair.Key.StartsWith("Orux:Race:", StringComparison.Ordinal))
                .ToDictionary()
        };
    }
}

internal sealed class WorkflowExecutionContext
{
    private readonly Dictionary<string, WorkflowRow> rows;
    private readonly ControlFlow plan;
    private readonly Queue<ActivityExecutionContext> ready = new();
    internal List<string> Pending { get; } = [];
    internal WorkflowState State { get; }
    internal string Id { get; }
    internal string Prompt { get; }
    internal IServiceProvider Services { get; }
    internal CancellationToken Token { get; }
    internal ActivityExecutionContext Root { get; }
    internal Dictionary<object, object> TransientProperties { get; } = [];
    internal Dictionary<string, JsonElement> Properties => State.Properties;
    internal Dictionary<string, object> Output => State.Output;
    internal List<Bookmark> Bookmarks => State.Bookmarks;
    internal List<ActivityExecutionContext> ActivityExecutionContexts { get; } = [];
    internal bool HasAny => ready.Count > 0;

    internal WorkflowExecutionContext(
        Run run,
        WorkflowState state,
        WorkflowDesign graph,
        string prompt,
        IServiceProvider services,
        CancellationToken token
    )
    {
        State = state;
        Id = run.RunId;
        Prompt = prompt;
        Services = services;
        Token = token;
        rows = graph.Rows.ToDictionary(r => r.Id);
        plan = ControlFlow.For(graph);
        Root = new(
            this,
            new WorkflowBlock(),
            rows[graph.Start],
            new Visit("root", graph.Start, null, null, state.Shared)
        );
        if (state.Revision == 0)
        {
            WorkflowValues.Initialize(Root, graph);
            Enqueue(graph.Start, null);
            return;
        }
        WorkflowValues.ValidateRestored(Root, graph);
        WorkflowValues.ValidateContinuations(Root, graph);
        foreach (Visit visit in state.Visits)
        {
            WorkflowRow row = rows[visit.Row];
            ActivityExecutionContext? parent = visit.Parent == null
                ? null : ActivityExecutionContexts.Single(c => c.Id == visit.Parent);
            Activity activity = parent?.Activity switch
            {
                null => Activity.Bind(services, row),
                LoopBlock => new LoopIterationBlock { Id = row.Id + "__iteration" },
                _ => new AsyncOperationBlock { Id = row.Id + "__operation" }
            };
            ActivityExecutionContexts.Add(new(this, activity, row, visit, parent));
        }
    }

    internal void SetProperty<T>(string key, T value) =>
        Properties[key] = JsonSerializer.SerializeToElement(value);

    internal T? GetProperty<T>(string key) =>
        Properties.TryGetValue(key, out JsonElement value) ? value.Deserialize<T>() : default;

    private void Enqueue(string id, string? source)
    {
        WorkflowRow row = rows[id];
        var visit = new Visit(Guid.NewGuid().ToString("N"), id, source, null, []);
        var next = new ActivityExecutionContext(this, Activity.Bind(Services, row), row, visit);
        ActivityExecutionContexts.Add(next);
        ready.Enqueue(next);
    }

    internal void Route(ActivityExecutionContext context, string[] outcomes)
    {
        foreach (WorkflowRoute route in plan.Routes(context.Row).Where(
            r => outcomes.Contains(r.Id)
        ))
        {
            if (route.To is null or ControlFlow.Exit)
                continue;
            if (rows[route.To].Kind == "Join")
            {
                if (!State.Arrivals.TryGetValue(route.To, out HashSet<string>? arrived))
                    State.Arrivals.Add(route.To, arrived = []);
                if (!arrived.Add(context.Row.Id) || !arrived.SetEquals(plan.Predecessors[route.To]))
                    continue;
                State.Arrivals.Remove(route.To);
            }
            Enqueue(route.To, context.Row.Id);
        }
    }

    internal ValueTask Schedule(
        ActivityExecutionContext owner,
        Activity child,
        Func<ActivityCompletedContext, ValueTask> completed
    )
    {
        child.Id = owner.Row.Id + (child is LoopIterationBlock ? "__iteration" : "__operation");
        var visit = new Visit(Guid.NewGuid().ToString("N"), owner.Row.Id, null, owner.Id, []);
        var next = new ActivityExecutionContext(this, child, owner.Row, visit, owner);
        ActivityExecutionContexts.Add(next);
        if (child is LoopIterationBlock)
            ready.Enqueue(next);
        else
        {
            next.CreateBookmark(new CreateBookmarkArgs { BookmarkName = "BackgroundActivity" });
            Pending.Add(next.Id);
            Continuations.Phase(next, owner, "dispatch");
        }
        return ValueTask.CompletedTask;
    }

    private async ValueTask Resume(Bookmark wait)
    {
        ActivityExecutionContext context = ActivityExecutionContexts.Single(
            c => c.Id == wait.ActivityInstanceId && c.Activity.Id == wait.ActivityId
        );
        Bookmarks.Remove(wait);
        if (context.Activity is AsyncOperationBlock)
        {
            await Continuations.Deliver(context);
            return;
        }
        await ActivityEvidence.Invoke(
            context,
            Continuations.Callback(context.Activity, wait.Callback)
        );
        if (context.ParentActivityExecutionContext is { Activity: LoopBlock loop } owner)
        {
            if (owner.GetProperty<bool>("loopContinue"))
                await Schedule(owner, new LoopIterationBlock(), loop.Completed);
            else
                await loop.Completed(new(owner, context));
        }
    }

    internal async Task Execute(Bookmark? wait)
    {
        if (wait != null)
            await Resume(wait);
        while (HasAny)
        {
            Token.ThrowIfCancellationRequested();
            if (ready.TryDequeue(out ActivityExecutionContext? context))
            {
                if (context.Status == ActivityStatus.Running)
                    await ActivityEvidence.Invoke(context, context.Activity.StartAsync);
            }
        }
        State.Visits = ActivityExecutionContexts
            .Where(c => c.Status == ActivityStatus.Running)
            .Select(c => c.Visit)
            .ToList();
        if (Bookmarks.Count > 0)
            State.SubStatus = WorkflowSubStatus.Suspended;
        else if (State.Visits.Count == 0 && Output.Count > 0 && State.Arrivals.Count == 0)
            State.SubStatus = WorkflowSubStatus.Finished;
        else
            State.SubStatus = WorkflowSubStatus.Faulted;
    }
}

file static class Continuations
{
    internal static void Phase(
        ActivityExecutionContext child,
        ActivityExecutionContext owner,
        string phase
    ) =>
        child.GetRequiredService<IExecutionRecords>().RecordActivity(
            child.ExecutionRunId(),
            child.Activity.Id,
            child.Id,
            "activity.completed",
            null,
            owner.Id,
            owner.Activity.Id,
            phase,
            false
        );

    internal static async ValueTask Deliver(ActivityExecutionContext child)
    {
        ActivityExecutionContext owner = child.ParentActivityExecutionContext!;
        string body = child.GetRequiredService<ICheckpoints>().Receipt(
            child.ExecutionRunId(),
            child.Id
        )
            ?? throw new InvalidDataException("Missing operation receipt.");
        OperationReceipt receipt = JsonSerializer.Deserialize<OperationReceipt>(body)!;
        if (receipt.Result == null)
            throw new InvalidOperationException("Background activity faulted.");
        foreach (KeyValuePair<string, JsonElement> entry in receipt.Properties)
            owner.Visit.Properties.TryAdd(entry.Key, entry.Value);
        child.SetProperty("operationResult", receipt.Result);
        child.Status = ActivityStatus.Completed;
        Phase(child, owner, "delivery");
        await ActivityEvidence.Invoke(
            owner,
            context => ((WorkflowBlock)context.Activity).OperationCompleted(new(context, child))
        );
    }

    internal static ExecuteActivityDelegate Callback(Activity activity, string name)
    {
        for (Type? type = activity.GetType(); type != null; type = type.BaseType)
        {
            MethodInfo? method = type.GetMethod(
                name,
                BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic
                    | BindingFlags.Public | BindingFlags.DeclaredOnly,
                [typeof(ActivityExecutionContext)]
            );
            if (method?.ReturnType == typeof(ValueTask))
                return method.IsStatic ? method.CreateDelegate<ExecuteActivityDelegate>()
                    : method.CreateDelegate<ExecuteActivityDelegate>(activity);
        }
        throw new InvalidDataException("Unknown activity continuation.");
    }
}
