using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Activities;
using Elsa.Workflows.Activities.Flowchart.Models;
using Orux.Core;

namespace Orux.Workflows;

/// <summary>Initializes authored flowcharts for Elsa's native token scheduling.</summary>
/// <param name="catalog">The catalog containing the registered workflow designs.</param>
public sealed class FlowchartExecution(Catalog catalog) : IActivityExecutionPipelineContributor
{
    /// <summary>The order of this contributor when the activity pipeline is built.</summary>
    public int Order => int.MaxValue;

    /// <summary>Inserts authored flowchart initialization into the activity pipeline.</summary>
    public void Configure(IActivityExecutionPipelineBuilder pipeline) =>
        pipeline.Insert(
            0,
            next => async context =>
            {
                if (context.Activity is Flowchart)
                {
                    string run = context.ExecutionRunId();
                    string version = context.GetRequiredService<IBlockState>().BlockVersion(run);
                    if (catalog.DesignFor(version) is { } graph)
                    {
                        WorkflowValues.Initialize(context, graph);
                        context.WorkflowExecutionContext
                            .Properties[Flowchart.ExecutionModePropertyKey] =
                                FlowchartExecutionMode.TokenBased;
                    }
                }
                await next(context);
            }
        );
}
