using Orux.Core;

namespace Orux.Application.SessionQueries;

internal sealed record AssignedContractsQuery(string Run)
    : IQuery<object>;

internal sealed class AssignedContractsHandler(
    IExecutionReader executionReader,
    Catalog Catalog,
    ResourceAccessReader resources)
    : ISyncQueryHandler<AssignedContractsQuery, object>
{
    /// <inheritdoc />
    public Result<object> Handle(AssignedContractsQuery message, CancellationToken cancellation)
    {
        string run = message.Run;
        (string Run, string Block, string Visit)? block = Catalog.CurrentBlock.Value;
        if (block?.Run != run)
            return Result<object>.Success(Array.Empty<object>());
        WorkflowDesign? design = Catalog.DesignFor(
            executionReader.GetVersionById(run));
        var contracts = new List<object>();
        WorkflowRow? row = design?.Rows.SingleOrDefault(r => r.Id == block.Value.Block);
        if (row == null)
            return Result<object>.Success(contracts);
        foreach (string key in row.Tools ?? [])
            if (Catalog.TryCallable(key, out CallableWorkflow? callable))
            {
                resources.Read(new(run, "workflow", callable.Name));
                contracts.Add(
                    new
                    {
                        callable.Name,
                        callable.Description,
                        input = row.CallableParameters(key, callable.Input),
                        callable.Outcomes,
                    });
            }
        return Result<object>.Success(contracts);
    }
}
