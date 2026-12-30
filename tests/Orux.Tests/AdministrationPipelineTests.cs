using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Application.Administration;
using Orux.Hosting;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Exercises administrative dispatch without a running service.</summary>
public sealed class AdministrationPipelineTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();
    private string PathName => Path.Combine(directory.FullName, "orux.db");

    /// <inheritdoc />
    public void Dispose() => directory.Delete(true);

    /// <summary>Inspection cannot create a missing ledger.</summary>
    [Fact]
    public void InspectionRequiresAnExistingFile()
    {
        using ServiceProvider services = AdministrationScope.Open(PathName);
        IQueryBus queries = services.GetRequiredService<IQueryBus>();
        Assert.Throws<SqliteException>(() => queries.Get<ReadLedgerStatus, LedgerStatus>(new()));
        Assert.False(File.Exists(PathName));
    }

    /// <summary>Checks and provider removal observe the same active run.</summary>
    [Fact]
    public void ProviderRemovalWaitsForIdleWork()
    {
        var catalog = new Orux.Application.Resources.Catalog();
        catalog.AddResource(new("provider", "example", 1, "v1", ""));
        using ApplicationRuntime db = SqliteDatabase.Open(PathName, catalog: catalog);
        Orux.Contracts.Run run = db.Admit(
            Protocol.Owner,
            new("echo", "orux-echo-v1", "hi", "key", null, "fp"));
        using ServiceProvider reads = AdministrationScope.Open(PathName);
        IQueryBus queries = reads.GetRequiredService<IQueryBus>();
        Assert.True(queries.Get<CheckNativeState, bool>(new()).Require());
        Assert.True(queries.Get<VerifyDatabase, bool>(new(Protocol.Owner)).Require());
        Assert.Equal(1, queries.Get<ReadLedgerStatus, LedgerStatus>(new()).Require().Active);
        Assert.Throws<InvalidDataException>(() => queries.Get<RequireIdleLedger, bool>(new()));
        int saves = 0;
        using ServiceProvider edits = AdministrationScope.Open(PathName, () => saves++);
        ICommandBus commands = edits.GetRequiredService<ICommandBus>();
        var request = new RemoveProvider("example", false);
        ProviderConflict conflict = Assert.Throws<ProviderConflict>(
            () => commands.Send<RemoveProvider, bool>(request));
        Assert.Equal(3, conflict.ExitCode);
        Assert.Equal(0, saves);
        db.Admission.Cancel(Protocol.Owner, run.RunId);
        Assert.True(queries.Get<RequireIdleLedger, bool>(new()).Require());
        Assert.True(commands.Send<RemoveProvider, bool>(request).Require());
        Assert.Equal(1, saves);
    }
}
