namespace Orux.Domain.Runs;

/// <summary>Evaluates root admission against a consistent snapshot of the ledger.</summary>
public readonly record struct RunCapacity(long Active, long Retained)
{
    /// <summary>Gets the first limit that prevents admission, if any.</summary>
    public string? Rejection => this switch
    {
        { Active: >= 256 } => "capacity",
        { Retained: >= 10000 } => "retained_run_capacity",
        _ => null,
    };
}
