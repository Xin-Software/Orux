using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

/// <summary>Collects the authorable activity registrations during startup.</summary>
public sealed class ActivityRegistry(IServiceCollection services)
{
    /// <summary>Gets the service collection for module dependencies.</summary>
    public IServiceCollection Services => services;
}

/// <summary>Assigns a stable namespace to a module activity.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ActivityNamespaceAttribute(string name) : Attribute
{
    internal static string Name(Type type) =>
        (type.GetCustomAttribute<ActivityNamespaceAttribute>()?.Prefix ?? "Orux") + "." + type.Name;

    private string Prefix => name;
}

/// <summary>Declares the outcomes of an activity.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class FlowNodeAttribute(params string[] outcomes) : Attribute
{
    internal string[] Outcomes => outcomes;
}

/// <summary>Declares an activity configuration field.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class InputAttribute : Attribute
{
    /// <summary>Gets or sets the default for an omitted field.</summary>
    public object? DefaultValue { get; set; }

    /// <summary>Gets or sets whether the field requires protected storage.</summary>
    public bool IsSensitive { get; set; }
}

/// <summary>Reads a bound configuration value.</summary>
public sealed class Input<T>(T value)
{
    /// <summary>Returns the configured value for this activity instance.</summary>
    public T Get(ActivityExecutionContext context) => value;
}

/// <summary>Executes one visit of a pinned workflow row.</summary>
public abstract class Activity
{
    /// <summary>Gets the row identifier.</summary>
    public string Id { get; internal set; } = "";

    /// <summary>Runs the activity until it completes or suspends.</summary>
    protected abstract ValueTask ExecuteAsync(ActivityExecutionContext context);

    internal ValueTask StartAsync(ActivityExecutionContext context) => ExecuteAsync(context);

    internal static Activity Bind(IServiceProvider services, WorkflowRow row)
    {
        BlockDescriptor descriptor = services.GetRequiredService<Catalog>().Activities[row.Kind];
        Type type = services.GetServices<AuthorableActivity>()
            .Single(a => ActivityNamespaceAttribute.Name(a.Type) == descriptor.NativeType).Type;
        var activity = (Activity)ActivatorUtilities.CreateInstance(services, type);
        activity.Id = row.Id;
        foreach (ActivityField field in descriptor.Configuration ?? [])
        {
            PropertyInfo? property = type.GetProperty(
                field.Name,
                BindingFlags.IgnoreCase | BindingFlags.Instance | BindingFlags.Public);
            if (property?.IsDefined(typeof(InputAttribute)) != true || !field.Included(row))
                continue;
            JsonElement value = row.Configuration?.GetValueOrDefault(field.Name, field.Default)
                ?? field.Default;
            object? input = value.Deserialize(property.PropertyType.GenericTypeArguments.Single());
            property.SetValue(activity, Activator.CreateInstance(property.PropertyType, input));
        }
        return activity;
    }
}

/// <summary>Resumes a suspended activity.</summary>
public delegate ValueTask ExecuteActivityDelegate(ActivityExecutionContext context);

/// <summary>Describes the durable wait that an activity requests.</summary>
public sealed record CreateBookmarkArgs
{
    /// <summary>Gets the correlation key of this wait.</summary>
    public string? BookmarkId { get; init; }
    /// <summary>Gets the type of signal.</summary>
    public string? BookmarkName { get; init; }
    /// <summary>Gets the signal payload.</summary>
    public object? Stimulus { get; init; }
    /// <summary>Gets the callback on the registered activity.</summary>
    public ExecuteActivityDelegate? Callback { get; init; }
}

internal sealed record Bookmark(
    string Id,
    string Name,
    string ActivityId,
    string ActivityInstanceId,
    string Callback,
    object? Payload);

internal sealed record ActivityCompletedContext(
    ActivityExecutionContext TargetContext,
    ActivityExecutionContext ChildContext);

internal enum ActivityStatus { Running, Pending, Completed, Cancelled, Faulted }

internal sealed class MemoryBlock
{
    public OperationalValue<JsonElement>? Value { get; set; }
}

internal sealed record Visit(
    string Id,
    string Row,
    string? Source,
    string? Parent,
    Dictionary<string, JsonElement> Properties);

/// <summary>Provides one activity visit with services and durable local state.</summary>
public sealed class ActivityExecutionContext
{
    internal ActivityExecutionContext(
        WorkflowExecutionContext workflow,
        Activity activity,
        WorkflowRow row,
        Visit visit,
        ActivityExecutionContext? parent = null)
    {
        WorkflowExecutionContext = workflow;
        Activity = activity;
        Row = row;
        Visit = visit;
        ParentActivityExecutionContext = parent;
        parent?.Children.Add(this);
    }

    internal Visit Visit { get; }
    internal WorkflowRow Row { get; }
    internal ActivityStatus Status { get; set; } = ActivityStatus.Running;
    internal List<ActivityExecutionContext> Children { get; } = [];
    internal Dictionary<string, MemoryBlock> Slots => WorkflowExecutionContext.State.Slots;
    internal string? SchedulingActivityId => Visit.Source;
    internal ActivityExecutionContext? ParentActivityExecutionContext { get; }
    internal WorkflowExecutionContext WorkflowExecutionContext { get; }

    /// <summary>Gets the registered activity.</summary>
    public Activity Activity { get; }
    /// <summary>Gets the persistent occurrence identifier.</summary>
    public string Id => Visit.Id;
    /// <summary>Gets the token for this dispatch.</summary>
    public CancellationToken CancellationToken => WorkflowExecutionContext.Token;
    /// <summary>Resolves a service for this dispatch.</summary>
    public T? GetService<T>() where T : class =>
        WorkflowExecutionContext.Services.GetService<T>();

    /// <summary>Resolves a required activity service.</summary>
    public T GetRequiredService<T>() where T : notnull =>
        WorkflowExecutionContext.Services.GetRequiredService<T>();
    /// <summary>Gets the registrations for a service.</summary>
    public IEnumerable<T> GetServices<T>() => WorkflowExecutionContext.Services.GetServices<T>();
    /// <summary>Reads a durable activity property.</summary>
    public T? GetProperty<T>(string key) =>
        Visit.Properties.TryGetValue(key, out JsonElement value) ? value.Deserialize<T>() : default;
    /// <summary>Updates a durable activity property.</summary>
    public void SetProperty<T>(string key, T value) =>
        Visit.Properties[key] = JsonSerializer.SerializeToElement(value);

    internal T? GetWorkflowInput<T>(string key) =>
        key == "prompt" ? (T)(object)WorkflowExecutionContext.Prompt : default;

    internal bool GetIsBackgroundExecution() => Activity is AsyncOperationBlock;

    /// <summary>Waits for an interaction response.</summary>
    public void CreateBookmark(ExecuteActivityDelegate callback) =>
        CreateBookmark(new CreateBookmarkArgs { Callback = callback });

    /// <summary>Registers a durable continuation for a signal.</summary>
    public void CreateBookmark(CreateBookmarkArgs args) =>
        WorkflowExecutionContext.Bookmarks.Add(
            new Bookmark(
                args.BookmarkId ?? Guid.NewGuid().ToString("N"),
                args.BookmarkName ?? "interaction",
                Activity.Id,
                Id,
                args.Callback?.Method.Name ?? "",
                args.Stimulus));

    internal void ClearBookmarks() =>
        WorkflowExecutionContext.Bookmarks.RemoveAll(b => b.ActivityInstanceId == Id);

    internal ValueTask CancelActivityAsync()
    {
        ClearBookmarks();
        Status = ActivityStatus.Cancelled;
        return ValueTask.CompletedTask;
    }

    internal ValueTask CompleteActivityAsync() => CompleteActivityWithOutcomesAsync();

    internal ValueTask CompleteActivityWithOutcomesAsync(params string[] outcomes)
    {
        Status = ActivityStatus.Completed;
        if (ParentActivityExecutionContext == null)
            WorkflowExecutionContext.Route(this, outcomes);
        return ValueTask.CompletedTask;
    }

    internal ValueTask ScheduleActivityAsync(
        Activity child,
        Func<ActivityCompletedContext, ValueTask> completed) =>
             WorkflowExecutionContext.Schedule(this, child, completed);
}
