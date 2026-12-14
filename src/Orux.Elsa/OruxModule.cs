using Orux.Core;
using Microsoft.Extensions.Configuration;
using Elsa.Features.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Orux.Workflows;

/// <summary>Registers the services and Elsa activities provided by an Orux module.</summary>
public interface IOruxModule
{
    /// <summary>Configures module services for the current host.</summary>
    void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    );

    /// <summary>Registers the module's workflow activities with Elsa.</summary>
    void RegisterActivities(IModule elsa);
}

/// <summary>Describes a module setting exposed through the host configuration.</summary>
/// <param name="Key">The host configuration key.</param>
/// <param name="Type">The type of value accepted by the setting.</param>
/// <param name="Description">The meaning of the setting.</param>
/// <param name="Choices">The permitted values, when the setting has a fixed set.</param>
/// <param name="DefaultValue">The default value, when provided.</param>
public sealed record ModuleSetting(
    string Key,
    string Type,
    string Description,
    string[]? Choices = null,
    string? DefaultValue = null
);

/// <summary>Exposes the configuration settings and validation for a module.</summary>
public interface IConfigurableModule
{
    /// <summary>Gets the name of the module's configuration section.</summary>
    string Section { get; }

    /// <summary>Gets the settings supported by the module.</summary>
    IReadOnlyDictionary<string, ModuleSetting> Settings { get; }

    /// <summary>Validates the module settings in the supplied configuration.</summary>
    void ValidateConfiguration(IConfiguration configuration) { }
}

/// <summary>Describes how to connect to an inference provider.</summary>
/// <param name="Type">The provider type identifier.</param>
/// <param name="Endpoint">The endpoint for provider requests.</param>
/// <param name="UsesApiKey">Whether the provider connects using an API key.</param>
public sealed record ProviderSetup(string Type, Uri Endpoint, bool UsesApiKey);

/// <summary>Describes and validates provider connections defined by a module.</summary>
public interface IProviderConfiguration
{
    /// <summary>Lists the provider types available in the supplied configuration.</summary>
    IEnumerable<ProviderSetup> DescribeProviders(IConfiguration configuration) => [];

    /// <summary>Tests the named provider connection using the supplied configuration.</summary>
    Task<object> TestConnection(
        IConfiguration configuration,
        string name,
        ProtectedValues secrets
    ) =>
        Task.FromResult<object>(
            new { provider = name, status = "unsupported", models = Array.Empty<object>() }
        );

    /// <summary>Validates the configured provider connections.</summary>
    void ValidateConnections(IConfiguration configuration);
}
