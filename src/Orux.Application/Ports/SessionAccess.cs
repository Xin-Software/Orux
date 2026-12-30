namespace Orux.Application.Ports;

/// <summary>Reads session state and agent checkpoints.</summary>
public interface ISessionQueries
{
    /// <summary>Indicates whether the run can use the given model alias.</summary>
    bool AllowsModel(string run, string alias);

    /// <summary>Gets the default session identifier for the owner.</summary>
    string? Default(string owner);

    /// <summary>Lists sessions owned by the caller.</summary>
    List<RunSession> Sessions(string owner);

    /// <summary>Gets a session owned by the caller.</summary>
    RunSession Session(string owner, string id);

    /// <summary>Loads a checkpoint with the expected model binding.</summary>
    string? Checkpoint(string run, string activity, string binding);
}

/// <summary>Creates sessions and stages checkpoints.</summary>
public interface ISessionCommands
{
    /// <summary>Creates a session for a workflow or a selected draft.</summary>
    RunSession CreateSession(
        string owner,
        string workflow,
        string? draftVersion = null,
        string? workspaceId = null,
        string? environmentId = null);

    /// <summary>Stages a checkpoint for the activity and its model binding.</summary>
    void StageCheckpoint(string run, string activity, string binding, string value);
}
