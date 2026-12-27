namespace Orux.Contracts.Projections;

/// <summary>Projects execution pressure data from attempts.</summary>
public sealed class ExecutionPressureProjection
{
    /// <summary>Gets the block.</summary>
    public string? Block { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the tools.</summary>
    public string Tools { get; init; } = null!;
    /// <summary>Gets the count.</summary>
    public int Count { get; init; }
}

/// <summary>Projects model invocations data from attempts.</summary>
public sealed class ModelInvocationsProjection
{
    /// <summary>Gets the visit.</summary>
    public string? Visit { get; init; }
    /// <summary>Gets the block.</summary>
    public string? Block { get; init; }
    /// <summary>Gets the settled.</summary>
    public string? Settled { get; init; }
    /// <summary>Gets the provider.</summary>
    public string? Provider { get; init; }
    /// <summary>Gets the model.</summary>
    public string? Model { get; init; }
    /// <summary>Gets the input.</summary>
    public long? Input { get; init; }
    /// <summary>Gets the output.</summary>
    public long? Output { get; init; }
    /// <summary>Gets the cached.</summary>
    public long? Cached { get; init; }
    /// <summary>Gets the reasoning.</summary>
    public long? Reasoning { get; init; }
    /// <summary>Gets the finish.</summary>
    public string? Finish { get; init; }
    /// <summary>Gets the availability.</summary>
    public string? Availability { get; init; }
    /// <summary>Gets the output availability.</summary>
    public string? OutputAvailability { get; init; }
    /// <summary>Gets the source.</summary>
    public string? Source { get; init; }
    /// <summary>Gets the price.</summary>
    public string? Price { get; init; }
    /// <summary>Gets the brief.</summary>
    public long? Brief { get; init; }
    /// <summary>Gets the extended.</summary>
    public long? Extended { get; init; }
    /// <summary>Gets the duration.</summary>
    public double? Duration { get; init; }
    /// <summary>Gets the previous.</summary>
    public string? Previous { get; init; }
    /// <summary>Gets the report.</summary>
    public string? Report { get; init; }
    /// <summary>Gets the total.</summary>
    public long? Total { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the started.</summary>
    public string Started { get; init; } = null!;
    /// <summary>Gets the input cap.</summary>
    public long InputCap { get; init; }
    /// <summary>Gets the output cap.</summary>
    public long OutputCap { get; init; }
    /// <summary>Gets the section.</summary>
    public string Section { get; init; } = null!;
    /// <summary>Gets the bytes.</summary>
    public long Bytes { get; init; }
}

/// <summary>Projects charges data from attempts.</summary>
public sealed class ChargesProjection
{
    /// <summary>Gets the stimulus.</summary>
    public string? Stimulus { get; init; }
    /// <summary>Gets the tokens.</summary>
    public long? Tokens { get; init; }
    /// <summary>Gets the gbp nano.</summary>
    public long? GbpNano { get; init; }
    /// <summary>Gets the provider.</summary>
    public string? Provider { get; init; }
    /// <summary>Gets the model.</summary>
    public string? Model { get; init; }
    /// <summary>Gets the price.</summary>
    public string? Price { get; init; }
    /// <summary>Gets the input.</summary>
    public long? Input { get; init; }
    /// <summary>Gets the output.</summary>
    public long? Output { get; init; }
    /// <summary>Gets the verified input.</summary>
    public long? VerifiedInput { get; init; }
    /// <summary>Gets the verified output.</summary>
    public long? VerifiedOutput { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the run.</summary>
    public string Run { get; init; } = null!;
    /// <summary>Gets the period.</summary>
    public long Period { get; init; }
    /// <summary>Gets the ri.</summary>
    public long Ri { get; init; }
    /// <summary>Gets the ro.</summary>
    public long Ro { get; init; }
    /// <summary>Gets the input cap.</summary>
    public long InputCap { get; init; }
    /// <summary>Gets the output cap.</summary>
    public long OutputCap { get; init; }
    /// <summary>Gets the billing state.</summary>
    public string BillingState { get; init; } = null!;
}

/// <summary>Projects cumulative progress data from attempts.</summary>
public sealed class CumulativeProgressProjection
{
    /// <summary>Gets the activations.</summary>
    public long Activations { get; init; }
    /// <summary>Gets the requests.</summary>
    public long Requests { get; init; }
    /// <summary>Gets the input tokens.</summary>
    public long InputTokens { get; init; }
    /// <summary>Gets the output tokens.</summary>
    public long OutputTokens { get; init; }
    /// <summary>Gets the unsettled.</summary>
    public long Unsettled { get; init; }
    /// <summary>Gets the commands.</summary>
    public long Commands { get; init; }
    /// <summary>Gets the nonzero exits.</summary>
    public long NonzeroExits { get; init; }
}

/// <summary>Projects check unsettled attempts data from attempts.</summary>
public sealed class CheckUnsettledAttemptsProjection
{
    /// <summary>Gets the visit.</summary>
    public string? Visit { get; init; }
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Projects check reservation data from attempts.</summary>
public sealed class CheckReservationProjection
{
    /// <summary>Gets the used.</summary>
    public long Used { get; init; }
    /// <summary>Gets the reserved.</summary>
    public long Reserved { get; init; }
}
