using System.Text.Json;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the reserve brain setup operation.</summary>
public sealed record ReserveBrainSetupCommand(
    string Id,
    JsonElement Design)
    : ICommand<WorkflowDraft?>;

internal sealed class ReserveBrainSetupHandler(
    BrainStore brainStore,
    IWorkflowDefinitions Definitions,
    Catalog Catalog)
    : ICommandHandler<ReserveBrainSetupCommand, WorkflowDraft?>
{
    /// <inheritdoc />
    public Result<WorkflowDraft?> Handle(
        ReserveBrainSetupCommand message,
        CancellationToken cancellation)
    {
        if (brainStore.Config() != null)
            throw new ApiError(409, "brain_already_configured");
        WorkflowDraft? draft = Definitions.Draft(message.Id);
        string? active = Catalog.Active.GetValueOrDefault(message.Id);
        if (draft == null && active == null)
        {
            brainStore.BrainInstall.InsertReserveBrainSetup();
            return Result<WorkflowDraft?>.Success(null);
        }
        if (draft == null || draft.Basis != active
            || brainStore.BrainInstall.ReadReserveBrainSetup() == null)
            throw new ApiError(409, "brain_workflow_exists");
        if (!JsonElement.DeepEquals(draft.Design, message.Design))
            throw new ApiError(409, "brain_workflow_exists");
        return Result<WorkflowDraft?>.Success(draft);
    }
}
