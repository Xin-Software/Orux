using static Orux.Application.Ledger.MemoryRecallIndex;
using Orux.Core;

namespace Orux.Application.MemoryCommands;

/// <summary>Requests the associate operation.</summary>
public sealed record AssociateCommand(
    string Newer,
    string Older,
    string Kind,
    bool Active)
    : ICommand<object>;

internal sealed class AssociateHandler(
    RelationshipTables relationshipTables,
    GrantAuthority Access)
    : ICommandHandler<AssociateCommand, object>
{
    /// <inheritdoc />
    public Result<object> Handle(AssociateCommand message, CancellationToken cancellation)
    {
        string newer = message.Newer;
        string older = message.Older;
        string kind = message.Kind;
        bool active = message.Active;
        if (!RelationshipKind(kind))
            throw new ApiError(422, "invalid_relationship");
        int count = relationshipTables.ExchangeLinks.InsertAssociate(
                        newer,
                        older,
                        kind,
                        active);
        if (count != 1)
            throw new ApiError(422, "invalid_relationship");
        Access.Audit(null, "brain/associate", newer);
        return Result<object>.Success(new { newer, older, kind, active });
    }
}
