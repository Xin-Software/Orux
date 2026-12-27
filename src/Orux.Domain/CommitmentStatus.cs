namespace Orux.Domain;

/// <summary>Controls delivery and prediction evaluation for one commitment.</summary>
public sealed record CommitmentStatus(
    string Id,
    string Thread,
    string State,
    bool Expectation,
    bool Prediction,
    bool Observed,
    bool Evaluated)
{
    /// <summary>Expectations require a queued review. They never record a delivery event.</summary>
    public CommitmentDelivery? Deliver(string thread, string expected, string eventId)
    {
        if (Thread != thread || State != expected || State is not ("open" or "queued"))
            return null;
        if (Expectation && State != "queued")
            return null;
        return new(Id, State, Expectation ? "reviewed" : "delivered", Expectation ? null : eventId);
    }

    /// <summary>Checks the vocabulary before looking up a prediction.</summary>
    public static bool ValidOutcome(string outcome) => outcome is "confirmed" or "contradicted";

    /// <summary>Only observed predictions can receive a single evaluation.</summary>
    public bool CanEvaluate => State != "released" && Prediction && Observed && !Evaluated;
}

/// <summary>Describes a conditional transition from the observed commitment state.</summary>
public sealed record CommitmentDelivery(string Id, string Previous, string State, string? Event);
