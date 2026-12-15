using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Persistence.Sqlite;
using Orux.Workflows;

namespace Orux.Hosting;

internal sealed class LiveProviders(
    InstallPaths paths,
    IReadOnlyList<IOruxModule> modules,
    Action<IConfiguration> reload
) : IProviderLifecycle
{
    private readonly Lock sync = new();
    private (DateTime Config, DateTime Auth)? loaded;

    internal static void Configure(
        WebApplication app,
        Catalog catalog,
        IReadOnlyList<IOruxModule> modules
    )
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
            }
        );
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
                File.GetLastWriteTimeUtc(Path.Combine(paths.ConfigDir, "auth.json"))
            );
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

internal sealed class ProviderConflict(int exitCode, string message) : Exception(message)
{
    internal int ExitCode => exitCode;
}

internal static class ProviderRemoval
{
    internal static void Remove(InstallPaths paths, string name, bool confirmed, Action save)
    {
        using FileStream publication = LiveProviders.PublicationLock(paths);
        string ledger = Path.Combine(paths.Data, "orux.db");
        if (!File.Exists(ledger))
        {
            using FileStream offline = HostStorage.Lock(paths.Data);
            if (File.Exists(ledger))
                throw new InvalidDataException("Server state changed. Retry removal.");
            save();
            return;
        }

        using var db = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = ledger,
                Mode = SqliteOpenMode.ReadWrite,
                Pooling = false,
            }.ToString()
        );
        db.Open();
        RunStore.CheckSchema(db, Protocol.Owner);
        var writer = new SqliteWriteContext(db);
        // Admission takes the same SQLite write reservation before reading the configuration.
        writer.Write(
            () =>
            {
                CheckRuns(writer, name);
                CheckPublished(writer, name, confirmed);
                save();
                return 0;
            }
        );
    }

    private static void CheckRuns(SqliteWriteContext writer, string name)
    {
        bool snapshots = writer.Scalar(
            "SELECT 1 FROM sqlite_master WHERE type='table' AND name='provider_snapshots'"
        ) != null;
        string filter = snapshots
            ? " AND (NOT EXISTS (SELECT 1 FROM provider_snapshots WHERE run=runs.id) "
                + "OR EXISTS (SELECT 1 FROM snapshot_providers WHERE run=runs.id AND provider=$0))"
            : "";
        if (writer.Scalar(
            "SELECT 1 FROM runs WHERE " + RunStore.Unfinished + filter + " LIMIT 1",
            snapshots ? [name] : []
        ) != null)
            throw new ProviderConflict(3, "An unfinished run protects this provider.");
    }

    private static void CheckPublished(SqliteWriteContext writer, string name, bool confirmed)
    {
        bool dynamicSelection = false;
        foreach (string body in writer.Rows(
            "SELECT body FROM workflow_files JOIN workflow_revisions USING(id,version)",
            reader => reader.GetString(0)
        ))
        {
            using var document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement.GetProperty("root");
            foreach (JsonElement activity in root.GetProperty("activities").EnumerateArray())
            {
                JsonElement expression = activity.GetProperty("settings").GetProperty("expression");
                WorkflowRow row = JsonSerializer.Deserialize<WorkflowRow>(
                    expression.GetProperty("value").GetString()!,
                    WorkflowDesign.Json
                )!;
                ValueBinding? binding = row.InferenceSettings?.GetValueOrDefault("provider");
                if (binding is { Kind: not "literal" })
                {
                    dynamicSelection = true;
                    continue;
                }
                string? provider = binding?.Value.GetString() ?? row.Provider;
                if (provider == name)
                    throw new ProviderConflict(2, "A published workflow uses this provider.");
                dynamicSelection |= provider?.Contains("{{", StringComparison.Ordinal) == true;
            }
        }
        if (dynamicSelection && !confirmed)
            throw new ProviderConflict(
                4,
                "A published workflow selects its provider dynamically. "
                    + "It may fail after removal. Add --allow-dynamic to confirm."
            );
    }
}
