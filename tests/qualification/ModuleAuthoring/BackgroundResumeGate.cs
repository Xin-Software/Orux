using Elsa.Features.Services;
using Elsa.Mediator.Contracts;
using Elsa.Workflows.Runtime.Notifications;
using Orux.Core;
using Orux.Workflows;

namespace Qualification;

// Qualification-only barrier: hold a resumed native completion before its state commit,
// while the test submits an independent human response for the same workflow instance.
internal sealed class BackgroundResumeGate : IOruxModule
{
    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    )
    {
        services.AddSingleton(new GatePath(stateDirectory));
        services.AddNotificationHandler<PauseCompletion>();
    }
    public void RegisterActivities(IModule module) { }
    private sealed record GatePath(string Directory);
    private sealed class PauseCompletion(
        GatePath path
    ) : INotificationHandler<BackgroundActivityExecutionCompleted>
    {
        public async Task HandleAsync(
            BackgroundActivityExecutionCompleted notification,
            CancellationToken cancellationToken
        )
        {
            string ready = Path.Combine(path.Directory, "background-ready");
            string release = Path.Combine(path.Directory, "background-release");
            await File.WriteAllTextAsync(
                ready,
                notification.ActivityExecutionContext.WorkflowExecutionContext.Id,
                cancellationToken
            );
            using CancellationTokenSource timeout =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            while (!File.Exists(release)) await Task.Delay(10, timeout.Token);
        }
    }
}
