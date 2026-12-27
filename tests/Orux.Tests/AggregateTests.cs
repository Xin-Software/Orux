using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Core;
using Orux.Domain;
using Orux.Hosting;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Checks aggregate rules and the read and write boundaries.</summary>
public sealed class AggregateTests
{
    /// <summary>Protects source identity and distinguishes ordinary edits from upgrades.</summary>
    [Fact]
    public void DocumentVersions()
    {
        var original = new Document("d", "r", "kind", true, 2, 3);
        Assert.Null(original.Revise("other", "kind", true, 2, 3, false));
        Assert.Null(original.Revise("r", "kind", false, 2, 3, false));
        Assert.Null(original.Revise("r", "kind", true, 3, 3, false));
        Assert.Null(original.Revise("r", "kind", true, 2, 3, true));
        Assert.Null(original.Revise("r", "kind", true, 3, 2, true));
        Assert.Equal(4, original.Revise("r", "kind", true, 3, 3, true)?.Revision);
        Assert.False(Document.ValidLinks("d", [("supports", "d")]));
        Assert.False(Document.ValidLinks("d", [("supports", "x"), ("supports", "x")]));
    }

    /// <summary>Retains a tombstone after deletion and rejects a stale edit.</summary>
    [Fact]
    public void ForgottenRevision()
    {
        var note = new MemoryNote("run", 1, true);
        MemoryNote forgotten = Assert.IsType<MemoryNote>(note.Forget(1));
        Assert.False(forgotten.Visible);
        Assert.Null(forgotten.Edit(1, "stale"));
        Assert.Null(forgotten.Forget(2));
        Assert.Equal(3, forgotten.Edit(2, "new")?.Revision);
    }

    /// <summary>Prevents a child from gaining authority or a longer lifetime.</summary>
    [Fact]
    public void GrantBounds()
    {
        var parent = new AccessGrant("parent", 60, true, 1, 5, "v1", [("read", "a")]);
        AccessGrant child = parent with { Id = "child", Remaining = 1 };
        Assert.True(parent.CanDelegate(child));
        Assert.False(parent.CanDelegate(child with { Remaining = 6 }));
        Assert.False(parent.CanDelegate(child with { Expires = 61 }));
        Assert.False(parent.CanDelegate(child with { Scopes = [("read", "b")] }));
        Assert.False(parent.CanDelegate(child with { BrainVersion = "v2" }));
    }

    /// <summary>Retains the first failure across multiple writes.</summary>
    [Fact]
    public void MergeConflict()
    {
        var merge = new ContextMerge("root");
        Assert.Throws<InvalidDataException>(() => merge.Include("other", null, null, null));
        Assert.True(merge.Include("root", null, null, null));
        merge.Apply("a", "x", 1, true, true);
        merge.Apply("b", "x", 2, true, true);
        merge.Apply("c", "y", 3, false, false);
        Assert.Equal("Conflicting writes to x in b and a", merge.Error);
    }

    /// <summary>Includes held tokens and prices before admitting work.</summary>
    [Fact]
    public void Reservations()
    {
        var balance = new Balance(0, 30, 10, 30, 10, 0, 0, 0, 0, 0, 0);
        Assert.False(balance.AllowsNewWork(40, null));
        Assert.True(balance.AllowsNewWork(41, null));
        Assert.Equal(5, balance.Available(50, null, 5, 20, 0, 0));
        Assert.Equal(4, balance.Available(null, 0.000000060m, 4, 20, 2, 3));
    }

    /// <summary>Stops on uncertainty or the third failure.</summary>
    [Fact]
    public void FailureThreshold()
    {
        BrainHealth start = BrainHealth.Activated;
        Assert.False(start.Reject(true).Enabled);
        BrainHealth second = start.Reject(false).Reject(false);
        Assert.True(second.Enabled);
        Assert.False(second.Reject(false).Enabled);
    }

    /// <summary>Verifies all query constructors against persistence writer interfaces.</summary>
    [Fact]
    public void QueriesCannotRequestWriters()
    {
        Type[] handlers = typeof(IQueryBus).Assembly.GetTypes().Where(type =>
            type.GetInterfaces().Any(i => i.IsGenericType
                && i.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))).ToArray();
        Assert.NotEmpty(handlers);
        foreach (Type handler in handlers)
            foreach (ParameterInfo parameter in handler.GetConstructors()
                .SelectMany(c => c.GetParameters()))
            {
                Type type = parameter.ParameterType;
                Assert.NotEqual(typeof(LedgerStorage), type);
                Assert.NotEqual(typeof(IRunStore), type);
                bool writer = type.Namespace == typeof(IMemoryStore).Namespace
                    && type.Name.EndsWith("Store", StringComparison.Ordinal);
                Assert.False(writer, handler.FullName);
            }
    }

    /// <summary>Checks that each reader uses the store for the current connection.</summary>
    [Fact]
    public void ReadersShareTheLedger()
    {
        using var db = new SqliteDatabase(":memory:");
        using ServiceProvider services = new ServiceCollection().AddSingleton(db)
            .AddOruxApplication()
            .BuildServiceProvider();
        LedgerStorage storage = services.GetRequiredService<LedgerStorage>();
        foreach (PropertyInfo property in typeof(LedgerStorage).GetProperties())
        {
            Type type = property.PropertyType;
            if (!type.IsInterface || type.Namespace != typeof(IMemoryStore).Namespace)
                continue;
            object service = services.GetRequiredService(type);
            Assert.Same(property.GetValue(storage), service);
            foreach (Type reader in type.GetInterfaces())
                Assert.Same(service, services.GetRequiredService(reader));
        }
        Assert.Same(storage.Memory, storage.Notes);
        Assert.DoesNotContain(typeof(Catalog).Assembly.GetTypes(), type =>
            type.Namespace == "Orux.Core.Storage");
    }
}
