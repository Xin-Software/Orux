using Orux.Core;

namespace Orux.Application.BrainCommands;

/// <summary>Requests the configure brain operation.</summary>
public sealed record ConfigureBrainCommand(
    BrainSettings Settings,
    string Workflow,
    string Version,
    string Profile,
    (string Workflow, string Version)? Discovery)
    : ICommand<int>;

internal sealed class ConfigureBrainHandler(
    BrainStore brainStore,
    LedgerStorage writer,
    DiscoveryCycle Discovery,
    LedgerRunLifecycle Runs,
    BrainConfiguration ledger)
    : ICommandHandler<ConfigureBrainCommand, int>
{
    /// <inheritdoc />
    public Result<int> Handle(ConfigureBrainCommand message, CancellationToken cancellation)
    {
        if (brainStore.Config() != null)
            throw new ApiError(409, "brain_already_configured");
        BrainRevision original = ledger.PinBrain(
            message.Workflow,
            message.Version,
            message.Profile);
        brainStore.BrainInstall.DeleteConfigureBrain();
        int saved = brainStore.StoreBrain(new(message.Settings, original, original));
        if (message.Discovery is { } learning)
        {
            Discovery.SaveDiscovery(
                learning.Workflow,
                learning.Version,
                -1,
                null,
                paused: false);
            writer.AfterCommit(() => Runs.discoveryReady.TrySetResult());
        }
        return Result<int>.Success(saved);
    }
}
