using Orux.Core;
using static Orux.Persistence.Sqlite.ToolCommands;

namespace Orux.Persistence.Sqlite;

internal sealed partial class BrainOperations
{
    internal BrainProfile[] Profiles() =>
        [Describe("host"), Describe("sandbox"), Describe("none")];

    private BrainProfile Describe(string name)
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

    internal BrainProfile RequireProfile(string name)
    {
        BrainProfile profile = Describe(name);
        if (!profile.Available)
            throw new ApiError(422, "profile_unavailable: " + profile.Reason);
        return profile;
    }

    private string SessionProfile(BrainRevision brain) =>
        writer.Session.Sessions.ReadSessionProfile(brain.SessionId) as string ?? "none";

    internal string CurrentProfile(BrainRevision brain)
    {
        string name = SessionProfile(brain);
        if (name != "none")
            Runs.CheckEnvironmentRevision("local", ":" + name, brain.SessionId);
        return name;
    }

    private bool MatchesProfile(BrainRevision brain, string name)
    {
        if (SessionProfile(brain) != name)
            return false;
        return name ==
            "none" || RequireProfile(name).Revision ==
                writer.Session.Sessions.GetRevisionBySession(
                                brain.SessionId) as string;
    }

    internal void PinProfile(string session, string name)
    {
        if (name == "none")
            return;
        BrainProfile profile = RequireProfile(name);
        writer.Session.Sessions.PinEnvironment(session, ":" + name, profile.Revision);
    }

    internal void ChangeProfile(string name) =>
        writer.Write(
            () =>
            {
                BrainConfig config = RequireBrain();
                BrainRevision current = config.Active;
                if (MatchesProfile(current, name))
                    return 0;
                BrainRevision next = PinBrain(current.Workflow, current.Version, name);
                return StoreBrain(config with { Active = next });
            });

    // Only the actual operator activation gets the command bridge. Neither a synchronous
    // descendant nor a task with its own Shell grant can inherit that authority.
    internal string? CommandProfile(string run) =>
        writer.Brain.BrainInbox.ReadCommandProfile(run) as string;

    IRegisteredTool? IBrainGuidance.ShellFor(string run)
    {
        lock (writer.Sync)
        {
            if (CommandProfile(run) is not { } name)
                return null;
            RequireProfile(name);
            return Catalog.Access.BrainCommands!.Shell(name);
        }
    }

    internal EnvironmentAccess ProfileAccess(
        string run,
        (string Session, string Id, string Revision) row,
        CheckoutStatus status,
        bool record)
    {
        string name = row.Id[1..];
        BrainProfile profile = RequireProfile(name);
        if (profile.Revision != row.Revision)
            throw new InvalidOperationException("environment_revision_changed");
        if (CommandProfile(run) != name && !Calls.ApprovedTaskSession(run, row.Session))
            throw Denied();
        if (record)
            writer.Write(
                () =>
                {
                    Tools.WriteResolution(run, new("environment", row.Id, 1, row.Revision, name));
                    return 0;
                });
        return new(row.Session, row.Id, row.Revision, null, true, status.PotentiallyModified)
        {
            Network = profile.Network,
        };
    }
}
