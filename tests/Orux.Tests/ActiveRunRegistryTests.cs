using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies active-run lease registration and disposal.</summary>
public sealed class ActiveRunRegistryTests
{
    /// <summary>Duplicate registration throws without disturbing the existing lease.</summary>
    [Fact]
    public void DuplicateRegistrationKeepsExistingLease()
    {
        var registry = new ActiveRunRegistry();
        ActiveRunRegistry.Lease original = registry.RegisterOperation(
            "run",
            "visit",
            CancellationToken.None
        );
        Assert.Throws<InvalidOperationException>(
            () => registry.RegisterOperation("run", "visit", CancellationToken.None)
        );
        registry.Signal("run");
        Assert.True(original.Token.IsCancellationRequested);
        original.Dispose();
    }

    /// <summary>Disposing a lease twice does not remove a later replacement lease.</summary>
    [Fact]
    public void RepeatedDisposeKeepsReplacementLease()
    {
        var registry = new ActiveRunRegistry();
        ActiveRunRegistry.Lease first = registry.RegisterOperation(
            "run",
            "visit",
            CancellationToken.None
        );
        first.Dispose();
        ActiveRunRegistry.Lease replacement = registry.RegisterOperation(
            "run",
            "visit",
            CancellationToken.None
        );
        first.Dispose();
        Assert.True(registry.HasOperation("run"));
        registry.Signal("run");
        Assert.True(replacement.Token.IsCancellationRequested);
        replacement.Dispose();
    }

    /// <summary>Disposing a cancelled operation lease twice settles cancellation once.</summary>
    [Fact]
    public void RepeatedDisposeSettlesCancellationOnce()
    {
        var registry = new ActiveRunRegistry();
        int settled = 0;
        registry.CancellationSettled += () => settled++;
        ActiveRunRegistry.Lease lease = registry.RegisterOperation(
            "run",
            "visit",
            CancellationToken.None
        );
        registry.Signal("run");
        lease.Dispose();
        lease.Dispose();
        Assert.Equal(1, settled);
    }
}
