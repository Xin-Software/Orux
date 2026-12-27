using Orux.Core;

namespace Orux.Application.DocumentCommands;

/// <summary>Requests the define document operation.</summary>
public sealed record DefineDocumentCommand(
    string Owner,
    DocumentDefinition Definition)
    : ICommand<DocumentDefinition>;

internal sealed class DefineDocumentHandler(IDocumentStore ledger)
    : ISyncCommandHandler<DefineDocumentCommand, DocumentDefinition>
{
    /// <inheritdoc />
    public Result<DocumentDefinition> Handle(
        DefineDocumentCommand message,
        CancellationToken cancellation)
    {
        return Result<DocumentDefinition>.Success(
            ledger.AddType(message.Owner, message.Definition));
    }
}
