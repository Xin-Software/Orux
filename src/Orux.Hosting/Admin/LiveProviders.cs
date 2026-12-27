using Orux.Application;
using Orux.Application.Administration;
using System.Text.Json;
using Orux.Core;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed class LiveProviders(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    Action<IConfiguration> reload) : IProviderLifecycle
{
    private readonly Lock sync = new();
    private (DateTime Config, DateTime Auth)? loaded;

    internal static void Configure(
        WebApplication app,
        Catalog catalog,
        IReadOnlyList<IOruxModule> modules)
    {
        if (app.Services.GetService<Action<IConfiguration>>() is not { } update)
            return;
        var providers = new LiveProviders(new InstallPaths(), modules, update);
        catalog.Access.Providers = providers;
        app.Use(
            async (context, next) =>
            {
                if (context.Request.Path.StartsWithSegments("/v1"))
                    providers.Refresh();
                await next();
            });
    }

    internal static FileStream PublicationLock(InstallPaths paths) =>
        PrivateFiles.Lock(Path.Combine(paths.Data, ".providers.lock"));

    public IDisposable BeginPublication()
    {
        FileStream held = PublicationLock(paths);
        try
        {
            Refresh();
            return held;
        }
        catch
        {
            held.Dispose();
            throw;
        }
    }

    public void Refresh()
    {
        lock (sync)
        {
            (DateTime, DateTime) stamp = (
                File.GetLastWriteTimeUtc(paths.Config),
                File.GetLastWriteTimeUtc(Path.Combine(paths.ConfigDir, "auth.json")));
            if (loaded == stamp)
                return;
            try
            {
                Dictionary<string, string?> values =
                    ServerConfiguration.Load(paths, modules, paths.Store);
                reload(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
                loaded = stamp;
            }
            catch (Exception e) when (e is IOException or InvalidDataException
                or UnauthorizedAccessException or JsonException)
            {
                throw new ApiError(503, "provider_configuration_unavailable");
            }
        }
    }
}

internal static class ProviderRemoval
{
    internal static void Remove(InstallPaths paths, string name, bool confirmed, Action save)
    {
        using FileStream publication = LiveProviders.PublicationLock(paths);
        string ledger = Path.Combine(paths.Data, "orux.db");
        bool existing = File.Exists(ledger);
        using FileStream? offline = existing ? null : HostStorage.Lock(paths.Data);
        if (!existing && File.Exists(ledger))
            throw new InvalidDataException("Server state changed. Retry removal.");
        using ServiceProvider services = AdministrationScope.Open(existing ? ledger : null, save);
        _ = services.GetRequiredService<ICommandBus>()
            .Send<RemoveProvider, bool>(new(name, confirmed)).Require();
    }
}
