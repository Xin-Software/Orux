using Orux.Domain;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks conversation transitions independently of clock and inference.</summary>
public sealed class ContextBoundaryTests
{
    private static readonly ContextMarker First = new(0, "release", "build", "open");

    /// <summary>Ordinary replies and missing hints preserve the current work.</summary>
    [Fact]
    public void Continue()
    {
        ContextMarker next = new(1799, null, null, null);
        Assert.Equal(new ContextBoundary(0, null), ContextBoundary.Latest([First, next]));
    }

    /// <summary>Closing a task retains its last exchange in the previous segment.</summary>
    [Theory]
    [InlineData("completed")]
    [InlineData("abandoned")]
    public void Close(string state)
    {
        ContextMarker last = First with { State = state };
        ContextBoundary cut = ContextBoundary.Latest([First, last, new(4, null, null, null)]);
        Assert.Equal(new ContextBoundary(2, state), cut);
    }

    /// <summary>Only recorded changes or a long pause interrupt a conversation.</summary>
    [Theory]
    [InlineData(1800, null, null, "pause")]
    [InlineData(12, "garden", null, "subject")]
    [InlineData(12, null, "test", "objective")]
    public void Transition(long time, string? focus, string? task, string reason)
    {
        ContextMarker next = new(time, focus, task, null);
        ContextMarker gap = new(0, null, null, null);
        Assert.Equal(new ContextBoundary(2, reason), ContextBoundary.Latest([First, gap, next]));
    }

    /// <summary>Recovery replays the same markers and keeps only the latest segment.</summary>
    [Fact]
    public void Recover()
    {
        ContextMarker[] events =
        [
            First,
            First with { State = "completed" },
            new(20, "garden", null, null),
            new(1900, null, null, null),
            new(1901, "release", null, null),
        ];
        Assert.Equal(new ContextBoundary(3, "pause"), ContextBoundary.Latest(events));
        Assert.Equal(ContextBoundary.Latest(events), ContextBoundary.Latest(events.ToArray()));
    }
}
