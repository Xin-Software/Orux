using Orux.Core;

namespace Orux.Application.Brain;

internal static class BrainSettingsReader
{
    internal static BrainConfig RequireBrain(this IBrainReader reader) =>
        reader.Config() ?? throw new ApiError(409, "brain_not_configured");
}
