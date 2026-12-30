using Orux.Application.Runs.Commands;
using Orux.Application.Runs.Queries;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Runs;
using Orux.Application.Workflows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Orux.Workflows;

/// <summary>Dispatches runs and reconciles their workflow runtime state.</summary>
public sealed partial class Execution(
    IServiceScopeFactory scopes,
    IHostApplicationLifetime lifetime,
    ICommandBus commands,
    IQueryBus queries,
    IRunWake wake,
    ICheckpoints checkpoints,
    IBlockState blocks,
    IWorkflowInvocations calls,
    Catalog catalog,
    ActiveRunRegistry activeRuns,
    ILogger<Execution> log,
    ExecutionConcurrency concurrency,
    IEnumerable<IExecutionMaintenance> maintenance,
    IEnumerable<ResumeInput> inputs,
    IDiscoveryDispatch? discovery = null) : BackgroundService
{

    private readonly Dictionary<string, ResumeInput> resumeInputs = inputs.ToDictionary(
        i => i.Workflow);

    /// <summary>Gets whether startup reconciliation has completed.</summary>
    public bool Ready { get; private set; }
    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using (IServiceScope startup = scopes.CreateScope())
        {
            await Reconcile(startup.ServiceProvider, stoppingToken);
        }
        int slots = concurrency.Slots;
        Ready = true;
        if (slots == 1 && discovery is { } dispatch)
        {
            await Task.WhenAll(
                Work(true, () => dispatch.NextDiscoveryRun(false), stoppingToken),
                Discovery(dispatch, stoppingToken));
            return;
        }
        await Task.WhenAll(
            Enumerable.Range(0, slots).Select(
                slot => Work(
                    slot == 0,
                    slot == 0 && slots > 1 ? commands.NextForeground : commands.Next,
                    stoppingToken)));
    }

    private async Task Discovery(IDiscoveryDispatch dispatch, CancellationToken token)
    {
        await dispatch.WaitForDiscovery(token);
        await Work(false, () => dispatch.NextDiscoveryRun(true), token);
    }

    private async Task Work(
        bool pollExternal,
        Func<(Run Run, string Prompt)?> claim,
        CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (pollExternal)
                foreach (IExecutionMaintenance task in maintenance)
                    await task.PollAsync(
                                        stoppingToken);
            (Run Run, string Prompt)? work = claim();
            if (work == null)
            {
                await wake.WaitForWork(stoppingToken);
                continue;
            }
            (Run? run, string? prompt) = work.Value;
            if (!await Process(run, prompt, stoppingToken))
                return;
        }
    }

    private async Task<bool> Process(Run run, string prompt, CancellationToken stoppingToken)
    {
        InvocationOrigin origin = queries.TraceParent(run.RunId);
        using System.Diagnostics.Activity? trace = DispatchTrace.Start(origin);
        trace?.SetTag("orux.run.id", run.RunId);
        ActiveRunRegistry.Lease? active = null;
        try
        {
            active = activeRuns.Register(
                run.RunId,
                stoppingToken,
                run.State == "cancelling" ? null : queries.RemainingAge(run),
                interruptible: run.State != "cancelling");
            if (run.State != "cancelling" && queries.IsCancelling(run.RunId))
                return true;
            await DispatchAsync(run, prompt, active.Token);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
        catch (OperationCanceledException) when (active?.Token.IsCancellationRequested == true)
        {
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(
                "Execution {RunId} could not be reconciled ({Category})",
                run.RunId,
                ex.GetType().Name);
            commands.Observe(run, "uncertain");
        }
        finally
        {
            active?.Dispose();
            commands.Release(run.RunId);
        }
        return true;
    }
}

file static class DispatchTrace
{
    internal static System.Diagnostics.Activity? Start(InvocationOrigin origin) =>
        Observability.Source.StartActivity(
            "workflow.dispatch",
            System.Diagnostics.ActivityKind.Internal,
            new ActivityContext(
            ActivityTraceId.CreateFromString(origin.Root),
            origin.Span == null
                ? ActivitySpanId.CreateRandom()
                : ActivitySpanId.CreateFromString(origin.Span),
            ActivityTraceFlags.Recorded));
}
