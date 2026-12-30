using Orux.Domain;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks domain decisions without constructing a database or a message bus.</summary>
public sealed class BehaviorPolicyTests
{
    /// <summary>Partial checkpoints cannot skip pending turns.</summary>
    [Fact]
    public void CheckpointsRespectPendingTurns()
    {
        string[] pending = ["one", "two"];
        Assert.True(ConversationFocus.AcceptsCheckpoint("reduced", pending, ["one"]));
        Assert.False(ConversationFocus.AcceptsCheckpoint("reduced", pending, []));
        Assert.False(ConversationFocus.AcceptsCheckpoint("reduced", pending, ["two"]));
        Assert.False(ConversationFocus.AcceptsCheckpoint("condensed", pending, ["one"]));
        Assert.True(ConversationFocus.AcceptsCheckpoint("condensed", pending, pending));
        Assert.True(ConversationFocus.AcceptsCheckpoint("retired", [], []));
        string[] turns = Enumerable.Range(0, 33).Select(i => i.ToString()).ToArray();
        Assert.True(ConversationFocus.AcceptsCheckpoint("reduced", turns, turns[..32]));
        Assert.False(ConversationFocus.AcceptsCheckpoint("reduced", turns, turns));
    }

    /// <summary>Active subjects retain a navigation cue even under pressure.</summary>
    [Fact]
    public void ActiveFocusCannotRetireAutomatically()
    {
        Assert.Equal("reduced", ConversationFocus.Reduce("detailed", false));
        Assert.Equal("condensed", ConversationFocus.Reduce("reduced", false));
        Assert.Null(ConversationFocus.Reduce("condensed", false));
        Assert.Equal("retired", ConversationFocus.Reduce("condensed", true));
        Assert.Null(ConversationFocus.Reduce("retired", true));
        Assert.True(ConversationFocus.ValidRepresentation("retired", ""));
        Assert.False(ConversationFocus.ValidRepresentation("reduced", " "));
        Assert.False(ConversationFocus.ValidRepresentation("condensed", "bad\0cue"));
        Assert.True(ConversationFocus.ValidRepresentation("condensed", new string('x', 4096)));
        Assert.False(ConversationFocus.ValidRepresentation("condensed", new string('x', 4097)));
    }

    /// <summary>Distinguishes an unbounded request from a caller who forbids reductions.</summary>
    [Fact]
    public void ReservationsRespectCumulativeLimits()
    {
        Assert.Null(UsageAttempt.OutputCeiling(10, null, 6, 20, 4, 12, false));
        Assert.Equal(3, UsageAttempt.OutputCeiling(10, 23, 6, 20, 4, null, false));
        Assert.Equal(3, UsageAttempt.OutputCeiling(10, 23, 6, 20, 4, 4, true));
        Assert.Equal("output_budget_limit", Assert.Throws<InvalidOperationException>(
            () => UsageAttempt.OutputCeiling(10, 23, 6, 20, 4, 4, false)).Message);
        Assert.Equal("output_budget_limit", Assert.Throws<InvalidOperationException>(
            () => UsageAttempt.OutputCeiling(10, 20, 6, 20, 4, 1, true)).Message);
        Assert.Equal("input_budget_limit", Assert.Throws<InvalidOperationException>(
            () => UsageAttempt.OutputCeiling(10, 20, 6, 20, 5, 1, true)).Message);
    }

    /// <summary>Rejects unknown link kinds and removal of a missing link.</summary>
    [Fact]
    public void RelationshipChangesRequireSupportedKinds()
    {
        var link = new ExchangeLink(2, 1, "none", 0);
        Assert.False(link.CanChangeTo("none"));
        Assert.False(link.CanChangeTo("unknown"));
        Assert.True(link.CanChangeTo("supersedes"));
        Assert.True((link with { Kind = "supports" }).CanChangeTo("none"));
    }
}
