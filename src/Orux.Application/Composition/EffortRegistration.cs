using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class EffortRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<ExecutionLimitPinning>();
        services.AddSingleton<ExperienceSources>();
        services.AddSingleton<ModelEvidenceCapture>();
        services.AddSingleton<OperatingAllowance>();
        services.AddSingleton<PromptHistory>();
        services.AddSingleton<RecallTracking>();
        services.AddSingleton<RequestWindow>();
        services.AddSingleton<TaskTracking>();
        services.AddSingleton<UsageAdmission>();
        services.AddSingleton<WeeklyAuthorization>();
        services.Share<IObjectiveQueue, BudgetPolicy>();
        services.AddSingleton(sp => new BudgetPolicy(
            sp.GetRequiredService<IBrainReader>(),
            sp.GetRequiredService<IExecutionChanges>(),
            sp.GetRequiredService<ICommandBus>(),
            sp.GetRequiredService<IQueryBus>(),
            sp.GetRequiredService<IUsageStore>(),
            sp.GetRequiredService<Catalog>(),
            sp.GetRequiredService<ExecutionLimits>(),
            sp.GetRequiredService<OperatingAllowance>(),
            sp.GetRequiredService<AccountingReader>()));
    }
}
