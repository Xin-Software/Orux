using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application.Composition;

internal static class ToolsRegistration
{
    internal static void Register(IServiceCollection services)
    {
        services.AddSingleton<CommandCredentials>();
        services.AddSingleton<AllowanceWait>();
        services.AddSingleton<CommandGrants>();
        services.AddSingleton<LocalCallAdmission>();
        services.AddSingleton<ResourceGrants>();
        services.AddSingleton<ShellAccess>();
        services.AddSingleton<ShellRequests>();
        services.AddSingleton<ToolProposals>();
        services.AddSingleton<ToolOperations>();
    }
}
