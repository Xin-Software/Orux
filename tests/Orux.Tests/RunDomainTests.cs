using Xunit;
using Aggregate = Orux.Domain.Runs.Run;
using RunCapacity = Orux.Domain.Runs.RunCapacity;
using RunInput = Orux.Domain.Runs.RunInput;

namespace Orux.Tests;

/// <summary>Exercises admission and cancellation without application or storage services.</summary>
public sealed class RunDomainTests
{
    private static readonly RunInput Input = new("echo", "v1", "hello", "k", "fp", null, "p");

    /// <summary>Checks the actual dependencies emitted by the compiler.</summary>
    [Fact]
    public void AssembliesStayIndependent()
    {
        Assert.All(typeof(Aggregate).Assembly.GetReferencedAssemblies(), reference =>
        {
            Assert.StartsWith("System.", reference.Name);
            Assert.NotEqual("System.Text.Json", reference.Name);
        });
        Assert.All(
            typeof(Run).Assembly.GetReferencedAssemblies(),
            reference => Assert.StartsWith("System.", reference.Name));
    }

    /// <summary>Admission assigns a new identity and pins the supplied revision.</summary>
    [Fact]
    public void AdmitCreatesQueuedRun()
    {
        Aggregate run = Aggregate.Admit("owner", Input, DateTimeOffset.UnixEpoch);
        Assert.Equal("queued", run.State);
        Assert.Equal(Input, run.Input);
        Assert.Equal(DateTimeOffset.UnixEpoch, run.Created);
        Assert.NotEqual(run.Id, Aggregate.Admit("owner", Input, run.Created).Id);
        Assert.Throws<ArgumentException>(() => Aggregate.Admit("", Input, run.Created));
        Assert.Throws<ArgumentException>(() =>
            Aggregate.Admit("owner", Input with { Version = "" }, run.Created));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Aggregate.Restore(run.Id, "owner", Input, run.Created, "invalid"));
    }

    /// <summary>Only an eligible state change raises a cancellation event.</summary>
    [Theory]
    [InlineData("queued", "cancelled")]
    [InlineData("running", "cancelling")]
    [InlineData("resuming", "cancelling")]
    [InlineData("suspended", "cancelling")]
    [InlineData("cancelling", null)]
    [InlineData("cancelled", null)]
    [InlineData("completed", null)]
    [InlineData("uncertain", null)]
    [InlineData("interrupted", null)]
    [InlineData("failed", null)]
    public void CancelOnce(string initial, string? expected)
    {
        Aggregate run = Aggregate.Restore("id", "owner", Input, DateTimeOffset.UnixEpoch, initial);
        Orux.Domain.RunCancellation? change = run.Cancel();
        Assert.Equal(expected, change?.State);
        Assert.Equal(initial, run.OriginalState);
        Assert.Null(run.Cancel());
        Assert.Equal(expected ?? initial, run.State);
        string expired = initial == "queued" ? "failed" : expected ?? initial;
        Aggregate timer = Aggregate.Restore(
            "id",
            "owner",
            Input,
            DateTimeOffset.UnixEpoch,
            initial);
        Assert.Equal(expected != null, timer.Expire());
        Assert.Equal(expired, timer.State);
        Assert.False(timer.Expire());
    }

    /// <summary>Active capacity takes precedence if both limits are reached.</summary>
    [Theory]
    [InlineData(255, 9999, null)]
    [InlineData(256, 9999, "capacity")]
    [InlineData(255, 10000, "retained_run_capacity")]
    [InlineData(256, 10000, "capacity")]
    public void AdmissionLimits(int active, int retained, string? expected) =>
        Assert.Equal(expected, new RunCapacity(active, retained).Rejection);
}
