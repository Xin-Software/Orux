using Orux.Core;
using static Orux.Application.Ledger.LedgerToolOperations;

namespace Orux.Application.Ledger;

/// <summary>Provides brain profiles operations.</summary>
public sealed class BrainProfiles
{
    private readonly IBrainReader brainData;
    private readonly ISessionStateStore sessionData;
    private readonly Catalog Catalog;
    private readonly TaskSessionReader taskSessionReader;

    internal BrainProfiles(
        IBrainReader brainData,
        ISessionStateStore sessionData,
        Catalog Catalog,
        TaskSessionReader taskSessionReader)
    {
        this.brainData = brainData;
        this.sessionData = sessionData;
        this.Catalog = Catalog;
        this.taskSessionReader = taskSessionReader;
    }

    /// <summary>Lists the configured profiles.</summary>
    public BrainProfile[] Profiles() =>
        [Describe("host"), Describe("sandbox"), Describe("none")];

    private BrainProfile Describe(string name) => Describe(Catalog, name);

    private static BrainProfile Describe(Catalog Catalog, string name)
    {
        if (name == "none")
            return new(name, true, "", "", "none", [], "", "");
        if (name is not ("host" or "sandbox"))
            throw new ApiError(422, "invalid_profile");
        if (Catalog.Access.BrainCommands is not { } commands)
            return new(name, false, "", "", "none", [], "Enable local tools.", "");
        BrainProfile profile = commands.Describe(name);
        if (!Catalog.Permits("local", "tool/shell"))
            return profile with { Available = false, Reason = "Policy requires tool/shell." };
        return profile;
    }

    /// <summary>Requires profile.</summary>
    public BrainProfile RequireProfile(string name) => RequireProfile(Catalog, name);

    internal static BrainProfile RequireProfile(Catalog catalog, string name)
    {
        BrainProfile profile = Describe(catalog, name);
        if (!profile.Available)
            throw new ApiError(422, "profile_unavailable: " + profile.Reason);
        return profile;
    }

    internal void CheckEnvironmentRevision(string owner, string environment, string session)
    {
        string? revision =
            sessionData.GetRevisionBySession(session);
        if (environment is ":host" or ":sandbox"
            && RequireProfile(environment[1..]).Revision == revision)
            return;
        if (!Catalog.Discover(owner).Any(
            r => r.Type == "environment" && r.Id == environment && r.Revision == revision))
            throw new ApiError(409, "environment_revision_changed");
    }

    internal string SessionProfile(BrainRevision brain) =>
        sessionData.ReadSessionProfile(brain.SessionId) ?? "none";

    internal string CurrentProfile(BrainRevision brain)
    {
        string name = SessionProfile(brain);
        if (name != "none")
            CheckEnvironmentRevision("local", ":" + name, brain.SessionId);
        return name;
    }

    internal bool MatchesProfile(BrainRevision brain, string name)
    {
        if (SessionProfile(brain) != name)
            return false;
        return name ==
            "none" || RequireProfile(name).Revision ==
                sessionData.GetRevisionBySession(
                                brain.SessionId);
    }

    internal void PinProfile(string session, string name)
    {
        if (name == "none")
            return;
        BrainProfile profile = RequireProfile(name);
        sessionData.PinEnvironment(session, ":" + name, profile.Revision);
    }

    // Only the actual operator activation gets the command bridge. Neither a synchronous
    // descendant nor a task with its own Shell grant can inherit that authority.
    internal string? CommandProfile(string run) =>
        brainData.ReadCommandProfile(run);

    internal EnvironmentAccess ProfileAccess(
        string run,
        (string Session, string Id, string Revision) row,
        CheckoutStatus status)
    {
        string name = row.Id[1..];
        BrainProfile profile = RequireProfile(name);
        if (profile.Revision != row.Revision)
            throw new InvalidOperationException("environment_revision_changed");
        if (CommandProfile(run) != name && !taskSessionReader.ApprovedTaskSession(run, row.Session))
            throw Denied();
        return new(row.Session, row.Id, row.Revision, null, true, status.PotentiallyModified)
        {
            Network = profile.Network,
        };
    }
}
