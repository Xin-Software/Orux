using Orux.Core;

namespace Orux.Persistence.Sqlite;

public sealed partial class RunStore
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
        writer.Scalar(
            "SELECT substr(environment,2) FROM session_environments WHERE session=$0",
            brain.SessionId
        ) as string ?? "none";

    private string CurrentProfile(BrainRevision brain)
    {
        string name = SessionProfile(brain);
        if (name != "none")
            CheckEnvironmentRevision("local", ":" + name, brain.SessionId);
        return name;
    }

    private bool MatchesProfile(BrainRevision brain, string name)
    {
        if (SessionProfile(brain) != name)
            return false;
        return name == "none" || RequireProfile(name).Revision == writer.Scalar(
            "SELECT revision FROM session_environments WHERE session=$0",
            brain.SessionId
        ) as string;
    }

    private void PinProfile(string session, string name)
    {
        if (name == "none")
            return;
        BrainProfile profile = RequireProfile(name);
        writer.Exec(
            "INSERT INTO session_environments VALUES($0,$1,$2)",
            session,
            ":" + name,
            profile.Revision
        );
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
            }
        );

    // Only the actual operator activation gets the command bridge. Neither a synchronous
    // descendant nor a task with its own Shell grant can inherit that authority.
    private string? CommandProfile(string run) =>
        writer.Scalar(
            """
            SELECT substr(e.environment,2) FROM brain_inbox b JOIN runs r ON r.id=b.run
            JOIN session_environments e ON e.session=r.session
            WHERE b.run=$0 AND b.state='running' AND instr(b.event,' ')=0
            """,
            run
        ) as string;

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

    private EnvironmentAccess ProfileAccess(
        string run,
        (string Session, string Id, string Revision) row,
        CheckoutStatus status,
        bool record
    )
    {
        string name = row.Id[1..];
        BrainProfile profile = RequireProfile(name);
        if (profile.Revision != row.Revision)
            throw new InvalidOperationException("environment_revision_changed");
        if (CommandProfile(run) != name && !ApprovedTaskSession(run, row.Session))
            throw Denied();
        if (record)
            writer.Write(
                () =>
                {
                    WriteResolution(run, new("environment", row.Id, 1, row.Revision, name));
                    return 0;
                }
            );
        return new(row.Session, row.Id, row.Revision, null, true, status.PotentiallyModified)
        {
            Network = profile.Network,
        };
    }
}
