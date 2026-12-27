using static Orux.Application.Ledger.BrainConfiguration;
using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the change profile operation.</summary>
public sealed record ChangeProfileCommand(string Name)
    : ICommand<int>;

internal sealed class ChangeProfileHandler(
    BrainStore brainStore,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : ICommandHandler<ChangeProfileCommand, int>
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
        return Result<int>.Success(brainStore.StoreBrain(config with { Active = next }));
    }
}
