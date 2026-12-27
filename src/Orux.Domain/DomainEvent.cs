namespace Orux.Domain;

/// <summary>Records a fact raised during a domain operation.</summary>
public abstract record DomainEvent;

/// <summary>A new root run has been accepted for execution.</summary>
public sealed record RunAdmitted(string Id, string Version, bool IsBrainActivation) : DomainEvent;

/// <summary>A run has entered cancellation or stopped before execution.</summary>
public sealed record RunCancellation(string Id, string State) : DomainEvent;
