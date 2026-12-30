using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies durable workflow invocation behavior.</summary>
public sealed class InvocationTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory();
    private readonly CallableWorkflow target = new(
        "copy",
        "echo",
        "orux-echo-v2",
        "Copy a string",
        new(
            "schema",
            Contract: System.Text.Json.JsonSerializer.SerializeToElement(
            new { type = "string" })),
        ["tool/service_name", "workflow/copy"],
        [new(
            "done",
            "Done",
            System.Text.Json.JsonSerializer.SerializeToElement(
            new { type = "string" }))]);
    private readonly ApplicationRuntime store;
    private readonly Run parent;

    /// <summary>Creates the catalog and run store used by the invocation tests.</summary>
    public InvocationTests()
    {
        var catalog = new Catalog();
        catalog.RegisterCallable(target);
        store = SqliteDatabase.Open(
            Path.Combine(directory.FullName, "orux.db"),
            new ExecutionLimits(Calls: 2, CumulativeInput: 65536),
            catalog: catalog);
        store.Admit("owner", new("echo", "orux-echo-v2", "root", "root", null, "root"));
        parent = store.Commands.Next()!.Value.Run;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        store.Dispose();
        directory.Delete(true);
    }

    /// <summary>Expiring a tree must tolerate cancellation earlier in the same batch.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExpireTree(bool parentFirst)
    {
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "mark",
            [new("direct", target.Binding, "\"input\"")]);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        string root = parent.RunId;
        string child = store.ListRuns("owner").Single(r => r.RunId != root).RunId;
        ExecutionLifecycle lifecycle = store.Services.GetRequiredService<ExecutionLifecycle>();
        ICommandTransaction writer = store.Services.GetRequiredService<ICommandTransaction>();
        writer.ExecuteCommand(
            () =>
            {
                lifecycle.Expire(parentFirst ? root : child);
                lifecycle.Expire(parentFirst ? child : root);
                lifecycle.Expire(child);
                return Xin.Libs.Results.Result<int>.Success(0);
            },
            default,
            false).Require();

        Assert.Equal("cancelling", store.GetRun("owner", root).State);
        Assert.Equal(parentFirst ? "cancelled" : "failed", store.GetRun("owner", child).State);
    }

    /// <summary>A child cannot acquire providers added after its parent was admitted.</summary>
    [Fact]
    public void ChildInheritsParentProviderSnapshot()
    {
        var catalog = new Catalog();
        CallableWorkflow childTarget = target with
        {
            Grants = ["provider/first", "provider/second"],
        };
        catalog.RegisterCallable(childTarget);
        catalog.AddResource(new("provider", "first", 1, "v1", ""));
        using ApplicationRuntime ledger = SqliteDatabase.Open(
            Path.Combine(directory.FullName, "providers.db"),
            catalog: catalog);
        ledger.Admit("owner", new("echo", "orux-echo-v2", "root", "root", null, "root"));
        Run root = ledger.Commands.Next()!.Value.Run;
        catalog.AddResource(new("provider", "second", 1, "v1", ""));

        ledger.Calls.BeginCalls(
            root.RunId,
            "visit",
            "bookmark",
            [new("child", childTarget.Binding, "\"child\"")]);
        ledger.Blocks.WaitQuestions(root, ["visit"]);
        Run child = ledger.Commands.Next()!.Value.Run;
        ledger.Tools.DemandResource(child.RunId, "provider", "first");
        Assert.Throws<InvalidOperationException>(
            () => ledger.Tools.DemandResource(child.RunId, "provider", "second"));
    }

    /// <summary>
    /// Verifies parent projection invalidation for child status, interaction, and usage changes.
    /// </summary>
    [Fact]
    public void ProjectionInvalidationFollowsStatusInteractionsAndInclusiveUsage()
    {
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "tool",
            target.Binding,
            "\"child\"")],
            true);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        long Revision(string run) => store.Records.RecordChange("owner", run).Revision;
        long before = Revision(parent.RunId);
        Run child = store.Commands.Next()!.Value.Run;
        Assert.True(Revision(parent.RunId) > before);
        Assert.Equal(
            "running",
            Assert.Single(
            store.Records.ToolInvocations(
            "owner",
            parent.RunId).Items).Status);
        store.Calls.BeginCalls(
            child.RunId,
            "nested",
            "nested-bookmark",
            [new(
            "nested",
            target.Binding,
            "\"grandchild\"")]);
        store.Blocks.WaitQuestions(child, ["nested"]);
        Run grandchild = store.Commands.Next()!.Value.Run;
        before = Revision(parent.RunId);
        long childBefore = Revision(child.RunId);
        store.Commands.Observe(grandchild, "suspended");
        Assert.True(Revision(child.RunId) > childBefore);
        Assert.Equal(
            before,
            Revision(
            parent.RunId)); // Grandchild status is not a root child projection.
        store.Commands.ResumeOperation(grandchild.RunId);
        store.Commands.Observe(store.GetRun("owner", grandchild.RunId), "running");
        grandchild = store.GetRun("owner", grandchild.RunId);
        store.Blocks.StageQuestion(
            grandchild.RunId,
            "question",
            "ask",
            "Confirmation",
            "Proceed?",
            "",
            ["approve", "reject"]);
        before = Revision(parent.RunId);
        store.Blocks.WaitQuestions(grandchild, ["question"]);
        Assert.True(
            Revision(
            parent.RunId) > before); // Root interaction query includes descendants.
        Assert.Contains(
            store.Queries.Get<InteractionsQuery, List<Decision>>(
                new("owner", null, parent.RunId)).Require(),
            q => q.InteractionId == "question");
        before = Revision(parent.RunId);
        store.Commands.Send<RespondToInteractionCommand, Decision>(
            new("owner", "question", "approve", 1, "response")).Require();
        Assert.True(Revision(parent.RunId) > before);
        store.Commands.Observe(store.GetRun("owner", grandchild.RunId), "running");
        grandchild = store.GetRun("owner", grandchild.RunId);
        before = Revision(parent.RunId);
        string attempt = store.Records.Reserve(grandchild.RunId, 4, 4);
        Assert.True(Revision(parent.RunId) > before);
        before = Revision(parent.RunId);
        store.Records.Settle(grandchild.RunId, attempt, 2, 2);
        Assert.True(Revision(parent.RunId) > before);
        Assert.Equal(2, store.Records.GetUsage("owner", parent.RunId).ReportedInput);
        before = Revision(parent.RunId);
        store.Records.RecordActivity(
            grandchild.RunId,
            "activity",
            "observation",
            "activity.started");
        // Ordinary descendant evidence is not projected.
        Assert.Equal(before, Revision(parent.RunId));
    }

    /// <summary>Checks that siblings cannot reuse unconfirmed reservations.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SiblingCannotSpendUnsettledOrUncertainReservation(bool confirmed)
    {
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new("left", target.Binding, "\"left\""), new("right", target.Binding, "\"right\"")]);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        Run left = store.Commands.Next()!.Value.Run;
        Run right = store.Commands.Next()!.Value.Run;
        string attempt = store.Records.Reserve(left.RunId, 60000, 256);
        Assert.Equal(
            "input_budget_limit",
            Assert
                .Throws<InvalidOperationException>(
                    () => store.Records.Reserve(right.RunId, 6000, 256))
                .Message);
        Assert.Equal(
            confirmed,
            store.Records.Settle(
                left.RunId,
                attempt,
                confirmed ? 200 : null,
                confirmed ? 12 : null,
                estimatedInput: true));
        if (confirmed)
            Assert.True(
                store.Records.Settle(
                    right.RunId,
                    store.Records.Reserve(right.RunId, 65336, 256),
                    100,
                    12));
        else
            Assert.Equal(
                "usage_uncertain",
                Assert
                    .Throws<InvalidOperationException>(
                        () => store.Records.Reserve(right.RunId, 1, 1))
                    .Message); // Ordinary descendant evidence is not projected.
    }

    /// <summary>Verifies sibling invalidation when the shared call budget changes.</summary>
    [Fact]
    public void SharedRemainingCallBudgetInvalidatesSiblingMetricsButEvidenceDoesNot()
    {
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "left",
            target.Binding,
            "\"left\""), new(
            "right",
            target.Binding,
            "\"right\"")]);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        Run left = store.Commands.Next()!.Value.Run;
        Run right = store.Commands.Next()!.Value.Run;
        long before = store.Records.RecordChange("owner", right.RunId).Revision;
        long remaining = store.Records.Snapshot(right.RunId).RemainingCalls;
        string attempt = store.Records.Reserve(left.RunId, 4, 4);
        Assert.Equal(before + 1, store.Records.RecordChange("owner", right.RunId).Revision);
        Assert.Equal(remaining - 1, store.Records.Snapshot(right.RunId).RemainingCalls);
        before = store.Records.RecordChange("owner", right.RunId).Revision;
        store.Commands.RecordModelResponse(left.RunId, attempt, [new("assistant", "value")]);
        Assert.Equal(before, store.Records.RecordChange("owner", right.RunId).Revision);
    }

    /// <summary>
    /// Verifies parent projection invalidation for callable tool status changes.
    /// </summary>
    [Theory]
    [InlineData("suspended")]
    [InlineData("resuming")]
    [InlineData("cancelling")]
    [InlineData("cancelled")]
    [InlineData("failed")]
    [InlineData("uncertain")]
    public void CallableToolStatusInvalidatesItsParent(string status)
    {
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "tool",
            target.Binding,
            "\"child\"")],
            true);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        Run child = store.Commands.Next()!.Value.Run;
        long before = store.Records.RecordChange("owner", parent.RunId).Revision;
        store.Commands.Observe(child, status);
        Assert.True(store.Records.RecordChange("owner", parent.RunId).Revision > before);
        Assert.Equal(
            status,
            Assert.Single(
            store.Records.ToolInvocations(
            "owner",
            parent.RunId).Items).Status);
        Assert.Equal(
            status,
            Assert.Single(
            store.Calls.ChildInvocations(
            "owner",
            parent.RunId).Items).State);
    }

    /// <summary>
    /// Verifies that parent revision and child status changes roll back together.
    /// </summary>
    [Fact]
    public void ParentRevisionAndChildStatusRollbackTogether()
    {
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "tool",
            target.Binding,
            "\"child\"")],
            true);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        Run child = store.Commands.Next()!.Value.Run;
        ExecutionRecordChange before = store.Records.RecordChange("owner", parent.RunId);
        ExecutionRecordChange childBefore = store.Records.RecordChange("owner", child.RunId);
        using var db = new Microsoft.Data.Sqlite.SqliteConnection(
            "Data Source=" + Path.Combine(
            directory.FullName,
            "orux.db"));
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "CREATE TRIGGER reject_revision " +
            "BEFORE UPDATE OF record_revision ON runs BEGIN SELECT RAISE(ABORT,'fault'); END;";
        command.ExecuteNonQuery();
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(
            () => store.Commands.Observe(
            child,
            "suspended"));
        Assert.Equal(before, store.Records.RecordChange("owner", parent.RunId));
        Assert.Equal(childBefore, store.Records.RecordChange("owner", child.RunId));
        command.CommandText = "DROP TRIGGER reject_revision";
        command.ExecuteNonQuery();
        store.Commands.Observe(child, "suspended");
        Assert.Equal(
            before.Revision + 1,
            store.Records.RecordChange("owner", parent.RunId).Revision);
        Assert.Equal(
            "suspended",
            Assert.Single(
            store.Records.ToolInvocations(
            "owner",
            parent.RunId).Items).Status);
    }

    /// <summary>Verifies the external polling projection independently of run outcomes.</summary>
    [Fact]
    public void ExternalPollingProjectionIsIndependentOfRunOutcomeColumns()
    {
        store.Events.CreateExternalIntent(parent.RunId, "contract-revision");
        store.Events.ExternalAccepted(parent.RunId, "remote-operation");
        store.Commands.Observe(parent, "suspended");
        (Run Run, string Id, string Revision)? operation = store.Events.DueExternal();
        Assert.NotNull(operation);
        Assert.Equal(parent.RunId, operation.Value.Run.RunId);
        Assert.Null(operation.Value.Run.Outcome);
        Assert.Equal("remote-operation", operation.Value.Id);
        Assert.Equal("contract-revision", operation.Value.Revision);
    }

    /// <summary>Verifies that a terminal receipt cannot change its outcome or visit.</summary>
    [Fact]
    public void TerminalReceiptIsIdempotentButCannotChangeItsOutcomeOrVisit()
    {
        store.Blocks.SetReply(parent.RunId, "return-visit", "accepted");
        store.Blocks.SetReply(parent.RunId, "return-visit", "accepted");
        Assert.Throws<InvalidDataException>(
            () => store.Blocks.SetReply(
            parent.RunId,
            "return-visit",
            "rejected"));
        Assert.Throws<InvalidDataException>(
            () => store.Blocks.SetReply(
            parent.RunId,
            "other-visit",
            "accepted"));
    }

    /// <summary>Verifies nested contract validation and rejection of unexpected fields.</summary>
    [Fact]
    public void StructuredContractsValidateNestedResultsAndRejectUnexpectedFields()
    {
        var fields = new Dictionary<string, System.Text.Json.JsonElement>
        {
            [
                "scores"] = System.Text.Json.JsonSerializer.SerializeToElement(
                new { type = "array", items = new { type = "number" } })
        };
        var contract = new CallValue("object", fields);
        contract.CheckSchema();
        contract.Validate("""{"scores":[1,2]}""");
        Assert.Throws<InvalidDataException>(() => contract.Validate("""{"scores":[true]}"""));
        Assert.Throws<InvalidDataException>(
            () => contract.Validate(
            """{"scores":[],"scores":[]}"""));
        Assert.Throws<InvalidDataException>(() => contract.Validate("""{}"""));
    }

    /// <summary>Verifies atomic admission, idempotency, and exact bookmark matching.</summary>
    [Fact]
    public void AdmissionIsAtomicIdempotentAndWaitsForTheExactBookmark()
    {
        WorkflowCall[] batch = [new(
            "a",
            target.Binding,
            "\"a\""), new(
            "b",
            target.Binding,
            "\"b\"")];
        Assert.Throws<InvalidOperationException>(
            () =>
            store.Calls.BeginCalls(
                parent.RunId,
                "visit",
                "bookmark",
                [batch[0], new("other", "unknown", "")]));
        Assert.Empty(store.Calls.ChildInvocations("owner", parent.RunId).Items);
        store.Calls.BeginCalls(parent.RunId, "visit", "bookmark", batch, true);
        store.Calls.BeginCalls(parent.RunId, "visit", "bookmark", batch, true);
        Assert.Null(store.Commands.Next());
        Assert.False(store.Calls.MatchesBookmark(parent.RunId, "visit", "old"));
        Assert.True(store.Calls.MatchesBookmark(parent.RunId, "visit", "bookmark"));
        Assert.Throws<InvalidDataException>(
            () =>
            store.Calls.BeginCalls(
                parent.RunId,
                "visit",
                "bookmark",
                [new("a", target.Binding, "\"different\"")]));
        Assert.Throws<ApiError>(() => store.Calls.ChildInvocations("other", parent.RunId).Items);
        store.Blocks.WaitQuestions(parent, ["visit"]);
        Run first = store.Commands.Next()!.Value.Run;
        Run second = store.Commands.Next()!.Value.Run;
        string[] attempts =
        {
            store.Records.Reserve(first.RunId, 4, 4),
            store.Records.Reserve(second.RunId, 4, 4),
        };
        store.Records.Settle(first.RunId, attempts[0], 3, 2);
        store.Records.Settle(second.RunId, attempts[1], 3, 2);
        Assert.Throws<InvalidOperationException>(() => store.Records.Reserve(first.RunId, 4, 4));
        Assert.Equal(2, store.Records.GetUsage("owner", parent.RunId).Calls);
        Assert.Equal(1, store.Records.GetUsage("owner", first.RunId).Calls);
        Assert.Throws<InvalidOperationException>(
            () =>
            store.Tools.DemandResource(first.RunId, "tool", "read_file"));
        store.Blocks.SetReply(first.RunId, "ret", "done");
        store.Commands.Observe(first, "completed", JsonSerializer.SerializeToElement("one"));
        Assert.False(store.Calls.Ready(parent.RunId, "visit"));
        store.Blocks.SetReply(second.RunId, "ret", "done");
        store.Commands.Observe(second, "completed", JsonSerializer.SerializeToElement("two"));
        Assert.True(store.Calls.Ready(parent.RunId, "visit"));
        Assert.Equal(2, store.Calls.Consume(parent.RunId, "visit").Count);
        Assert.Throws<InvalidOperationException>(() => store.Calls.Consume(parent.RunId, "visit"));
        Assert.False(store.Calls.MatchesBookmark(parent.RunId, "visit", "bookmark"));
        Assert.True(store.Calls.MatchesBookmark(parent.RunId, "another-visit", "human"));
        Assert.False(store.Calls.Waiting(parent.RunId, "visit"));
        Assert.Equal(2, store.Calls.ChildInvocations("owner", parent.RunId).Items.Count);
    }

    /// <summary>Verifies settlement for terminal children and unresolved effects.</summary>
    [Theory]
    [InlineData("completed", false)]
    [InlineData("failed", false)]
    [InlineData("cancelled", false)]
    [InlineData("interrupted", true)]
    [InlineData("uncertain", true)]
    public void ReturnSettlementDistinguishesTerminalChildrenFromUnresolvedEffects(
        string state,
        bool unsettled)
    {
        Assert.False(store.Calls.HasUnsettledChildren(parent.RunId));
        store.Calls.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "direct",
            target.Binding,
            "\"value\"")]);
        Assert.True(store.Calls.HasUnsettledChildren(parent.RunId));
        store.Blocks.WaitQuestions(parent, ["visit"]);
        Run child = store.Commands.Next()!.Value.Run;
        Assert.True(store.Calls.HasUnsettledChildren(parent.RunId));
        if (state == "completed")
            store.Blocks.SetReply(child.RunId, "ret", "done");
        store.Commands.Observe(
            child,
            state,
            state == "completed" ? JsonSerializer.SerializeToElement("value") : null);
        Assert.Equal(unsettled, store.Calls.HasUnsettledChildren(parent.RunId));
        Assert.False(store.Calls.HasUnsettledChildren(child.RunId));
    }

    /// <summary>Verifies depth limits and cancellation across the invocation subtree.</summary>
    [Fact]
    public void DepthBoundStopsFurtherAdmissionsAndCancellationCoversTheSubtree()
    {
        Run current = parent;
        for (int depth = 0;
depth < 4;
depth++)
        {
            store.Calls.BeginCalls(
                current.RunId,
                "visit",
                "mark",
                [new("direct", target.Binding, "\"input\"")]);
            store.Blocks.WaitQuestions(current, ["visit"]);
            current = store.Commands.Next()!.Value.Run;
        }
        Assert.Throws<InvalidOperationException>(
            () =>
            store.Calls.BeginCalls(
                current.RunId,
                "visit",
                "mark",
                [new("direct", target.Binding, "\"input\"")]));
        Assert.Empty(store.Calls.ChildInvocations("owner", current.RunId).Items);
        store.CancelRun("owner", parent.RunId);
        Assert.Equal("cancelling", store.GetRun("owner", current.RunId).State);
        Assert.Throws<InvalidOperationException>(
            () =>
            store.Calls.BeginCalls(
                current.RunId,
                "late",
                "mark",
                [new("direct", target.Binding, "\"input\"")]));
    }
}
