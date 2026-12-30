using System.Text.Json;
using Orux.Core;

namespace Orux.Application.RunQueries;

/// <summary>Reads interactions.</summary>
public sealed record InteractionsQuery(
    string Owner,
    string? Id,
    string? Run)
    : IQuery<List<Decision>>;

internal sealed class InteractionsHandler(
    InteractionReader reader)
    : ISyncQueryHandler<InteractionsQuery, List<Decision>>
{
    /// <inheritdoc />
    public Result<List<Decision>> Handle(InteractionsQuery message, CancellationToken cancellation)
    {
        return Result<List<Decision>>.Success(reader.Questions(
            message.Owner,
            message.Id,
            message.Run).OrderByDescending(
                i => i.State == "pending").ThenBy(
                    i => i.CreatedAt).ToList());
    }
}

internal sealed class InteractionReader(IExecutionReader execution, Catalog catalog)
{
    internal List<Decision> Questions(string owner, string? id, string? run) =>
        execution.Questions(owner, id, run).Select(r => new Decision(
            r.Id,
            r.Run,
            r.State == "pending" ? 1 : 2,
            r.State,
            r.Answer,
            r.Expires,
            r.Kind,
            r.Description,
            r.Created)
        {
            SessionId = r.Session,
            ResponseOmitted = r.ResponseOmitted,
            ResponseSchema =
            r.Kind == "text"
            ? catalog
                .DesignFor(r.Version)
                ?.Rows.SingleOrDefault(x => x.Id == r.Block)
                ?.ResponseSchema
            : null,
            OptionDescriptors =
            r.Kind == "choice" && catalog.UsesTypedData(r.Version)
            ? catalog
                .DesignFor(r.Version)
                ?.Rows.SingleOrDefault(x => x.Id == r.Block)
                ?.Routes.Where(e => e.Id is not ("failed" or "operational"))
                .Select(e => new DecisionOption(e.Id, e.Label))
                .ToArray()
            : null,
            Question = r.Title,
            Choices = JsonSerializer.Deserialize<string[]>(r.Options),
        }).ToList();
}
