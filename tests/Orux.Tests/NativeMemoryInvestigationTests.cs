using Microsoft.Extensions.Logging.Abstractions;
using System.Diagnostics;
using System.Text.Json;
using Elsa.Expressions.Models;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Memory;
using Elsa.Workflows.Models;
using Elsa.Workflows.State;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Orux.Workflows;
using Xunit;

namespace Orux.Tests;

// Native persistence qualification and a frozen checkpoint comparison baseline.
/// <summary>Tests how native workflow memory stores and restores typed values.</summary>
public sealed class NativeMemoryInvestigationTests
{
    private static async Task<(ServiceProvider, ActivityExecutionContext)> Create(
        bool alias = false
    )
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (alias)
            services.Configure<Elsa.Common.Serialization.SerializationTypeOptions>(
            options => options.AddTypeAlias<OperationalValue<JsonElement>>(
            "ProbeOperationalValue"
        )
        );
        services.AddElsa();
        ServiceProvider provider = services.BuildServiceProvider();
        var root = new Sequence();
        WorkflowGraph graph = await provider.GetRequiredService<IWorkflowGraphBuilder>().BuildAsync(
            new Workflow { Root = root }
        );
        WorkflowExecutionContext workflow = await WorkflowExecutionContext.CreateAsync(
            provider,
            graph,
            Guid.NewGuid().ToString()
        );
        ActivityExecutionContext context = await workflow.CreateActivityExecutionContextAsync(root);
        workflow.AddActivityExecutionContext(context);
        return (provider, context);
    }

    /// <summary>Verifies native variable serialization preserves operational cases.</summary>
    [Fact]
    public async Task NativeVariableDriverPreservesOperationalCasesThroughNativeStateSerializer()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Create();
        await using ServiceProvider owned = services;
        IStorageDriver driver = services.GetRequiredService<IStorageDriverManager>().Get(
            typeof(WorkflowInstanceStorageDriver)
        )!;
        IWorkflowStateSerializer serializer =
            services.GetRequiredService<IWorkflowStateSerializer>();
        IWorkflowStateExtractor extractor = services.GetRequiredService<IWorkflowStateExtractor>();
        var variable = new Variable<OperationalValue<JsonElement>?>
        {
            Id = "port",
            Name = "port",
            StorageDriverType = typeof(WorkflowInstanceStorageDriver)
        };
        var storage = new StorageDriverContext(context, variable, default);
        Assert.Null(await driver.ReadAsync(variable.Id, storage));
        OperationalValue<JsonElement>[] cases = [
            new Successful<JsonElement>(JsonSerializer.SerializeToElement<object?>(null)),
            new Successful<JsonElement>(JsonSerializer.SerializeToElement(0)),
            new Successful<JsonElement>(JsonSerializer.SerializeToElement(false)),
            new Successful<JsonElement>(JsonSerializer.SerializeToElement("")),
            new Successful<JsonElement>(
                JsonSerializer.SerializeToElement(
                new { code = "application", message = "Not operational" }
            )
            ),
            new Successful<JsonElement>(JsonSerializer.SerializeToElement(new[] { 1, 2 })),
            new OperationalFailure("original", "Safe", new("run", "visit")),
            new OperationalCancelled("source", new("run", "visit")) ];
        foreach (OperationalValue<JsonElement> value in cases)
        {
            await driver.WriteAsync(variable.Id, value, storage);
            WorkflowState state = serializer.Deserialize(
                serializer.Serialize(
                extractor.Extract(
                context.WorkflowExecutionContext
            )
            )
            );
            // A fresh context, not the producer's register/cache.
            (ServiceProvider? restoredServices, ActivityExecutionContext? restored) =
                await Create();
            await using ServiceProvider restoredOwned = restoredServices;
            foreach ((string key, object propertyValue) in
                state.ActivityExecutionContexts.Single().Properties)
                restored.Properties[key] = propertyValue;
            object? read = await driver.ReadAsync(variable.Id, new(restored, variable, default));
            Assert.Equal(
                JsonSerializer.Serialize(
                value
            ),
                JsonSerializer.Serialize(
                Assert.IsType<OperationalValue<JsonElement>>(
                read
            )
            )
            );
        }
    }

    /// <summary>Verifies which native receipt representations satisfy the strict union.</summary>
    [Fact]
    public async Task
        UntypedNativeReceiptAddsMetadataRejectedByStrictUnionButJsonEnvelopeRoundTrips()
    {
        (ServiceProvider? services, ActivityExecutionContext _) = await Create(alias: true);
        await using ServiceProvider owned = services;
        IPayloadSerializer serializer = services.GetRequiredService<IPayloadSerializer>();
        OperationalValue<JsonElement> value = new OperationalFailure(
            "original",
            "Safe",
            new(
            "run",
            "visit"
        )
        );
        string direct = serializer.Serialize(new Dictionary<string, object> { ["value"] = value });
        Assert.Contains("ProbeOperationalValue", direct);
        Assert.Throws<JsonException>(
            () => serializer.Deserialize<Dictionary<string, object>>(
            direct
        )
        );
        JsonElement envelope = JsonSerializer.SerializeToElement(value);
        string adapted =
            serializer.Serialize(new Dictionary<string, object> { ["value"] = envelope });
        Dictionary<string, object> restored = serializer.Deserialize<Dictionary<string, object>>(
            adapted
        );
        JsonElement json = JsonSerializer.SerializeToElement(restored["value"]);
        Assert.Equal(value, json.Deserialize<OperationalValue<JsonElement>>());
    }

    /// <summary>Verifies module discovery exports successful types only.</summary>
    [Fact]
    public async Task ExistingModuleDiscoveryStillExportsSuccessfulTypesOnly()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElsa(elsa => elsa.AddAuthorableActivity<MemorySchemaModule>());
        await using ServiceProvider provider = services.BuildServiceProvider();
        var catalog = new Catalog();
        await AuthoringExtensions.LoadDescriptors(provider, catalog);
        BlockDescriptor descriptor = Assert.Single(catalog.Activities.Values);
        Assert.Equal("integer", descriptor.InputSchema!.Value.GetProperty("type").GetString());
        Assert.Equal("boolean", descriptor.OutputSchema!.Value.GetProperty("type").GetString());
        Assert.DoesNotContain("Operational", descriptor.OutputSchema.Value.GetRawText());
    }

    /// <summary>Verifies restoration corruption propagates to the caller.</summary>
    [Fact]
    public async Task StrictDriverRejectsCorruptionAndManagerDoesNotSuppressIt()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Create();
        await using ServiceProvider owned = services;
        var driver = new OperationalStorageDriver();
        var variable = new Variable<OperationalValue<JsonElement>?>
        {
            Id = "strict",
            Name = "strict",
            StorageDriverType = typeof(OperationalStorageDriver)
        };
        context.DynamicVariables.Add(variable);
        context.ExpressionExecutionContext.Memory.Declare(variable);
        var storage = new StorageDriverContext(context, variable, default);
        Assert.Throws<InvalidDataException>(() => driver.ReadAsync(variable.Id, storage));
        await driver.DeleteAsync(variable.Id, storage);
        Assert.Null(await driver.ReadAsync(variable.Id, storage));
        OperationalValue<JsonElement> value = new Successful<JsonElement>(
            JsonSerializer.SerializeToElement(
            0
        )
        );
        await driver.WriteAsync(variable.Id, value, storage);
        Assert.Throws<JsonException>(
            () => driver.WriteAsync(
            variable.Id,
            default(OperationalValue<JsonElement>),
            storage
        )
        );
        Assert.Equal(
            JsonSerializer.Serialize(
            value
        ),
            JsonSerializer.Serialize(
            (OperationalValue<JsonElement>)(await driver.ReadAsync(
            variable.Id,
            storage
        ))!
        )
        );
        VariablesDictionary entries = context.GetProperty<VariablesDictionary>(
            WorkflowInstanceStorageDriver.VariablesDictionaryStateKey
        )!;
        entries[
            variable.Id
        ] = System.Text.Json.Nodes.JsonNode.Parse(
            "{\"version\":1,\"case\":\"unknown\",\"payload\":null}"
        )!;
        var drivers = new StorageDriverManager([driver]);
        var manager = new OperationalVariablePersistence(
            drivers,
            NullLogger<VariablePersistenceManager>.Instance
        );
        await Assert.ThrowsAsync<JsonException>(
            () => manager.LoadVariablesAsync(
            context.WorkflowExecutionContext
        )
        );
        entries.Remove(variable.Id);
        await Assert.ThrowsAsync<InvalidDataException>(
            () => manager.LoadVariablesAsync(
            context.WorkflowExecutionContext
        )
        );
        await Assert.ThrowsAsync<InvalidDataException>(
            () => manager.SaveVariablesAsync(
            context.WorkflowExecutionContext
        )
        );
    }

    /// <summary>Verifies strict values round-trip without an untyped fallback.</summary>
    [Fact]
    public async Task StrictDriverRoundTripsThroughNativeStateWithoutUntypedFallback()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Create();
        await using ServiceProvider owned = services;
        var driver = new OperationalStorageDriver();
        IWorkflowStateSerializer serializer =
            services.GetRequiredService<IWorkflowStateSerializer>();
        IWorkflowStateExtractor extractor = services.GetRequiredService<IWorkflowStateExtractor>();
        var variable = new Variable<OperationalValue<JsonElement>?>
        {
            Id = "strict",
            Name = "strict",
            StorageDriverType = typeof(OperationalStorageDriver)
        };
        foreach (OperationalValue<JsonElement> value in new OperationalValue<JsonElement>[] {
            new Successful<JsonElement>(JsonSerializer.SerializeToElement<object?>(null)),
            new Successful<JsonElement>(JsonSerializer.SerializeToElement(false)),
            new Successful<JsonElement>(
                JsonSerializer.SerializeToElement(
                new { code = "application", message = "Success" }
            )
            ),
            new OperationalFailure("original", "Safe", new("run", "visit")),
            new OperationalCancelled("source", new("run", "visit")) })
        {
            await driver.WriteAsync(variable.Id, value, new(context, variable, default));
            WorkflowState state = serializer.Deserialize(
                serializer.Serialize(
                extractor.Extract(
                context.WorkflowExecutionContext
            )
            )
            );
            context.Properties.Clear();
            foreach ((string key, object propertyValue) in
                state.ActivityExecutionContexts.Single().Properties)
                context.Properties[key] = propertyValue;
            object? restored = await driver.ReadAsync(variable.Id, new(context, variable, default));
            Assert.Equal(
                JsonSerializer.Serialize(
                value
            ),
                JsonSerializer.Serialize(
                (OperationalValue<JsonElement>)restored!
            )
            );
        }
    }

    /// <summary>Verifies native references retain typed object identity.</summary>
    [Fact]
    public async Task NativeReferencesKeepTypedObjectIdentityWithoutPerReadSerialization()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Create();
        await using ServiceProvider owned = services;
        var variable = new Variable<OperationalValue<JsonElement>?>
        {
            Id = "value",
            Name = "value"
        };
        MemoryRegister memory = context.ExpressionExecutionContext.Memory;
        memory.Declare(variable);
        Assert.Null(variable.Get(context));
        var output = new Output<OperationalValue<JsonElement>?>(variable);
        OperationalValue<JsonElement> value = new Successful<JsonElement>(
            JsonSerializer.SerializeToElement(
            0
        )
        );
        output.Set(context, value);
        var input = new Input<OperationalValue<JsonElement>?>(variable);
        Assert.Equal(value, input.Get(context));
        Assert.Same(value.Value, variable.Get(context)!.Value.Value);
        Assert.Same(value.Value, variable.Get(context)!.Value.Value);
    }

    /// <summary>Runs the native memory comparison when requested by the environment.</summary>
    [Fact]
    public async Task CompareParsedCheckpointAndNativeMemoryWhenRequested()
    {
        string? destination = Environment.GetEnvironmentVariable("ORUX_MEMORY_BENCHMARK");
        if (destination == null)
            return;
        var results = new List<object>();
        foreach (int count in new[] { 16, 128, 512 })
            foreach (int size in new[] { 64, 8192 })
                foreach (string representation in new[]
                {
                    "parsed-checkpoint", "native-variable", "native-structured"
                })
                {
                    (ServiceProvider? services, ActivityExecutionContext? context) = await Create();
                    await using ServiceProvider owned = services;
                    WorkflowRow[] rows = Enumerable.Range(
                        0,
                        count
                    ).Select(
                        i => new WorkflowRow(
                        "node" + i,
                        "Node",
                        "Convert",
                        "",
                        []
                    )
                    ).ToArray();
                    WorkflowDesign graph = new(
                        "storage",
                        "Storage",
                        rows[
                        0
                    ].Id,
                        rows,
                        Data: new(
                        2,
                        []
                    )
                    );
                    Variable<OperationalValue<JsonElement>?>[] variables = rows.Select(
                        row => new Variable<OperationalValue<JsonElement>?>
                        {
                            Id = row.Id,
                            Name = row.Id,
                            StorageDriverType = typeof(WorkflowInstanceStorageDriver)
                        }
                    ).ToArray();
                    IStorageDriver driver = representation == "native-structured"
                        ? new OperationalStorageDriver()
                        : services.GetRequiredService<IStorageDriverManager>()
                            .Get(typeof(WorkflowInstanceStorageDriver))!;
                    IWorkflowStateSerializer serializer =
                        services.GetRequiredService<IWorkflowStateSerializer>();
                    IWorkflowStateExtractor extractor =
                        services.GetRequiredService<IWorkflowStateExtractor>();
                    JsonElement payload = JsonSerializer.SerializeToElement(
                        new
                        {
                            messages = new[] { new { role = "user", content = new string(
                        'x',
                        size
                    ) } }
                        }
                    );
                    OperationalValue<JsonElement> large = new Successful<JsonElement>(payload);
                    OperationalValue<JsonElement> small = new Successful<JsonElement>(
                        JsonSerializer.SerializeToElement(
                        1
                    )
                    );
                    foreach (Variable<OperationalValue<JsonElement>?> variable in variables)
                        context.ExpressionExecutionContext.Memory.Declare(variable);
                    for (int i = 0; i < count; i++)
                        if (representation == "parsed-checkpoint")
                            CheckpointBaseline.Output(
                            context,
                            graph,
                            rows[
                            i
                        ],
                            ["done"],
                            large
                        );
                        else variables[i].Set(context.ExpressionExecutionContext, large);
                    void Flush()
                    {
                        if (representation != "parsed-checkpoint")
                            foreach (Variable<OperationalValue<JsonElement>?> variable in variables)
                                driver.WriteAsync(
                                    variable.Id,
                                    variable.Get(
                                    context
                                )!,
                                    new(
                                    context,
                                    variable,
                                    default
                                )
                                ).GetAwaiter().GetResult();
                    }
                    Flush();
                    foreach (string mode in new[]
                    {
                        "five-reads", "small-update", "large-replacement",
                        "save-boundary", "restore-boundary"
                    })
                    {
                        string persisted = serializer.Serialize(
                            extractor.Extract(
                            context.WorkflowExecutionContext
                        )
                        );
                        void Execute()
                        {
                            switch (mode)
                            {
                                case "five-reads":
                                    for (int i = 0; i < 5; i++)
                                    {
                                        if (representation == "parsed-checkpoint")
                                            _ = CheckpointBaseline.State(
                                            context,
                                            graph
                                        ).Values[
                                            rows[
                                            ^1
                                        ].Id
                                        ];
                                        else _ = variables[^1].Get(context);
                                    }
                                    break;
                                case "small-update":
                                    {
                                        if (representation == "parsed-checkpoint")
                                            CheckpointBaseline.Output(
                                            context,
                                            graph,
                                            rows[
                                            0
                                        ],
                                            ["done"],
                                            small
                                        );
                                        else
                                            variables[0].Set(
                                                context.ExpressionExecutionContext,
                                                small
                                            );
                                        break;
                                    }
                                case "large-replacement":
                                    {
                                        OperationalValue<JsonElement> replacement =
                                            new Successful<JsonElement>(
                                                JsonSerializer.SerializeToElement(
                                                    new
                                                    {
                                                        messages = new[]
                                                        {
                                                        new
                                                        {
                                                            role = "user",
                                                            content = new string('y', size)
                                                        }
                                                        }
                                                    }
                                                )
                                            );
                                        if (representation == "parsed-checkpoint")
                                            CheckpointBaseline.Output(
                                            context,
                                            graph,
                                            rows[
                                            0
                                        ],
                                            ["done"],
                                            replacement
                                        );
                                        else variables[
                                            0
                                        ].Set(
                                            context.ExpressionExecutionContext,
                                            replacement
                                        );
                                        break;
                                    }
                                case "save-boundary":
                                    {
                                        Flush();
                                        _ = serializer.Serialize(
                                            extractor.Extract(context.WorkflowExecutionContext)
                                        );
                                        break;
                                    }
                                default:
                                    {
                                        WorkflowState restored = serializer.Deserialize(persisted);
                                        if (representation == "parsed-checkpoint")
                                        {
                                            context.WorkflowExecutionContext.Properties[
                                                "Orux:Values"
                                            ] = restored.Properties[
                                                "Orux:Values"
                                            ];
                                            context.WorkflowExecutionContext
                                                .TransientProperties.Clear();
                                            _ = CheckpointBaseline.State(context, graph);
                                        }
                                        else
                                        {
                                            context.Properties.Clear();
                                            foreach ((string key, object propertyValue) in
                                                restored.ActivityExecutionContexts.Single()
                                                    .Properties)
                                                context.Properties[key] = propertyValue;
                                            foreach (
                                                Variable<OperationalValue<JsonElement>?> variable
                                                in variables
                                            )
                                                variable.Set(
                                                    context.ExpressionExecutionContext,
                                                    driver.ReadAsync(
                                                    variable.Id,
                                                    new(
                                                    context,
                                                    variable,
                                                    default
                                                )
                                                ).GetAwaiter().GetResult()
                                                );
                                        }
                                        break;
                                    }
                            }
                        }
                        Execute();
                        var samples = new List<object>();
                        for (int sample = 0; sample < 5; sample++)
                        {
                            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                            long start = GC.GetAllocatedBytesForCurrentThread();
                            int[] collections = Enumerable.Range(
                                0,
                                3
                            ).Select(
                                GC.CollectionCount
                            ).ToArray();
                            Stopwatch clock = Stopwatch.StartNew();
                            for (int iteration = 0; iteration < 10; iteration++) Execute();
                            clock.Stop();
                            using Process process = Process.GetCurrentProcess();
                            samples.Add(
                                new
                                {
                                    ms = clock.Elapsed.TotalMilliseconds / 10,
                                    allocatedBytes =
                                    (GC.GetAllocatedBytesForCurrentThread() - start) / 10,
                                    heapBytes = GC.GetTotalMemory(false),
                                    rssBytes = process.WorkingSet64,
                                    peakBytes = process.PeakWorkingSet64,
                                    collections = Enumerable.Range(
                                    0,
                                    3
                                ).Select(
                                    i => GC.CollectionCount(
                                    i
                                ) - collections[
                                    i
                                ]
                                ).ToArray(),
                                    retainedHeapBytesAfterCollection = GC.GetTotalMemory(true)
                                }
                            );
                        }
                        results.Add(
                            new
                            {
                                representation,
                                count,
                                payloadBytes = size,
                                mode,
                                stateBytes = System.Text.Encoding.UTF8.GetByteCount(persisted),
                                samples
                            }
                        );
                    }
                }
        await File.WriteAllTextAsync(
            destination,
            JsonSerializer.Serialize(
            results,
            new JsonSerializerOptions { WriteIndented = true }
        )
        );
    }
}

/// <summary>Provides a typed activity fixture for module discovery.</summary>
[Elsa.Workflows.Attributes.Activity("MemoryProbe")]
[Elsa.Workflows.Activities.Flowchart.Attributes.FlowNode("done")]
public sealed class MemorySchemaModule : ModuleActivity<int, bool>
{
    /// <inheritdoc />
    protected override ValueTask<(bool Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        int input
    ) =>
        ValueTask.FromResult((input > 0, "done"));
}
