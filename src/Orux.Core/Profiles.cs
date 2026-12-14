using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Core;

/// <summary>Defines a reusable model, skill, and instruction selection for an agent.</summary>
/// <param name="Id">The profile identifier.</param>
/// <param name="Model">The model resource to use.</param>
/// <param name="Skill">The optional skill identifier.</param>
/// <param name="Instructions">The optional agent instructions.</param>
public sealed record AgentProfile(string Id, string Model, string? Skill, string? Instructions);

/// <summary>Loads and resolves configured agent profiles.</summary>
public sealed class Profiles
{
    private readonly Dictionary<string, (AgentProfile Profile, Resource Resource)> entries = new();

    /// <summary>Loads agent profiles from the optional configuration file.</summary>
    public Profiles(string? config, Skills skills, Catalog catalog)
    {
        if (config == null)
            return;
        AgentProfile[] values = JsonSerializer.Deserialize<AgentProfile[]>(
            Skills.ReadFile(config, 16384),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
            }
        ) ?? throw new InvalidDataException("Missing profiles");
        if (values.Length > 32)
            throw new InvalidDataException("Too many profiles");
        foreach (AgentProfile profile in values)
        {
            bool invalidId = string.IsNullOrEmpty(profile.Id) || profile.Id.Length > 64
                || !profile.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
            if (invalidId
                || !catalog.Resources.Any(r => r.Type == "model" && r.Id == profile.Model)
                || profile.Instructions?.Length > 2048)
                throw new InvalidDataException("Invalid agent profile");
            if (profile.Skill != null)
                skills.Read(profile.Skill);
            string revision = Convert.ToHexStringLower(
                SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(profile))
            );
            var resource = new Resource(
                "agent-profile",
                profile.Id,
                1,
                revision,
                "Reusable model, instructions and skill selection"
            );
            entries.Add(profile.Id, (profile, resource));
            catalog.AddResource(resource);
        }
    }

    /// <summary>Returns a profile and its resource by profile identifier.</summary>
    public (AgentProfile Profile, Resource Resource) Resolve(string id) =>
        entries.TryGetValue(id, out (AgentProfile Profile, Resource Resource) value)
            ? value
            : throw new ApiError(422, "unknown_profile");
}
