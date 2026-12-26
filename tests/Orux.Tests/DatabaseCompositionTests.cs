using Orux.Core;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies programmatic composition and runtime capability discovery.</summary>
public sealed class DatabaseCompositionTests
{
    /// <summary>Preserves optional contracts used by the scheduler, shell and model.</summary>
    [Fact]
    public void OptionalCapabilitiesFollowTheirRuntimeContracts()
    {
        using var database = new SqliteDatabase(":memory:");
        Assert.IsAssignableFrom<IDiscoveryDispatch>(database.Dispatch);
        Assert.IsAssignableFrom<ICommandRequests>(database.ToolOperations);
        Assert.IsAssignableFrom<ICommandCredentials>(database.ToolOperations);
        Assert.IsAssignableFrom<IBrainGuidance>(database.ToolOperations);
        Assert.IsNotAssignableFrom<IRunAdmission>(database);
        Assert.IsNotAssignableFrom<IToolOperations>(database);
    }

    /// <summary>Observes a single committed admission through separate contracts.</summary>
    [Fact]
    public void AdmissionAndDispatchShareOneLedger()
    {
        using var database = new SqliteDatabase(":memory:");
        var input = new Submission("echo", "orux-echo-v1", "hello", "key", null, "fingerprint");
        Run run = database.Admission.Admit("owner", input);
        Assert.Equal(run.RunId, database.Admission.Admit("owner", input).RunId);
        (Run Run, string Prompt)? claim = database.Dispatch.Next();
        Assert.NotNull(claim);
        Assert.Equal(run.RunId, claim.Value.Run.RunId);
        Assert.Equal("running", database.Admission.Get("owner", run.RunId).State);
        database.Dispatch.Release(run.RunId);
    }
}
