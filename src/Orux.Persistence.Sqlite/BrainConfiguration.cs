using static Orux.Persistence.Sqlite.BrainConfiguration;
using Orux.Application;
using System.Text.Json;
using Orux.Core;
using static Orux.Persistence.Sqlite.ProcedureAuthority;

namespace Orux.Persistence.Sqlite;

internal sealed class BrainConfiguration(
    SqliteWriteContext writer,
    Catalog Catalog,
    SqliteSessions Sessions,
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

    internal BrainRevision LastWorking(BrainConfig config)
    {
        if (writer.Brain.BrainInbox.ReadLastWorking(config.Active.SessionId) != null)
            return config.Active;
        return config.Previous ?? config.Default;
    }
}

internal sealed record ReserveBrainSetupCommand(
    string Id,
    JsonElement Design)
    : ICommand<WorkflowDraft?>;

internal sealed class ReserveBrainSetupHandler(
    SqliteWriteContext writer,
    IWorkflowDefinitions Definitions,
    Catalog Catalog)
    : CommandHandler<ReserveBrainSetupCommand, WorkflowDraft?>
{
    /// <inheritdoc />
    protected override WorkflowDraft? Execute(ReserveBrainSetupCommand message)
    {
        if (writer.Brain.Config() != null)
            throw new ApiError(409, "brain_already_configured");
        WorkflowDraft? draft = Definitions.Draft(message.Id);
        string? active = Catalog.Active.GetValueOrDefault(message.Id);
        if (draft == null && active == null)
        {
            writer.Brain.BrainInstall.InsertReserveBrainSetup();
            return null;
        }
        if (draft == null || draft.Basis != active
            || writer.Brain.BrainInstall.ReadReserveBrainSetup() == null)
            throw new ApiError(409, "brain_workflow_exists");
        if (!JsonElement.DeepEquals(draft.Design, message.Design))
            throw new ApiError(409, "brain_workflow_exists");
        return draft;
    }
}

internal sealed record BrainInstalledQuery()
    : IQuery<bool>;

internal sealed class BrainInstalledHandler(SqliteWriteContext writer)
    : QueryHandler<BrainInstalledQuery, bool>
{
    /// <inheritdoc />
    protected override bool Execute(BrainInstalledQuery message)
    {
        lock (writer.Sync)
            return writer.Brain.Config() != null;
    }
}

internal sealed record LibraryDraftQuery(string Id)
    : IQuery<WorkflowDraft?>;

internal sealed class LibraryDraftHandler(
    SqliteWriteContext writer,
    IWorkflowDefinitions Definitions)
    : QueryHandler<LibraryDraftQuery, WorkflowDraft?>
{
    /// <inheritdoc />
    protected override WorkflowDraft? Execute(LibraryDraftQuery message)
    {
        string id = message.Id;
        lock (writer.Sync)
            return Definitions.Draft(id);
    }
}

internal sealed record InstalledSettingsQuery()
    : IQuery<BrainSettings>;

internal sealed class InstalledSettingsHandler(SqliteWriteContext writer)
    : QueryHandler<InstalledSettingsQuery, BrainSettings>
{
    /// <inheritdoc />
    protected override BrainSettings Execute(InstalledSettingsQuery message)
    {
        lock (writer.Sync)
            return writer.Brain.RequireBrain().Settings;
    }
}

internal sealed record BrainStatusQuery()
    : IQuery<object>;

internal sealed class BrainStatusHandler(
    SqliteWriteContext writer,
    BrainProfiles Profiles)
    : QueryHandler<BrainStatusQuery, object>
{
    /// <inheritdoc />
    protected override object Execute(BrainStatusQuery message)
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
}

internal sealed record ChangeProfileCommand(string Name)
    : ICommand<int>;

internal sealed class ChangeProfileHandler(
    SqliteWriteContext writer,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : CommandHandler<ChangeProfileCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ChangeProfileCommand message)
    {
        string name = message.Name;
        BrainConfig config = writer.Brain.RequireBrain();
        BrainRevision current = config.Active;
        if (Profiles.MatchesProfile(current, name))
            return 0;
        BrainRevision next = ledger.PinBrain(current.Workflow, current.Version, name);
        return writer.Brain.StoreBrain(config with { Active = next });
    }
}

internal sealed record ConfigureBrainCommand(
    BrainSettings Settings,
    string Workflow,
    string Version,
    string Profile,
    (string Workflow, string Version)? Discovery)
    : ICommand<int>;

internal sealed class ConfigureBrainHandler(
    SqliteWriteContext writer,
    DiscoveryCycle Discovery,
    SqliteRunLifecycle Runs,
    BrainConfiguration ledger)
    : CommandHandler<ConfigureBrainCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ConfigureBrainCommand message)
    {
        if (writer.Brain.Config() != null)
            throw new ApiError(409, "brain_already_configured");
        BrainRevision original = ledger.PinBrain(
            message.Workflow,
            message.Version,
            message.Profile);
        writer.Brain.BrainInstall.DeleteConfigureBrain();
        int saved = writer.Brain.StoreBrain(new(message.Settings, original, original));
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
        return saved;
    }
}

internal sealed record ActivateBrainCommand(
    string Workflow,
    string Version)
    : ICommand<int>;

internal sealed class ActivateBrainHandler(
    SqliteWriteContext writer,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : CommandHandler<ActivateBrainCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(ActivateBrainCommand message)
    {
        BrainConfig config = writer.Brain.RequireBrain();
        BrainRevision active =
            ledger.PinBrain(
                message.Workflow,
                message.Version,
                Profiles.CurrentProfile(config.Active));
        return writer.Brain.StoreBrain(
            config with
            {
                Active = active,
                Previous = ledger.LastWorking(config),
                Enabled = true,
                Failures = 0,
            });
    }
}

internal sealed record DisableBrainCommand()
    : ICommand<int>;

internal sealed class DisableBrainHandler(SqliteWriteContext writer)
    : CommandHandler<DisableBrainCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(DisableBrainCommand message)
    {
        return writer.Brain.StoreBrain(writer.Brain.RequireBrain() with { Enabled = false });
    }
}

internal sealed record RestoreBrainCommand(string Target)
    : ICommand<int>;

internal sealed class RestoreBrainHandler(
    SqliteWriteContext writer,
    Catalog Catalog,
    BrainProfiles Profiles,
    BrainConfiguration ledger)
    : CommandHandler<RestoreBrainCommand, int>
{
    /// <inheritdoc />
    protected override int Execute(RestoreBrainCommand message)
    {
        string target = message.Target;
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
            revision = ledger.PinBrain(revision.Workflow, revision.Version, name);
        return writer.Brain.StoreBrain(
            config with { Active = revision, Enabled = true, Failures = 0 });
    }
}
