using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Domain;
using Orux.Persistence.Sqlite;
using Xunit;
using Aggregate = Orux.Domain.Runs.Run;
using RunCapacity = Orux.Domain.Runs.RunCapacity;

namespace Orux.Tests;

/// <summary>Tests how the run handlers use projections and aggregate persistence.</summary>
public sealed class RunPortTests
{
    private static readonly Submission Input =
        new("echo", "orux-echo-v1", "hello", "k", null, "fp");

    /// <summary>Missing principals must never select the scheduler lookup.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("other")]
    public void CancellationRequiresOwner(string? owner)
    {
        using ApplicationRuntime db = SqliteDatabase.Open(":memory:");
        Run run = db.Admit("owner", Input);
        IRunStore store = db.Services.GetRequiredService<IRunStore>();
        Assert.Null(store.Load(owner!, run.RunId));
        Xin.Libs.Results.Result<Run> result =
            db.Commands.Send<CancelRunCommand, Run>(new(owner!, run.RunId));
        Assert.True(result.IsFailure);
        Assert.Equal("unknown_run", result.Error?.Message);
        Assert.Equal("queued", db.GetRun("owner", run.RunId).State);
        Assert.Equal("cancelled", db.CancelRun("owner", run.RunId).State);
    }

    /// <summary>Only active work can resume and a completed run cannot restart.</summary>
    [Fact]
    public void RunOwnsTransitions()
    {
        Aggregate run = Aggregate.Admit(
            "owner",
            new("echo", "v1", "hello", "key", "fingerprint", null, null),
            DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(run.Resume);
        Assert.Throws<ArgumentOutOfRangeException>(() => run.Observe("unknown"));
        run.Start();
        run.Suspend();
        run.Resume();
        run.Start();
        run.Complete("42");
        Assert.Null(run.Cancel());
        Assert.Throws<InvalidOperationException>(run.Start);
        Assert.Throws<InvalidOperationException>(run.MarkUncertain);
        Assert.Equal("completed", run.State);
        Assert.Equal("42", run.Result);
    }

    /// <summary>An uncertain child can reopen a failed parent for reconciliation.</summary>
    [Fact]
    public void ReconcileUncertainOutcome()
    {
        Aggregate run = Aggregate.Admit(
            "owner",
            new("echo", "v1", "hello", "key", "fingerprint", null, null),
            DateTimeOffset.UtcNow);
        run.Start();
        run.Fail();
        run.MarkUncertain();
        Assert.Throws<InvalidOperationException>(run.Resume);
        run.Complete("verified");
        Assert.Equal("completed", run.State);
    }

    /// <summary>Retries precede capacity checks and do not emit events.</summary>
    [Fact]
    public void RetryAndReadThroughPorts()
    {
        var ports = new Ports();
        var events = new EventSink();
        var admit = new AdmitRunHandler(new(ports, ports, ports), ports, ports, events);
        var request = new AdmitRun("owner", Input);
        Run run = admit.Handle(request, default).Require();
        Assert.IsType<Notification<RunAdmitted>>(Assert.Single(events.Drain()));
        ports.Full = true;
        Assert.Equal(run, admit.Handle(request, default).Require());
        AdmitRun conflict = request with { Input = Input with { Fingerprint = "different" } };
        Assert.Equal(
            409,
            Assert.IsType<RequestError>(admit.Handle(conflict, default).Error).Status);
        AdmitRun other = request with { Input = Input with { Key = "other" } };
        Assert.Equal(429, Assert.IsType<RequestError>(admit.Handle(other, default).Error).Status);
        Assert.Empty(events.Drain());
        Assert.Equal(1, ports.Adds);

        var get = new GetRunHandler(ports);
        Assert.Equal(run, get.Handle(new("owner", run.RunId), default).Require());
        Assert.Equal(
            404,
            Assert.IsType<RequestError>(get.Handle(new("other", run.RunId), default).Error).Status);
        Assert.Equal(run, Assert.Single(new ListRunsHandler(ports).Handle(new("owner"), default)
            .Require()));
        var cancel = new CancelRunHandler(ports, ports, events);
        var command = new CancelRunCommand("owner", run.RunId);
        Assert.Equal("cancelled", cancel.Handle(command, default).Require().State);
        Assert.Equal("cancelled", cancel.Handle(command, default).Require().State);
        Assert.Equal(1, ports.Saves);
        Assert.IsType<Notification<RunCancellation>>(Assert.Single(events.Drain()));
    }

    /// <summary>SQLite restores the input and refuses stale saves and cross-owner reads.</summary>
    [Fact]
    public void SqliteRoundTrip()
    {
        using ApplicationRuntime db = SqliteDatabase.Open(":memory:");
        IServiceProvider services = db.Services;
        IRunStore store = services.GetRequiredService<IRunStore>();
        IRunReader reader = services.GetRequiredService<IRunReader>();
        Run run = db.Admit("owner", Input);
        Assert.Null(store.Load("other", run.RunId));
        Assert.Null(reader.Get("other", run.RunId));
        Assert.Null(reader.Prior("other", Input.Key));
        Assert.Empty(reader.List("other"));

        Aggregate original = Assert.IsType<Aggregate>(store.Load("owner", run.RunId));
        Assert.Equal(Input.Prompt, original.Input.Prompt);
        Assert.Equal(Input.Fingerprint, original.Input.Fingerprint);
        Assert.Equal(run.CreatedAt, original.Created.ToString("O"));
        Assert.Equal("cancelled", db.CancelRun("owner", run.RunId).State);
        Assert.NotNull(original.Cancel());
        Assert.Throws<InvalidOperationException>(() => store.Save(original));
        Assert.Equal("cancelled", reader.Prior("owner", Input.Key)?.Run.State);
    }

    private sealed class Ports : IRunStore, IRunReader, IRunSetup, IRunSessionPolicy
    {
        private Aggregate? current;
        internal bool Full { get; set; }
        internal int Adds { get; private set; }
        internal int Saves { get; private set; }
        public RunCapacity Capacity() => Full ? new(256, 256) : default;
        public void CheckSession(string owner, Submission input) => Assert.Null(input.SessionId);
        public void Initialize(string owner, Submission input, string id) =>
            Assert.Equal(current?.Id, id);

        public string? RefreshPolicy() => null;

        public void Add(Aggregate run)
        {
            current = run;
            Adds++;
        }

        public Aggregate LoadForUpdate(string id) => throw new NotSupportedException();

        /// <inheritdoc />
        public void Save(Aggregate run)
        {
            current = run;
            Saves++;
        }

        public Aggregate? Load(string owner, string id) =>
            current?.Owner == owner && current.Id == id ? current : null;

        public Run? Get(string owner, string id) =>
            Load(owner, id) is { } run ? Project(run) : null;

        public List<Run> List(string owner) =>
            current?.Owner == owner ? [Project(current)] : [];

        public PriorSubmission? Prior(string owner, string key) =>
            current?.Owner == owner && current.Input.Key == key
                ? new(current.Input.Fingerprint, Project(current)) : null;

        private static Run Project(Aggregate run) =>
            new(
                run.Id,
                run.Input.Workflow,
                run.Input.Version,
                run.State,
                run.Created.ToString("O"),
                null,
                null);
    }
}
