using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Core;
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
            new { type = "string" }
        )
        ),
        ["tool/service_name", "workflow/copy"],
        [new(
            "done",
            "Done",
            System.Text.Json.JsonSerializer.SerializeToElement(
            new { type = "string" }
        )
        )]
    );
    private readonly RunStore store;
    private readonly Run parent;

    /// <summary>Creates the catalog and run store used by the invocation tests.</summary>
    public InvocationTests()
    {
        var catalog = new Catalog();
        catalog.RegisterCallable(target);
        store = new RunStore(
            Path.Combine(directory.FullName, "orux.db"),
            new ExecutionLimits(Calls: 2, CumulativeInput: 65536),
            catalog: catalog
        );
        store.Admit("owner", new("echo", "orux-echo-v2", "root", "root", null, "root"));
        parent = store.Next()!.Value.Run;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        store.Dispose();
        directory.Delete(true);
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
        using var ledger = new RunStore(
            Path.Combine(directory.FullName, "providers.db"),
            catalog: catalog
        );
        ledger.Admit("owner", new("echo", "orux-echo-v2", "root", "root", null, "root"));
        Run root = ledger.Next()!.Value.Run;
        catalog.AddResource(new("provider", "second", 1, "v1", ""));

        ledger.BeginCalls(
            root.RunId,
            "visit",
            "bookmark",
            [new("child", childTarget.Binding, "\"child\"")]
        );
        ledger.WaitQuestions(root, ["visit"]);
        Run child = ledger.Next()!.Value.Run;
        ledger.DemandResource(child.RunId, "provider", "first");
        Assert.Throws<InvalidOperationException>(
            () => ledger.DemandResource(child.RunId, "provider", "second")
        );
    }

    /// <summary>
    /// Verifies parent projection invalidation for child status, interaction, and usage changes.
    /// </summary>
    [Fact]
    public void ProjectionInvalidationFollowsStatusInteractionsAndInclusiveUsage()
    {
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "tool",
            target.Binding,
            "\"child\""
        )],
            true
        );
        store.WaitQuestions(parent, ["visit"]);
        long Revision(string run) => store.RecordChange("owner", run).Revision;
        long before = Revision(parent.RunId);
        Run child = store.Next()!.Value.Run;
        Assert.True(Revision(parent.RunId) > before);
        Assert.Equal(
            "running",
            Assert.Single(
            store.ToolInvocations(
            "owner",
            parent.RunId
        ).Items
        ).Status
        );
        store.BeginCalls(
            child.RunId,
            "nested",
            "nested-bookmark",
            [new(
            "nested",
            target.Binding,
            "\"grandchild\""
        )]
        );
        store.WaitQuestions(child, ["nested"]);
        Run grandchild = store.Next()!.Value.Run;
        before = Revision(parent.RunId);
        long childBefore = Revision(child.RunId);
        store.Observe(grandchild, "suspended");
        Assert.True(Revision(child.RunId) > childBefore);
        Assert.Equal(
            before,
            Revision(
            parent.RunId
        )
        ); // Grandchild status is not a root child projection.
        store.ResumeOperation(grandchild.RunId);
        store.Observe(store.Get("owner", grandchild.RunId), "running");
        grandchild = store.Get("owner", grandchild.RunId);
        store.StageQuestion(
            grandchild.RunId,
            "question",
            "ask",
            "Confirmation",
            "Proceed?",
            "",
            ["approve", "reject"]
        );
        before = Revision(parent.RunId);
        store.WaitQuestions(grandchild, ["question"]);
        Assert.True(
            Revision(
            parent.RunId
        ) > before
        ); // Root interaction query includes descendants.
        Assert.Contains(
            store.Interactions(
            "owner",
            run: parent.RunId
        ),
            q => q.InteractionId == "question"
        );
        before = Revision(parent.RunId);
        store.Respond("owner", "question", "approve", 1, "response");
        Assert.True(Revision(parent.RunId) > before);
        store.Observe(store.Get("owner", grandchild.RunId), "running");
        grandchild = store.Get("owner", grandchild.RunId);
        before = Revision(parent.RunId);
        string attempt = store.Reserve(grandchild.RunId, 4, 4);
        Assert.True(Revision(parent.RunId) > before);
        before = Revision(parent.RunId);
        store.Settle(grandchild.RunId, attempt, 2, 2);
        Assert.True(Revision(parent.RunId) > before);
        Assert.Equal(2, store.GetUsage("owner", parent.RunId).ReportedInput);
        before = Revision(parent.RunId);
        store.RecordActivity(grandchild.RunId, "activity", "observation", "activity.started");
        // Ordinary descendant evidence is not projected.
        Assert.Equal(before, Revision(parent.RunId));
    }

    /// <summary>Checks that siblings cannot reuse unconfirmed reservations.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SiblingCannotSpendUnsettledOrUncertainReservation(bool confirmed)
    {
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new("left", target.Binding, "\"left\""), new("right", target.Binding, "\"right\"")]
        );
        store.WaitQuestions(parent, ["visit"]);
        Run left = store.Next()!.Value.Run;
        Run right = store.Next()!.Value.Run;
        string attempt = store.Reserve(left.RunId, 60000, 256);
        Assert.Equal(
            "input_budget_limit",
            Assert
                .Throws<InvalidOperationException>(() => store.Reserve(right.RunId, 6000, 256))
                .Message
        );
        Assert.Equal(
            confirmed,
            store.Settle(
                left.RunId,
                attempt,
                confirmed ? 200 : null,
                confirmed ? 12 : null,
                estimatedInput: true
        )
        );
        if (confirmed)
            Assert.True(store.Settle(right.RunId, store.Reserve(right.RunId, 65336, 256), 100, 12));
        else
            Assert.Equal(
                "usage_uncertain",
                Assert
                    .Throws<InvalidOperationException>(() => store.Reserve(right.RunId, 1, 1))
                    .Message
        ); // Ordinary descendant evidence is not projected.
    }

    /// <summary>Verifies sibling invalidation when the shared call budget changes.</summary>
    [Fact]
    public void SharedRemainingCallBudgetInvalidatesSiblingMetricsButEvidenceDoesNot()
    {
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "left",
            target.Binding,
            "\"left\""
        ), new(
            "right",
            target.Binding,
            "\"right\""
        )]
        );
        store.WaitQuestions(parent, ["visit"]);
        Run left = store.Next()!.Value.Run;
        Run right = store.Next()!.Value.Run;
        long before = store.RecordChange("owner", right.RunId).Revision;
        long remaining = store.Snapshot(right.RunId).RemainingCalls;
        string attempt = store.Reserve(left.RunId, 4, 4);
        Assert.Equal(before + 1, store.RecordChange("owner", right.RunId).Revision);
        Assert.Equal(remaining - 1, store.Snapshot(right.RunId).RemainingCalls);
        before = store.RecordChange("owner", right.RunId).Revision;
        store.Accounting.RecordModelResponse(left.RunId, attempt, [new("assistant", "value")]);
        Assert.Equal(before, store.RecordChange("owner", right.RunId).Revision);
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
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "tool",
            target.Binding,
            "\"child\""
        )],
            true
        );
        store.WaitQuestions(parent, ["visit"]);
        Run child = store.Next()!.Value.Run;
        long before = store.RecordChange("owner", parent.RunId).Revision;
        store.Observe(child, status);
        Assert.True(store.RecordChange("owner", parent.RunId).Revision > before);
        Assert.Equal(
            status,
            Assert.Single(
            store.ToolInvocations(
            "owner",
            parent.RunId
        ).Items
        ).Status
        );
        Assert.Equal(
            status,
            Assert.Single(
            store.ChildInvocations(
            "owner",
            parent.RunId
        ).Items
        ).State
        );
    }

    /// <summary>
    /// Verifies that parent revision and child status changes roll back together.
    /// </summary>
    [Fact]
    public void ParentRevisionAndChildStatusRollbackTogether()
    {
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "tool",
            target.Binding,
            "\"child\""
        )],
            true
        );
        store.WaitQuestions(parent, ["visit"]);
        Run child = store.Next()!.Value.Run;
        ExecutionRecordChange before = store.RecordChange("owner", parent.RunId);
        ExecutionRecordChange childBefore = store.RecordChange("owner", child.RunId);
        using var db = new Microsoft.Data.Sqlite.SqliteConnection(
            "Data Source=" + Path.Combine(
            directory.FullName,
            "orux.db"
        )
        );
        db.Open();
        using SqliteCommand command = db.CreateCommand();
        command.CommandText = "CREATE TRIGGER reject_revision " +
            "BEFORE UPDATE OF record_revision ON runs BEGIN SELECT RAISE(ABORT,'fault'); END;";
        command.ExecuteNonQuery();
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(
            () => store.Observe(
            child,
            "suspended"
        )
        );
        Assert.Equal(before, store.RecordChange("owner", parent.RunId));
        Assert.Equal(childBefore, store.RecordChange("owner", child.RunId));
        command.CommandText = "DROP TRIGGER reject_revision";
        command.ExecuteNonQuery();
        store.Observe(child, "suspended");
        Assert.Equal(before.Revision + 1, store.RecordChange("owner", parent.RunId).Revision);
        Assert.Equal(
            "suspended",
            Assert.Single(
            store.ToolInvocations(
            "owner",
            parent.RunId
        ).Items
        ).Status
        );
    }

    /// <summary>Verifies the external polling projection independently of run outcomes.</summary>
    [Fact]
    public void ExternalPollingProjectionIsIndependentOfRunOutcomeColumns()
    {
        store.CreateExternalIntent(parent.RunId, "contract-revision");
        store.ExternalAccepted(parent.RunId, "remote-operation");
        store.Observe(parent, "suspended");
        (Run Run, string Id, string Revision)? operation = store.DueExternal();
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
        store.SetReply(parent.RunId, "return-visit", "accepted");
        store.SetReply(parent.RunId, "return-visit", "accepted");
        Assert.Throws<InvalidDataException>(
            () => store.SetReply(
            parent.RunId,
            "return-visit",
            "rejected"
        )
        );
        Assert.Throws<InvalidDataException>(
            () => store.SetReply(
            parent.RunId,
            "other-visit",
            "accepted"
        )
        );
    }

    /// <summary>Verifies nested contract validation and rejection of unexpected fields.</summary>
    [Fact]
    public void StructuredContractsValidateNestedResultsAndRejectUnexpectedFields()
    {
        var fields = new Dictionary<string, System.Text.Json.JsonElement>
        {
            [
                "scores"
            ] = System.Text.Json.JsonSerializer.SerializeToElement(
                new { type = "array", items = new { type = "number" } }
            )
        };
        var contract = new CallValue("object", fields);
        contract.CheckSchema();
        contract.Validate("""{"scores":[1,2]}""");
        Assert.Throws<InvalidDataException>(() => contract.Validate("""{"scores":[true]}"""));
        Assert.Throws<InvalidDataException>(
            () => contract.Validate(
            """{"scores":[],"scores":[]}"""
        )
        );
        Assert.Throws<InvalidDataException>(() => contract.Validate("""{}"""));
    }

    /// <summary>Verifies atomic admission, idempotency, and exact bookmark matching.</summary>
    [Fact]
    public void AdmissionIsAtomicIdempotentAndWaitsForTheExactBookmark()
    {
        WorkflowCall[] batch = [new(
            "a",
            target.Binding,
            "\"a\""
        ), new(
            "b",
            target.Binding,
            "\"b\""
        )];
        Assert.Throws<InvalidOperationException>(
            () =>
            store.BeginCalls(
                parent.RunId,
                "visit",
                "bookmark",
                [batch[0], new("other", "unknown", "")]
            )
        );
        Assert.Empty(store.ChildInvocations("owner", parent.RunId).Items);
        store.BeginCalls(parent.RunId, "visit", "bookmark", batch, true);
        store.BeginCalls(parent.RunId, "visit", "bookmark", batch, true);
        Assert.Null(store.Next());
        Assert.False(store.MatchesBookmark(parent.RunId, "visit", "old"));
        Assert.True(store.MatchesBookmark(parent.RunId, "visit", "bookmark"));
        Assert.Throws<InvalidDataException>(
            () =>
            store.BeginCalls(
                parent.RunId,
                "visit",
                "bookmark",
                [new("a", target.Binding, "\"different\"")]
            )
        );
        Assert.Throws<ApiError>(() => store.ChildInvocations("other", parent.RunId).Items);
        store.WaitQuestions(parent, ["visit"]);
        Run first = store.Next()!.Value.Run;
        Run second = store.Next()!.Value.Run;
        string[] attempts =
        {
            store.Reserve(first.RunId, 4, 4),
            store.Reserve(second.RunId, 4, 4),
        };
        store.Settle(first.RunId, attempts[0], 3, 2);
        store.Settle(second.RunId, attempts[1], 3, 2);
        Assert.Throws<InvalidOperationException>(() => store.Reserve(first.RunId, 4, 4));
        Assert.Equal(2, store.GetUsage("owner", parent.RunId).Calls);
        Assert.Equal(1, store.GetUsage("owner", first.RunId).Calls);
        Assert.Throws<InvalidOperationException>(
            () =>
            store.DemandResource(first.RunId, "tool", "read_file")
        );
        store.SetReply(first.RunId, "ret", "done");
        store.Observe(first, "completed", JsonSerializer.SerializeToElement("one"));
        Assert.False(store.Ready(parent.RunId, "visit"));
        store.SetReply(second.RunId, "ret", "done");
        store.Observe(second, "completed", JsonSerializer.SerializeToElement("two"));
        Assert.True(store.Ready(parent.RunId, "visit"));
        Assert.Equal(2, store.Consume(parent.RunId, "visit").Count);
        Assert.Throws<InvalidOperationException>(() => store.Consume(parent.RunId, "visit"));
        Assert.False(store.MatchesBookmark(parent.RunId, "visit", "bookmark"));
        Assert.True(store.MatchesBookmark(parent.RunId, "another-visit", "human"));
        Assert.False(store.Waiting(parent.RunId, "visit"));
        Assert.Equal(2, store.ChildInvocations("owner", parent.RunId).Items.Count);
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
        bool unsettled
    )
    {
        Assert.False(store.HasUnsettledChildren(parent.RunId));
        store.BeginCalls(
            parent.RunId,
            "visit",
            "bookmark",
            [new(
            "direct",
            target.Binding,
            "\"value\""
        )]
        );
        Assert.True(store.HasUnsettledChildren(parent.RunId));
        store.WaitQuestions(parent, ["visit"]);
        Run child = store.Next()!.Value.Run;
        Assert.True(store.HasUnsettledChildren(parent.RunId));
        if (state == "completed")
            store.SetReply(child.RunId, "ret", "done");
        store.Observe(
            child,
            state,
            state == "completed" ? JsonSerializer.SerializeToElement("value") : null
        );
        Assert.Equal(unsettled, store.HasUnsettledChildren(parent.RunId));
        Assert.False(store.HasUnsettledChildren(child.RunId));
    }

    /// <summary>Verifies depth limits and cancellation across the invocation subtree.</summary>
    [Fact]
    public void DepthBoundStopsFurtherAdmissionsAndCancellationCoversTheSubtree()
    {
        Run current = parent;
        for (int depth = 0; depth < 4; depth++)
        {
            store.BeginCalls(
                current.RunId,
                "visit",
                "mark",
                [new("direct", target.Binding, "\"input\"")]
            );
            store.WaitQuestions(current, ["visit"]);
            current = store.Next()!.Value.Run;
        }
        Assert.Throws<InvalidOperationException>(
            () =>
            store.BeginCalls(
                current.RunId,
                "visit",
                "mark",
                [new("direct", target.Binding, "\"input\"")]
            )
        );
        Assert.Empty(store.ChildInvocations("owner", current.RunId).Items);
        store.Cancel("owner", parent.RunId);
        Assert.Equal("cancelling", store.Get("owner", current.RunId).State);
        Assert.Throws<InvalidOperationException>(
            () =>
            store.BeginCalls(
                current.RunId,
                "late",
                "mark",
                [new("direct", target.Binding, "\"input\"")]
            )
        );
    }
}
