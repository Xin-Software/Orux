using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

/// <summary>Registers the workflow runtime and its background workers.</summary>
public static class WorkflowServices
{
    /// <summary>Sets the maximum concurrent executions.</summary>
    public static void AddWorkflowConcurrency(this IServiceCollection services, int slots) =>
        services.AddSingleton(new ExecutionConcurrency(slots));

    /// <summary>Configures the pinned workflow library.</summary>
    public static void AddWorkflowLibrary(
        this IServiceCollection services,
        string path,
        int capacity)
    {
        services.AddSingleton(new WorkflowDirectory(path, capacity));
        services.AddSingleton<WorkflowLibrary>();
    }

    /// <summary>Registers dispatch and publication in startup order.</summary>
    public static void AddWorkflowExecution(this IServiceCollection services)
    {
        services.AddSingleton<OperationTokens>();
        services.AddSingleton<Execution>();
        services.AddHostedService(sp => sp.GetRequiredService<Execution>());
        services.AddHostedService(sp => sp.GetRequiredService<WorkflowLibrary>());
    }
}
