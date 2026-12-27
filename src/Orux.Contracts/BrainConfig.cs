namespace Orux.Contracts;

/// <summary>Identifies a procedure grant and its workflow revision.</summary>
public sealed record ProcedureBinding(string Version, string GrantId);

/// <summary>Describes the coordinator revisions and current operating state.</summary>
public sealed record BrainConfig(
    BrainSettings Settings,
    BrainRevision Active,
    BrainRevision Default,
    BrainRevision? Previous = null,
    bool Enabled = true,
    int Failures = 0,
    ProcedureBinding? Procedures = null);
