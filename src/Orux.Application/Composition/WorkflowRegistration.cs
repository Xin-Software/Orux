using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class WorkflowRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<PublicationJournal>();
        services.AddSingleton<ChildAdmission>();
        services.AddSingleton<InvocationSettlement>();
        services.AddSingleton<TaskSessionReader>();
        services.AddSingleton<WorkflowCalls>();
        services.Share<IWorkflowInvocations, WorkflowCalls>();
        services.AddSingleton<WorkflowSubscriptions>();
        services.AddSingleton<WorkflowValidation>();
    }
}
