using System.Reflection;
using Elsa.Features.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Workflows;
using Xunit;

namespace Orux.Tests;

/// <summary>Protects entry points that external workflow modules implement.</summary>
public sealed class ModuleContractTests
{
    /// <summary>Existing modules must remain loadable without new required methods.</summary>
    [Fact]
    public void ModuleRegistrationRemainsCompatible()
    {
        Type contract = typeof(IOruxModule);
        Assert.True(contract.IsPublic && contract.IsInterface);
        Type[] configuration =
        [
            typeof(IServiceCollection),
            typeof(Catalog),
            typeof(string),
            typeof(IConfiguration)
        ];
        MethodInfo? configure = contract.GetMethod(nameof(IOruxModule.Configure), configuration);
        MethodInfo? register = contract.GetMethod(
            nameof(IOruxModule.RegisterActivities),
            [typeof(IModule)]
        );
        Assert.NotNull(configure);
        Assert.NotNull(register);
        Assert.Equal(typeof(void), configure.ReturnType);
        Assert.Equal(typeof(void), register.ReturnType);
        Assert.DoesNotContain(
            contract.GetMethods(),
            method => method.IsAbstract && method != configure && method != register
        );
    }
}
