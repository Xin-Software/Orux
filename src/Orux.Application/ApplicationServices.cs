using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

/// <summary>Connects application handlers to one application runtime.</summary>
public static class ApplicationServices
{
    /// <summary>Registers the command and query buses for hosted or embedded use.</summary>
    public static IServiceCollection AddOruxApplication(this IServiceCollection services)
    {
        ApplicationRuntime.RegisterServices(services);
        return services;
    }
}
