using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the restore brain operation.</summary>
public sealed record RestoreBrainCommand(string Target)
    : ICommand<int>;

internal sealed class RestoreBrainHandler(
    IBrainStore brainStore,
    Catalog Catalog,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : ISyncCommandHandler<RestoreBrainCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(RestoreBrainCommand message, CancellationToken cancellation)
    {
        string target = message.Target;
        BrainConfig config = brainStore.RequireBrain();
        BrainRevision revision = target switch
        {
            "previous" => config.Previous ?? throw new ApiError(409, "no_previous_brain"),
            "default" => config.Default,
            "current" => config.Active,
            _ => throw new ApiError(422, "invalid_target"),
        };
        if (!Catalog.Known(revision.Version))
            throw new ApiError(409, "brain_unavailable");
        string name = Profiles.CurrentProfile(config.Active);
        if (!Profiles.MatchesProfile(revision, name))
            revision = ledger.PinBrain(revision.Workflow, revision.Version, name);
        return Result<int>.Success(brainStore.Save(
            config with
            {
                Active = revision,
                Enabled = BrainHealth.Activated.Enabled,
                Failures = BrainHealth.Activated.Failures,
            }));
    }
}
