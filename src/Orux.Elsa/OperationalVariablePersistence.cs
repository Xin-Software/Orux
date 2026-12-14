using Orux.Core;
using Elsa.Workflows;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Elsa.Workflows.Memory;
using Elsa.Expressions.Models;

namespace Orux.Workflows;

/// <summary>Restores and persists operational and native workflow variables.</summary>
/// <remarks>
/// Strict slots are restored outside Elsa's handler for native restoration errors.
/// </remarks>
public sealed class OperationalVariablePersistence(
    IStorageDriverManager drivers,
    ILogger<VariablePersistenceManager> logger
) : IVariablePersistenceManager
{
    private static readonly object FailedRestoration = new();
    private readonly VariablePersistenceManager native = new(drivers, logger);

    /// <inheritdoc />
    public async Task LoadVariablesAsync(
        WorkflowExecutionContext context,
        IEnumerable<string>? excludeTags = null
    )
    {
        try
        {
            await LoadStrict(context, excludeTags);
        }
        catch
        {
            // Elsa's outer engine handler can still attempt a commit after a load
            // exception. Never persist a partially restored register as fresh state.
            context.TransientProperties[FailedRestoration] = true;
            throw;
        }
    }

    private async Task LoadStrict(
        WorkflowExecutionContext context,
        IEnumerable<string>? excludeTags
    )
    {
        if (context.Properties.ContainsKey("Orux:Values"))
            throw new InvalidDataException(
                "Incompatible development value state; explicit reset required."
            );
        List<(ActivityExecutionContext Owner, WorkflowDesign Graph)> owners = [];
        foreach (ActivityExecutionContext owner in context.ActivityExecutionContexts.Where(
            c => c.Properties.ContainsKey(WorkflowValues.Format)
                || context.ServiceProvider.GetService<Catalog>() != null
                && c.Activity is Elsa.Workflows.Activities.Flowchart.Activities.Flowchart
                && c.Activity.Id == "root"
        ))
        {
            WorkflowDesign graph = context.GetRequiredService<Catalog>().DesignFor(
                context.GetRequiredService<IBlockState>().BlockVersion(context.Id)
            ) ?? throw new InvalidDataException("Pinned workflow contract is unavailable.");
            WorkflowValues.ValidateRestored(owner, graph);
            owners.Add((owner, graph));
        }
        string[] excluded = (excludeTags ?? []).ToArray();
        await native.LoadVariablesAsync(context, excluded.Append(OperationalStorageDriver.Tag));
        if (excluded.Contains(OperationalStorageDriver.Tag))
            return;
        IStorageDriver driver = drivers.Get(typeof(OperationalStorageDriver))
            ?? throw new InvalidOperationException("Operational storage driver is unavailable.");
        foreach (ActivityExecutionContext activity in context.ActivityExecutionContexts)
            foreach (Variable variable in activity.Variables.Where(
                v => v.StorageDriverType == typeof(OperationalStorageDriver)
            ))
            {
                object? value = await driver.ReadAsync(
                    variable.Id,
                    new(activity, variable, context.CancellationToken)
                );
                // No ObjectConverter or permissive CLR conversion at this boundary.
                MemoryRegister register = activity.ExpressionExecutionContext.Memory;
                if (!register.TryGetBlock(variable.Id, out MemoryBlock? block))
                    block = register.Declare(variable);
                block.Value = value;
            }
        foreach ((ActivityExecutionContext owner, WorkflowDesign graph) in owners)
            WorkflowValues.ValidateContinuations(owner, graph);
    }

    /// <inheritdoc />
    public async Task SaveVariablesAsync(WorkflowExecutionContext context)
    {
        if (context.TransientProperties.ContainsKey(FailedRestoration))
            throw new InvalidDataException("Cannot commit an invalid native value state.");
        try
        {
            await native.SaveVariablesAsync(context);
        }
        catch
        {
            context.TransientProperties[FailedRestoration] = true;
            throw;
        }
    }

    /// <inheritdoc />
    public Task DeleteVariablesAsync(
        ActivityExecutionContext context,
        IEnumerable<string>? includeTags = null
    ) => native.DeleteVariablesAsync(context, includeTags);

    /// <inheritdoc />
    public Task DeleteVariablesAsync(
        WorkflowExecutionContext context,
        IEnumerable<string>? includeTags = null
    ) => native.DeleteVariablesAsync(context, includeTags);
}
