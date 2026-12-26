using Microsoft.Extensions.DependencyInjection;

namespace Orux.Application;

internal static class Registration
{
    internal static void AddApplication(this IServiceCollection services) =>
        services.AddMessaging(typeof(Registration).Assembly);
}
