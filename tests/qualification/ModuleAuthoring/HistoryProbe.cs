using System.Text.Json;
using Elsa.Mediator.Contracts;
using Elsa.Workflows.Runtime;
using Elsa.Workflows.Runtime.Filters;
using Elsa.Workflows.Runtime.Notifications;
using Elsa.Features.Services;
using Elsa.Workflows;
using Orux.Core;
using Orux.Workflows;
using Elsa.Workflows.Runtime.Entities;

namespace Qualification;

// Shadow evidence only; never removes production admission, accounting or receipts.
internal sealed class HistoryProbe : IOruxModule
{
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    )
    {
        services.AddSingleton(
            new HistorySamples(
            Path.Combine(
            stateDirectory,
            "history-notifications.jsonl"
        )
        )
        );
        services.AddSingleton<IActivityExecutionPipelineContributor, HistoryContributor>();
        services.AddNotificationHandler<HistoryCommitted, WorkflowStateCommitted>();
    }
    public void RegisterActivities(IModule module) { }
}
internal sealed class HistoryContributor(
    HistorySamples samples
) : IActivityExecutionPipelineContributor
{
    public int Order => int.MaxValue;
    public void Configure(IActivityExecutionPipelineBuilder pipeline) => pipeline.Insert(
        0,
        next => async context =>
        {
            if (context.Activity is WorkflowBlock)
            {
                ActivityExecutionRecord? persisted = await context
                    .GetRequiredService<IActivityExecutionStore>()
                    .FindAsync(new ActivityExecutionRecordFilter { Id = context.Id });
                samples.Record(
                    new
                    {
                        phase = "activation",
                        run = context.WorkflowExecutionContext.Id,
                        occurrence = context.Id,
                        persisted = persisted != null,
                        commitTransaction = context.GetRequiredService<IWorkflowCommitTransaction>()
                            .GetType().Name,
                        at = DateTimeOffset.UtcNow
                    }
                );
                context.JournalData["oruxProbe"] = "semantic-v1";
                context.JournalData["oruxOccurrence"] = context.Id;
                context.AddExecutionLogEntry(
                    "OruxProbe",
                    payload: new { occurrence = context.Id, semantic = "activation" }
                );
            }

            await next(context);
        }
    );
}
internal sealed record HistorySamples(string Path)
{
    private readonly object sync = new();

    public void Record(object item)
    {
        lock (sync)
            File.AppendAllText(Path, JsonSerializer.Serialize(item) + "\n");
    }
}

internal sealed class HistoryCommitted(
    HistorySamples samples
) : INotificationHandler<WorkflowStateCommitted>
{
    public Task HandleAsync(
        WorkflowStateCommitted notification,
        CancellationToken cancellationToken
    )
    {
        samples.Record(
            new
            {
                phase = "committed",
                run = notification.WorkflowExecutionContext.Id,
                at = DateTimeOffset.UtcNow
            }
        );
        return Task.CompletedTask;
    }
}
