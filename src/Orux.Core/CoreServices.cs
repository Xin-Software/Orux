using Microsoft.Extensions.DependencyInjection;

namespace Orux.Core;

/// <summary>Registers the shared catalog and execution leases for one host.</summary>
public static class CoreServices
{
    /// <summary>Shares the configured catalog and cancellation registry across modules.</summary>
    public static void AddOruxCore(this IServiceCollection services, Catalog catalog)
    {
        services.AddSingleton(catalog);
        services.AddSingleton<ActiveRunRegistry>();
    }

    /// <summary>Loads profiles after the modules have registered their resources.</summary>
    public static Skills AddProfiles(
        this IServiceCollection services,
        Catalog catalog,
        string? skillPath,
        string? profilePath)
    {
        var skills = new Skills(skillPath);
        catalog.RegisterResources(skills);
        services.AddSingleton(skills);
        services.AddSingleton(new Profiles(profilePath, skills, catalog));
        return skills;
    }
}
