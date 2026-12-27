using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Core;
using Orux.Domain;
using Orux.Hosting;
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

    /// <summary>Retries precede capacity checks and do not emit events.</summary>
    [Fact]
    public void RetryAndReadThroughPorts()
    {
        var ports = new Ports();
        var admit = new AdmitRunHandler(new(ports, ports, ports), ports, ports, ports);
        var request = new AdmitRun("owner", Input);
        Run run = admit.Handle(request, default).Value;
        Assert.IsType<RunAdmitted>(Assert.Single(ports.Events));
        ports.Full = true;
        Assert.Equal(run, admit.Handle(request, default).Value);
        AdmitRun conflict = request with { Input = Input with { Fingerprint = "different" } };
        Assert.Equal(409, admit.Handle(conflict, default).Error?.Status);
        AdmitRun other = request with { Input = Input with { Key = "other" } };
        Assert.Equal(429, admit.Handle(other, default).Error?.Status);
        Assert.Single(ports.Events);
        Assert.Equal(1, ports.Adds);

        var get = new GetRunHandler(ports);
        Assert.Equal(run, get.Handle(new("owner", run.RunId), default).Value);
        Assert.Equal(404, get.Handle(new("other", run.RunId), default).Error?.Status);
        Assert.Equal(run, Assert.Single(new ListRunsHandler(ports).Handle(new("owner"), default)
            .Value));
        var cancel = new CancelRunHandler(ports, ports, ports);
        var command = new CancelRunCommand("owner", run.RunId);
        Assert.Equal("cancelled", cancel.Handle(command, default).Value.State);
        Assert.Equal("cancelled", cancel.Handle(command, default).Value.State);
        Assert.Equal(1, ports.Saves);
        Assert.IsType<RunCancellation>(ports.Events.Last());
    }

    /// <summary>SQLite restores the input and refuses stale saves and cross-owner reads.</summary>
    [Fact]
    public void SqliteRoundTrip()
    {
        using var db = new SqliteDatabase(":memory:");
        using ServiceProvider services = new ServiceCollection().AddSingleton(db)
            .AddOruxApplication()
            .BuildServiceProvider();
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
        Assert.Equal("cancelled", db.Admission.Cancel("owner", run.RunId).State);
        Assert.NotNull(original.Cancel());
        Assert.Throws<InvalidOperationException>(() => store.Save(original));
        Assert.Equal("cancelled", reader.Prior("owner", Input.Key)?.Run.State);
    }

    private sealed class Ports : IRunStore, IRunReader, IRunSetup, IRunSessionPolicy, IEventSink
    {
        private Aggregate? current;
        internal bool Full { get; set; }
        internal int Adds { get; private set; }
        internal int Saves { get; private set; }
        internal List<DomainEvent> Events { get; } = [];

        public void Add(DomainEvent item) => Events.Add(item);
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
