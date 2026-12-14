using System.Text.Json;
using Elsa.Extensions;
using Elsa.Features.Services;
using Elsa.Features.Abstractions;
using Elsa.Features.Attributes;
using Elsa.Workflows.Runtime.Features;
using Elsa.Workflows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Orux.Core;

namespace Orux.Workflows;

/// <summary>Registers native workflow memory types and persistence services.</summary>
public static class NativeMemoryRegistration
{
    /// <summary>Registers operational values and their serializer aliases.</summary>
    public static void AddNativeMemoryTypes(this IModule module)
    {
        module.Configure<NativeMemoryFeature>();
        module.AddTypeAlias<OperationalValue<JsonElement>?>("OruxOperationalSlot");
        module.Services.Configure<Elsa.Common.Serialization.SerializationTypeOptions>(
            options =>
            {
                options.AddTypeAlias<OperationalValue<JsonElement>?>("OruxOperationalSlot");
                options.AddTypeAlias<OperationalValue<JsonElement>>("OruxOperationalValue");
                options.AddTypeAlias<OperationalStorageDriver>("OruxOperationalStorage");
            }
        );
    }

    /// <summary>Registers operational storage and replaces Elsa's persistence manager.</summary>
    /// <remarks>Call after registering the native workflow feature.</remarks>
    public static void UseNativeMemoryPersistence(this IServiceCollection services)
    {
        services.AddStorageDriver<OperationalStorageDriver>();
        services.Replace(
            ServiceDescriptor.Scoped<IVariablePersistenceManager, OperationalVariablePersistence>()
        );
    }
}

/// <summary>Configures native memory persistence for the Elsa runtime.</summary>
/// <param name="module">The Elsa module to configure.</param>
[DependsOn(typeof(WorkflowRuntimeFeature))]
public sealed class NativeMemoryFeature(IModule module) : FeatureBase(module)
{
    /// <inheritdoc/>
    public override void Apply() => Services.UseNativeMemoryPersistence();
}
