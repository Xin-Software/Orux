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

public static class NativeMemoryRegistration
{
    public static void AddNativeMemoryTypes(this IModule module)
    {
        module.Configure<NativeMemoryFeature>();
        module.AddTypeAlias<OperationalValue<JsonElement>?>("OruxOperationalSlot");
        module.Services.Configure<Elsa.Common.Serialization.SerializationTypeOptions>(options =>
        {
            options.AddTypeAlias<OperationalValue<JsonElement>?>("OruxOperationalSlot");
            options.AddTypeAlias<OperationalValue<JsonElement>>("OruxOperationalValue");
            options.AddTypeAlias<OperationalStorageDriver>("OruxOperationalStorage");
        });
    }

    // Call after native feature registration so the strict manager is authoritative.
    public static void UseNativeMemoryPersistence(this IServiceCollection services)
    {
        services.AddStorageDriver<OperationalStorageDriver>();
        services.Replace(ServiceDescriptor.Scoped<IVariablePersistenceManager, OperationalVariablePersistence>());
    }
}

[DependsOn(typeof(WorkflowRuntimeFeature))]
public sealed class NativeMemoryFeature(IModule module) : FeatureBase(module)
{
    public override void Apply() => Services.UseNativeMemoryPersistence();
}
