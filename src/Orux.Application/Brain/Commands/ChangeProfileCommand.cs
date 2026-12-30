namespace Orux.Application.Brain.Commands;

/// <summary>Requests the change profile operation.</summary>
public sealed record ChangeProfileCommand(string Name)
    : ICommand<int>;

internal sealed class ChangeProfileHandler(
    IBrainStore brainStore,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : ISyncCommandHandler<ChangeProfileCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ChangeProfileCommand message, CancellationToken cancellation)
    {
        string name = message.Name;
        BrainConfig config = brainStore.RequireBrain();
        BrainRevision current = config.Active;
        if (Profiles.MatchesProfile(current, name))
            return Result<int>.Success(0);
        BrainRevision next = ledger.PinBrain(current.Workflow, current.Version, name);
        return Result<int>.Success(brainStore.Save(config with { Active = next }));
    }
}
