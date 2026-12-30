using System.Reflection;
using Orux.Application;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Hosting;
using Orux.Persistence.Sqlite;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies programmatic composition and runtime capability discovery.</summary>
public sealed class DatabaseCompositionTests
{
    /// <summary>Preserves optional contracts used by the scheduler, shell and model.</summary>
    [Fact]
    public void OptionalCapabilitiesFollowTheirRuntimeContracts()
    {
        using var database = new SqliteDatabase(":memory:");
        Assert.IsAssignableFrom<IDiscoveryDispatch>(database.Dispatch);
        Assert.IsAssignableFrom<ICommandRequests>(database.ToolOperations);
        Assert.IsAssignableFrom<ICommandCredentials>(database.ToolOperations);
        Assert.IsAssignableFrom<IBrainGuidance>(database.ToolOperations);
        Assert.IsNotAssignableFrom<IRunAdmission>(database);
        Assert.IsNotAssignableFrom<IToolOperations>(database);
    }

    /// <summary>Observes a single committed admission through separate contracts.</summary>
    [Fact]
    public void AdmissionAndDispatchShareOneLedger()
    {
        using var database = new SqliteDatabase(":memory:");
        var input = new Submission("echo", "orux-echo-v1", "hello", "key", null, "fingerprint");
        Run run = database.Admit("owner", input);
        Assert.Equal(run.RunId, database.Admit("owner", input).RunId);
        (Run Run, string Prompt)? claim = database.Dispatch.Next();
        Assert.NotNull(claim);
        Assert.Equal(run.RunId, claim.Value.Run.RunId);
        Assert.Equal("running", database.Admission.Get("owner", run.RunId).State);
        database.Dispatch.Release(run.RunId);
    }

    /// <summary>Uses the same handlers for embedded and hosted calls within a database.</summary>
    [Fact]
    public void HostResolvesTheDatabaseHandlers()
    {
        using var database = new SqliteDatabase(":memory:");
        using ServiceProvider services = Register(database);
        using ServiceProvider secondHost = Register(database);
        using var other = new SqliteDatabase(":memory:");
        using ServiceProvider separate = Register(other);
        Assert.NotEmpty(RuntimeRegistration.Shared);
        foreach (ServiceDescriptor registration in RuntimeRegistration.Shared)
        {
            Type type = registration.ServiceType;
            Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);
            object service = services.GetRequiredService(type);
            Assert.Same(service, secondHost.GetRequiredService(type));
            Assert.NotSame(service, separate.GetRequiredService(type));
        }
        Assert.Null(services.GetService<Func<DiscoveryCycle>>());
        Assert.Same(database.Access, services.GetRequiredService<GrantAuthority>());
        Assert.Same(database.Sessions, services.GetRequiredService<LedgerSessions>());
        Assert.Same(database.Admission, services.GetRequiredService<LedgerRunLifecycle>());
    }

    /// <summary>Limits database and provider access to startup code.</summary>
    [Fact]
    public void RuntimeServicesDeclareTheirDependencies()
    {
        Type[] forbidden =
        [
            typeof(LedgerStorage), typeof(ILedgerConnection), typeof(ApplicationLedger),
            typeof(IServiceProvider), typeof(IServiceScopeFactory),
        ];
        foreach (ServiceDescriptor registration in RuntimeRegistration.Shared)
        {
            Type type = registration.ServiceType;
            ConstructorInfo[] constructors = type.GetConstructors(BindingFlags.Instance
                | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (Type dependency in constructors.SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType))
            {
                Assert.DoesNotContain(dependency, forbidden);
                Assert.False(typeof(Delegate).IsAssignableFrom(dependency), dependency.Name);
                if (dependency.IsGenericType)
                    Assert.NotEqual(typeof(Lazy<>), dependency.GetGenericTypeDefinition());
            }
        }
    }

    /// <summary>Prevents a second host from inheriting the first host's records.</summary>
    [Fact]
    public void HostRegistrationsKeepSeparateLedgers()
    {
        using var first = new SqliteDatabase(":memory:");
        using var second = new SqliteDatabase(":memory:");
        using ServiceProvider other = Register(second);
        first.Admit("owner", new("echo", "orux-echo-v1", "hello", "key", null, "one"));
        Assert.Null(other.GetRequiredService<LedgerRunLifecycle>().Next());
        Assert.NotNull(first.Dispatch.Next());
    }

    private static ServiceProvider Register(SqliteDatabase database)
    {
        var services = new ServiceCollection();
        services.AddSingleton(database);
        services.AddOruxApplication();
        return services.BuildServiceProvider();
    }
}
