using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ProcedureCommands;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainConfiguration(
    SqliteWriteContext writer,
    Catalog Catalog,
    IWorkflowDefinitions Definitions,
    DiscoveryCommands Discovery,
    RunCommands Runs,
    SessionCommands Sessions,
    BrainPolicy Policy,
    BrainProfiles Profiles)
{
    internal sealed record BrainConfig(
        BrainSettings Settings,
        BrainRevision Active,
        BrainRevision Default,
        BrainRevision? Previous = null,
        bool Enabled = true,
        int Failures = 0,
        ProcedureBinding? Procedures = null);

    internal WorkflowDraft? ReserveBrainSetup(string id, JsonElement design) =>
        writer.Write(
            () =>
            {
                if (writer.Brain.Config() != null)
                    throw new ApiError(409, "brain_already_configured");
                WorkflowDraft? draft = Definitions.Draft(id);
                string? active = Catalog.Active.GetValueOrDefault(id);
                if (draft == null && active == null)
                {
                    writer.Brain.BrainInstall.InsertReserveBrainSetup();
                    return null;
                }
                if (draft == null || draft.Basis != active
                    || writer.Brain.BrainInstall.ReadReserveBrainSetup() == null)
                    throw new ApiError(409, "brain_workflow_exists");
                if (!JsonElement.DeepEquals(draft.Design, design))
                    throw new ApiError(409, "brain_workflow_exists");
                return draft;
            });

    internal bool BrainInstalled()
    {
        lock (writer.Sync)
            return writer.Brain.Config() != null;
    }

    internal WorkflowDraft? LibraryDraft(string id)
    {
        lock (writer.Sync)
            return Definitions.Draft(id);
    }

    internal BrainSettings InstalledSettings()
    {
        lock (writer.Sync)
            return writer.Brain.RequireBrain().Settings;
    }

    internal object BrainStatus()
    {
        lock (writer.Sync)
        {
            if (writer.Brain.Config() is not { } config)
                return new { configured = false, enabled = false };
            return new
            {
                configured = true,
                profile = Profiles.SessionProfile(config.Active),
                config.Enabled,
                config.Settings.Identity,
                config.Settings.Instructions,
                config.Settings.HistoryLimit,
                config.Settings.RecallLimit,
                config.Settings.Model,
                config.Settings.Provider,
                config.Active.Workflow,
                config.Active.Version,
                previousVersion = config.Previous?.Version,
                defaultVersion = config.Default.Version,
                config.Failures,
                conversations =
                    writer.Brain.BrainInbox.BrainStatus()
                        .Select(r => new { conversationId = r.Thread, title = r.Message }).ToList(),
            };
        }
    }

    internal BrainRevision PinBrain(string workflow, string version, string profile)
    {
        if (!Catalog.IsPublished(workflow, version)
            || Catalog.DesignFor(version) is not { } design
            || design.Id != workflow)
            throw new ApiError(422, "incompatible_brain");
        if (design.Callable is not { Outcomes: [var outcome] } contract
            || !StringSchema(contract.Input.Contract)
            || !StringSchema(outcome.Schema)
            || !Policy.CoordinatorAllowed(design, []))
            throw new ApiError(422, "incompatible_brain");
        RunSession session = Sessions.NewSession("local", workflow, version, null, null);
        Profiles.PinProfile(session.SessionId, profile);
        writer.Session.Sessions.MarkBrainSession(session.SessionId);
        return new(workflow, version, session.SessionId);
    }

    private static bool StringSchema(JsonElement? schema) =>
        schema is { ValueKind: JsonValueKind.Object } value
            && value.TryGetProperty("type", out JsonElement type) && type.GetString() == "string";

    internal void ChangeProfile(string name) =>
        writer.Write(
            () =>
            {
                BrainConfig config = writer.Brain.RequireBrain();
                BrainRevision current = config.Active;
                if (Profiles.MatchesProfile(current, name))
                    return 0;
                BrainRevision next = PinBrain(current.Workflow, current.Version, name);
                return writer.Brain.StoreBrain(config with { Active = next });
            });

    internal void ConfigureBrain(
        BrainSettings settings,
        string workflow,
        string version,
        string profile,
        (string Workflow, string Version)? discovery = null) =>
        writer.Write(
            () =>
            {
                if (writer.Brain.Config() != null)
                    throw new ApiError(409, "brain_already_configured");
                BrainRevision original = PinBrain(workflow, version, profile);
                writer.Brain.BrainInstall.DeleteConfigureBrain();
                int saved = writer.Brain.StoreBrain(new(settings, original, original));
                if (discovery is { } learning)
                {
                    Discovery.SaveDiscovery(
                        learning.Workflow,
                        learning.Version,
                        -1,
                        null,
                        paused: false);
                    writer.AfterCommit(() => Runs.discoveryReady.TrySetResult());
                }
                return saved;
            });

    private BrainRevision LastWorking(BrainConfig config)
    {
        if (writer.Brain.BrainInbox.ReadLastWorking(config.Active.SessionId) != null)
            return config.Active;
        return config.Previous ?? config.Default;
    }

    internal void ActivateBrain(string workflow, string version) =>
        writer.Write(
            () =>
            {
                BrainConfig config = writer.Brain.RequireBrain();
                BrainRevision active =
                    PinBrain(workflow, version, Profiles.CurrentProfile(config.Active));
                return writer.Brain.StoreBrain(
                    config with
                    {
                        Active = active,
                        Previous = LastWorking(config),
                        Enabled = true,
                        Failures = 0,
                    });
            });

    internal void DisableBrain() =>
        writer.Write(() =>
            writer.Brain.StoreBrain(writer.Brain.RequireBrain() with { Enabled = false }));

    internal void RestoreBrain(string target) =>
        writer.Write(
            () =>
            {
                BrainConfig config = writer.Brain.RequireBrain();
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
                    revision = PinBrain(revision.Workflow, revision.Version, name);
                return writer.Brain.StoreBrain(
                    config with { Active = revision, Enabled = true, Failures = 0 });
            });
}
