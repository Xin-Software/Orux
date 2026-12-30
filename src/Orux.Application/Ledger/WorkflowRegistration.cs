using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Ledger;

internal static class WorkflowRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<ChildAdmission>();
        services.AddSingleton<InvocationHistory>();
        services.AddSingleton<InvocationSettlement>();
        services.AddSingleton<TaskSessionReader>();
        services.AddSingleton<WorkflowCalls>();
        services.AddSingleton<WorkflowPolicy>();
        services.AddSingleton<WorkflowSubscriptions>();
        services.AddSingleton<WorkflowValidation>();
    }
}
