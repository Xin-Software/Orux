using Orux.Application;
using System.Text.Json;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Uses the production ledger with a deterministic admission clock.</summary>
public sealed class WeeklyAccountingTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory();
    private readonly TestClock clock = new();

    /// <inheritdoc/>
    public void Dispose() => root.Delete(true);

    private sealed class TestClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = new(2026, 12, 20, 23, 59, 59, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private ApplicationRuntime Open(long tokens = 110, decimal gbp = 1, int rate = 2) =>
        SqliteDatabase.Open(
        Path.Combine(root.FullName, "ledger.db"),
        new ExecutionLimits(Calls: 200)
        {
            Weekly = new(tokens, gbp, [new("fixture", "test", 100, 20, $"v{rate}", rate, 8)]),
        },
        clock: clock);

    private static string Admit(ApplicationRuntime store, string key, string model = "test")
    {
        string run = store.Admit(
            "owner",
            new("echo", "orux-echo-v1", "hello", key, null, key)).RunId;
        store.Dispatch.Next();
        store.Blocks.BeginVisit(run, key, new("think", "Think", "Managed Agent", "", []));
        store.Blocks.BlockEvent(
            run,
            "think",
            key,
            "inference.bound",
            new { provider = "fixture", model });
        return run;
    }

    private static ModelReservation Reserve(ApplicationRuntime store, string run, string visit)
    {
        store.Catalog.CurrentBlock.Value = (run, "think", visit);
        return store.Accounting.ReserveModel(run, 1, new(null, "provider"));
    }

    private static JsonElement Budget(ApplicationRuntime store) =>
        JsonSerializer.SerializeToElement(store.Budget.WeeklyUsage());

    /// <summary>Finishes a stimulus over its allowance and blocks the next objective.</summary>
    [Fact]
    public void OperatingAllowanceFollowsTheStimulus()
    {
        string first;
        string other;
        using (ApplicationRuntime store = OpenOperating())
        {
            first = Admit(store, "first");
            other = Admit(store, "other");
            ModelReservation ticket = Reserve(store, first, "first");
            Assert.Equal(200000, ticket.Output.Tokens);
            Assert.Equal(500000, Budget(store).GetProperty("reservedTokens").GetInt64());
            Assert.Throws<InvalidOperationException>(() => Reserve(store, other, "other"));
            Assert.True(store.Records.Settle(first, ticket.Attempt, 300000, 200000));
        }
        using ApplicationRuntime next = OpenOperating();
        string attempt = Reserve(next, first, "first").Attempt;
        Assert.True(next.Records.Settle(first, attempt, 300000, 200000));
        Assert.True(next.Records.Settle(first, attempt, 300000, 200000));
        JsonElement status = Budget(next);
        Assert.Equal(500000, status.GetProperty("overdrawnTokens").GetInt64());
        Assert.Equal(2.2m, status.GetProperty("overdrawnGbp").GetDecimal());
        Assert.Throws<InvalidOperationException>(() => Reserve(next, other, "other"));
        clock.Now = clock.Now.AddSeconds(1);
        Assert.True(next.Budget.WeeklyAvailable());
        Assert.True(next.Records.Settle(other, Reserve(next, other, "other").Attempt, 10, 5));
        Assert.Equal(15, Budget(next).GetProperty("usedTokens").GetInt64());
    }

    private ApplicationRuntime OpenOperating() =>
        SqliteDatabase.Open(
        Path.Combine(root.FullName, "ledger.db"),
        new ExecutionLimits(Calls: 200)
        {
            Weekly = new(
                Models: [new("fixture", "test", 300000, 200000, "gb", 2, 8)],
                OperatingTokens: 500000,
                OperatingGbp: 2.2m),
        },
        clock: clock);

    /// <summary>Holds a racing objective until the provider releases unused capacity.</summary>
    [Fact]
    public async Task OperatingReservationRace()
    {
        using ApplicationRuntime store = OpenOperating();
        string[] keys = ["left", "right"];
        Dictionary<string, string> runs = keys.ToDictionary(k => k, k => Admit(store, k));
        Task<string?> Dispatch(string key) => Task.Run(
            () =>
            {
                try
                {
                    return Reserve(store, runs[key], key).Attempt;
                }
                catch (InvalidOperationException e)
                    when (e.Message == "operating_allowance_exhausted")
                {
                    return null;
                }
            });
        string?[] attempts = await Task.WhenAll(keys.Select(Dispatch));
        string id = Assert.Single(attempts.OfType<string>());
        int winner = Array.IndexOf(attempts, id);
        Assert.False(store.Budget.WeeklyAvailable());
        Assert.True(store.Records.Settle(runs[keys[winner]], id, 10, 6));
        string waiting = keys[1 - winner];
        string late = Reserve(store, runs[waiting], waiting).Attempt;
        clock.Now = clock.Now.AddSeconds(2);
        Assert.True(store.Records.Settle(runs[waiting], late, 17, 9));
        Assert.Equal(0, Budget(store).GetProperty("usedTokens").GetInt64());
    }

    /// <summary>Checks token subsets and pins prices across restarts.</summary>
    [Fact]
    public void AdmissionPinsPriceAndPeriod()
    {
        using (ApplicationRuntime store = Open())
        {
            string run = Admit(store, "a");
            ModelReservation first = Reserve(store, run, "a");
            Assert.Equal(10, first.Output.Tokens);
            Assert.Equal(110, Budget(store).GetProperty("reservedTokens").GetInt64());
            Assert.True(store.Records.Settle(run, first.Attempt, 10, 6, 5, 4));
            Assert.True(store.Records.Settle(run, first.Attempt, 10, 6, 5, 4));
            Assert.Equal(16, Budget(store).GetProperty("usedTokens").GetInt64());
            store.Dispatch.Observe(
                store.Admission.Get("owner", run),
                "completed",
                JsonSerializer.SerializeToElement("done"));
        }
        using ApplicationRuntime next = Open(300, rate: 5);
        Assert.Equal(0.000068m, Budget(next).GetProperty("calculatedGbp").GetDecimal());
        string second = Admit(next, "b");
        string id = Reserve(next, second, "b").Attempt;
        clock.Now = clock.Now.AddSeconds(1);
        Assert.True(next.Records.Settle(second, id, 10, 6));
        Assert.Equal(0, Budget(next).GetProperty("usedTokens").GetInt64());
        string monday = Admit(next, "c");
        Assert.True(next.Records.Settle(monday, Reserve(next, monday, "c").Attempt, 10, 6));
        clock.Now = clock.Now.AddDays(-1);
        Assert.Equal(0.000098m, Budget(next).GetProperty("calculatedGbp").GetDecimal());
    }

    /// <summary>Serializes reservations and holds unknown usage.</summary>
    [Fact]
    public async Task IndependentRootsShareOneAllowance()
    {
        using ApplicationRuntime store = Open();
        string[] keys = ["a", "b"];
        Dictionary<string, string> runs = keys.ToDictionary(key => key, key => Admit(store, key));
        Task<string?> Try(string key) => Task.Run(
            () =>
            {
                try
                {
                    return Reserve(store, runs[key], key).Attempt;
                }
                catch (InvalidOperationException error)
                    when (error.Message == "weekly_budget_exhausted")
                {
                    return null;
                }
            });
        string?[] attempts = await Task.WhenAll(keys.Select(Try));
        string id = Assert.Single(attempts.OfType<string>());
        string run = runs[keys[Array.IndexOf(attempts, id)]];
        Assert.False(store.Records.Settle(run, id, null, null));
        Assert.False(store.Budget.WeeklyAvailable());
        Assert.Equal(1, Budget(store).GetProperty("uncertain").GetInt64());
        store.Budget.VerifyUsage(id, 1, 1);
        store.Budget.VerifyUsage(id, 1, 1);
        Assert.True(store.Budget.WeeklyAvailable());
        Assert.Throws<ApiError>(() => store.Budget.VerifyUsage(id, 2, 2));
        Assert.True(store.Records.HasOpenAttempt(run));
    }

    /// <summary>Checks missing pricing and multiple pages of paid attempts.</summary>
    [Fact]
    public void PriceChecksAndLongRuns()
    {
        using ApplicationRuntime store = Open(10000);
        string blocked = Admit(store, "unpriced", "other");
        Assert.Equal(
            "weekly_unsupported_model",
            Assert.Throws<InvalidOperationException>(
                () => Reserve(store, blocked, "unpriced")).Message);
        string run = Admit(store, "paid");
        for (int index = 0;
index < 80;
index++)
            Assert.True(store.Records.Settle(run, Reserve(store, run, "paid").Attempt, 20, 5));
        Assert.Equal(2000, Budget(store).GetProperty("usedTokens").GetInt64());
        Assert.Equal(80, store.Records.GetUsage("owner", run, false).Calls);
        string? cursor = null;
        var seen = new HashSet<string>();
        do
        {
            JsonElement page = JsonSerializer.SerializeToElement(
                store.Queries.Get<ChargesQuery, object>(new ChargesQuery(cursor)).Require());
            foreach (JsonElement charge in page.GetProperty("items").EnumerateArray())
                Assert.True(seen.Add(charge.GetProperty("attempt").GetString()!));
            cursor = page.GetProperty("cursor").GetString();
        } while (cursor != null);
        Assert.Equal(80, seen.Count);
        Assert.Equal(0.0064m, Budget(store).GetProperty("calculatedGbp").GetDecimal());
    }

    /// <summary>Narrows Automatic using the more restrictive monetary allowance.</summary>
    [Fact]
    public void CurrencyConstrainsOutput()
    {
        using ApplicationRuntime store = Open(1000, 0.00024m);
        string run = Admit(store, "cost");
        ModelReservation ticket = Reserve(store, run, "cost");
        Assert.Equal(5, ticket.Output.Tokens);
        Assert.False(store.Records.Settle(run, ticket.Attempt, 101, 2, estimatedInput: true));
        string? restriction = Budget(store).GetProperty("restriction").GetString();
        Assert.Equal("weekly_bound_violation", restriction);
    }

    /// <summary>Holds interrupted requests until verification.</summary>
    [Fact]
    public void InterruptedUsageSurvivesRestart()
    {
        string attempt;
        using (ApplicationRuntime store = Open())
        {
            string run = Admit(store, "interrupt");
            attempt = Reserve(store, run, "interrupt").Attempt;
            Assert.Throws<ApiError>(() => store.Budget.VerifyUsage(attempt, 0, 0));
            store.Dispatch.Observe(store.Admission.Get("owner", run), "interrupted");
        }
        using ApplicationRuntime recovered = Open();
        Assert.Equal(1, Budget(recovered).GetProperty("uncertain").GetInt64());
        Assert.False(recovered.Budget.WeeklyAvailable());
        recovered.Budget.VerifyUsage(attempt, 5, 1);
        Assert.Equal(6, Budget(recovered).GetProperty("usedTokens").GetInt64());
    }
}
