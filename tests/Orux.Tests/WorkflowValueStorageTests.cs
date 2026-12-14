using System.Diagnostics;
using System.Text.Json;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Models;
using Elsa.Workflows.State;
using Microsoft.Extensions.DependencyInjection;
using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Tests native workflow value serialization and checkpoint isolation.</summary>
public sealed class WorkflowValueStorageTests
{
    private static async Task<(ServiceProvider Services, ActivityExecutionContext Context)>
        Context()
    {
        var services = new ServiceCollection();
        services.AddLogging();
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
        return (provider, await workflow.CreateActivityExecutionContextAsync(root));
    }

    /// <summary>Checks case restoration and checkpoint replacement.</summary>
    [Fact]
    public async Task CheckpointRestoresCasesAndInvalidatesReplacedState()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Context();
        await using ServiceProvider owned = services;
        WorkflowDesign graph = new(
            "storage",
            "Storage",
            "entry",
            [new(
            "entry",
            "Entry",
            "Workflow Input",
            "",
            []
        )],
            Data: new(
            2,
            []
        )
        );
        var values = new OperationalValue<JsonElement>[] {
            new Successful<JsonElement>(JsonSerializer.SerializeToElement<object?>(null)),
            new Successful<JsonElement>(JsonSerializer.SerializeToElement(false)),
            new Successful<JsonElement>(
                JsonSerializer.SerializeToElement(
                new { code = "application", message = "Successful object" }
            )
            ),
            new OperationalFailure("failed", "Original", new("run", "visit")),
            new OperationalCancelled("cancel", new("run", "visit")) };
        foreach (OperationalValue<JsonElement> value in values)
        {
            CheckpointBaseline.Output(context, graph, graph.Rows[0], ["done"], value);
            string serialized =
                context.WorkflowExecutionContext.GetProperty<string>("Orux:Values")!;
            context.WorkflowExecutionContext.TransientProperties.Clear();
            Assert.Equal(
                JsonSerializer.Serialize(
                value,
                WorkflowDesign.Json
            ),
                JsonSerializer.Serialize(
                CheckpointBaseline.State(
                context,
                graph
            ).Values[
                "entry"
            ],
                WorkflowDesign.Json
            )
            );
            context.WorkflowExecutionContext.SetProperty(
                "Orux:Values",
                "{\"version\":1,\"values\":{},\"outcomes\":{},\"continuations\":{}}"
            );
            Assert.Empty(CheckpointBaseline.State(context, graph).Values);
            context.WorkflowExecutionContext.SetProperty("Orux:Values", serialized);
            Assert.Single(CheckpointBaseline.State(context, graph).Values);
        }
    }

    /// <summary>Checks snapshot isolation and rollback of rejected checkpoint writes.</summary>
    [Fact]
    public async Task WritesDoNotMutateReadSnapshotsAndRejectedWritesDoNotChangeCheckpoint()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Context();
        await using ServiceProvider owned = services;
        WorkflowDesign graph = new(
            "storage",
            "Storage",
            "entry",
            [new(
            "entry",
            "Entry",
            "Workflow Input",
            "",
            []
        )],
            Data: new(
            2,
            []
        )
        );
        CheckpointBaseline.Checkpoint before = CheckpointBaseline.State(context, graph);
        CheckpointBaseline.Output(
            context,
            graph,
            graph.Rows[
            0
        ],
            ["done"],
            new Successful<JsonElement>(
            JsonSerializer.SerializeToElement(
            0
        )
        )
        );
        Assert.Empty(before.Values);
        string? serialized = context.WorkflowExecutionContext.GetProperty<string>("Orux:Values");
        Assert.Throws<JsonException>(
            () => CheckpointBaseline.Output(
            context,
            graph,
            graph.Rows[
            0
        ],
            ["done"],
            default(OperationalValue<JsonElement>)
        )
        );
        Assert.Equal(
            serialized,
            context.WorkflowExecutionContext.GetProperty<string>(
            "Orux:Values"
        )
        );
        Assert.Equal(
            0,
            Assert.IsType<Successful<JsonElement>>(
            CheckpointBaseline.State(
            context,
            graph
        ).Values[
            "entry"
        ].Value
        ).Value.GetInt32()
        );
    }

    /// <summary>Measures native property serialization on request.</summary>
    [Fact]
    public async Task MeasureNativePropertySerializationWhenRequested()
    {
        string? destination = Environment.GetEnvironmentVariable("ORUX_NATIVE_VALUE_BENCHMARK");
        if (destination == null)
            return;
        (ServiceProvider? services, ActivityExecutionContext? context) = await Context();
        await using ServiceProvider owned = services;
        IWorkflowStateSerializer serializer =
            services.GetRequiredService<IWorkflowStateSerializer>();
        IWorkflowStateExtractor extractor = services.GetRequiredService<IWorkflowStateExtractor>();
        Dictionary<string, OperationalValue<JsonElement>> values =
            Enumerable.Range(0, 128).ToDictionary(
            i => "node" + i,
            i => (OperationalValue<JsonElement>)new Successful<JsonElement>(
                JsonSerializer.SerializeToElement(
                new
                {
                    content = new string(
                'x',
                8192
            ),
                    index = i
                }
            )
            )
        );
        string checkpoint = JsonSerializer.Serialize(
            new CheckpointBaseline.Checkpoint(
            1,
            values,
            [],
            []
        ),
            WorkflowDesign.Json
        );
        JsonElement element = JsonSerializer.Deserialize<JsonElement>(checkpoint);
        var results = new List<object>();
        foreach (string representation in new[] { "string", "element" })
        {
            context.WorkflowExecutionContext.Properties[
                "Orux:Values"
            ] = representation == "string" ? checkpoint : element;
            WorkflowState state = extractor.Extract(context.WorkflowExecutionContext);
            string serialized = serializer.Serialize(state);
            WorkflowState restored = serializer.Deserialize(serialized);
            object property = restored.Properties["Orux:Values"];
            string json = representation == "string" ? property.ToString()! :
                JsonSerializer.Serialize(
                property
            );
            Assert.Equal(
                128,
                JsonSerializer.Deserialize<CheckpointBaseline.Checkpoint>(
                json,
                WorkflowDesign.Json
            )!.Values.Count
            );
            var samples = new List<object>();
            for (int sample = 0; sample < 5; sample++)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                Stopwatch clock = Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) serializer.Serialize(state);
                clock.Stop();
                samples.Add(
                    new
                    {
                        ms = clock.Elapsed.TotalMilliseconds / 20,
                        allocatedBytes = (GC.GetAllocatedBytesForCurrentThread() - allocated) / 20
                    }
                );
            }
            results.Add(
                new
                {
                    representation,
                    persistedBytes = System.Text.Encoding.UTF8.GetByteCount(
                serialized
            ),
                    samples
                }
            );
        }
        await File.WriteAllTextAsync(
            destination,
            JsonSerializer.Serialize(
            results,
            new JsonSerializerOptions { WriteIndented = true }
        )
        );
    }

    // Opt-in controlled Release microbenchmark. Uses the real checkpoint implementation,
    // excludes host startup, I/O, inference and polling. Raw samples are saved for comparison.
    /// <summary>Measures checkpoint costs when benchmark output is configured.</summary>
    [Fact]
    public async Task MeasureCheckpointScalingWhenRequested()
    {
        string? destination = Environment.GetEnvironmentVariable("ORUX_VALUE_BENCHMARK");
        if (destination == null)
            return;
        (ServiceProvider? services, ActivityExecutionContext? context) = await Context();
        await using ServiceProvider owned = services;
        var results = new List<object>();
        foreach (int count in new[] { 16, 128, 512 })
            foreach (int bytes in new[] { 64, 8192 })
            {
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
                context.WorkflowExecutionContext.Properties.Clear();
                context.WorkflowExecutionContext.TransientProperties.Clear();
                JsonElement payload = JsonSerializer.SerializeToElement(
                    new
                    {
                        messages = new[] { new { role = "user", content = new string(
                    'x',
                    bytes
                ) } }
                    }
                );
                foreach (WorkflowRow? row in rows) CheckpointBaseline.Output(
                    context,
                    graph,
                    row,
                    ["done"],
                    new Successful<JsonElement>(
                    payload
                )
                );
                int checkpointBytes = System.Text.Encoding.UTF8.GetByteCount(
                    context.WorkflowExecutionContext.GetProperty<string>(
                    "Orux:Values"
                )!
                );
                foreach (string mode in new[] { "read", "small-update", "restore" })
                {
                    void Execute()
                    {
                        if (mode == "restore")
                            context.WorkflowExecutionContext.TransientProperties.Clear();
                        if (mode == "small-update")
                            CheckpointBaseline.Output(
                            context,
                            graph,
                            rows[
                            0
                        ],
                            ["done"],
                            new Successful<JsonElement>(
                            JsonSerializer.SerializeToElement(
                            1
                        )
                        )
                        );
                        else for (int read = 0; read < 5; read++) Assert.True(
                            CheckpointBaseline.State(
                            context,
                            graph
                        ).Values.ContainsKey(
                            rows[
                            ^1
                        ].Id
                        )
                        );
                    }
                    Execute();
                    var samples = new List<object>();
                    for (int sample = 0; sample < 5; sample++)
                    {
                        GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                        long allocated = GC.GetAllocatedBytesForCurrentThread();
                        int[] gc = Enumerable.Range(0, 3).Select(GC.CollectionCount).ToArray();
                        Stopwatch clock = Stopwatch.StartNew();
                        for (int iteration = 0; iteration < 10; iteration++) Execute();
                        clock.Stop();
                        samples.Add(
                            new
                            {
                                msPerOperation = clock.Elapsed.TotalMilliseconds / 10,
                                allocatedBytesPerOperation =
                                (GC.GetAllocatedBytesForCurrentThread() - allocated) / 10,
                                collections = Enumerable.Range(
                                0,
                                3
                            ).Select(
                                i => GC.CollectionCount(
                                i
                            ) - gc[
                                i
                            ]
                            ).ToArray(),
                                heapBytes = GC.GetTotalMemory(false),
                                rssBytes = Process.GetCurrentProcess().WorkingSet64
                            }
                        );
                    }
                    results.Add(
                        new { count, payloadBytes = bytes, mode, checkpointBytes, samples }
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
