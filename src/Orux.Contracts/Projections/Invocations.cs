namespace Orux.Contracts.Projections;

/// <summary>Projects cancel visit data from invocations.</summary>
public sealed class CancelVisitProjection
{
    /// <summary>Gets the child.</summary>
    public string Child { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Projects invocations page data from invocations.</summary>
public sealed class InvocationsPageProjection
{
    /// <summary>Gets the result.</summary>
    public string? Result { get; init; }
    /// <summary>Gets the outcome.</summary>
    public string? Outcome { get; init; }
    /// <summary>Gets the operation.</summary>
    public string? Operation { get; init; }
    /// <summary>Gets the parent.</summary>
    public string Parent { get; init; } = null!;
    /// <summary>Gets the root.</summary>
    public string Root { get; init; } = null!;
    /// <summary>Gets the child.</summary>
    public string Child { get; init; } = null!;
    /// <summary>Gets the visit.</summary>
    public string Visit { get; init; } = null!;
    /// <summary>Gets the call key.</summary>
    public string CallKey { get; init; } = null!;
    /// <summary>Gets the binding.</summary>
    public string Binding { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Indicates whether invalid output applies.</summary>
    public bool InvalidOutput { get; init; }
}

/// <summary>Projects invocation policy current data from invocations.</summary>
public sealed class InvocationPolicyCurrentProjection
{
    /// <summary>Gets the binding.</summary>
    public string Binding { get; init; } = null!;
    /// <summary>Gets the contract.</summary>
    public string Contract { get; init; } = null!;
    /// <summary>Gets the owner.</summary>
    public string Owner { get; init; } = null!;
    /// <summary>Gets the parent.</summary>
    public string Parent { get; init; } = null!;
}

/// <summary>Projects trace parent data from invocations.</summary>
public sealed class TraceParentProjection
{
    /// <summary>Gets the trace span.</summary>
    public string? TraceSpan { get; init; }
    /// <summary>Gets the root.</summary>
    public string Root { get; init; } = null!;
    /// <summary>Gets the parent.</summary>
    public string Parent { get; init; } = null!;
    /// <summary>Gets the visit.</summary>
    public string Visit { get; init; } = null!;
    /// <summary>Gets the depth.</summary>
    public int Depth { get; init; }
}

/// <summary>Projects objective progress data from invocations.</summary>
public sealed class ObjectiveProgressProjection
{
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the workflow.</summary>
    public string Workflow { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}

/// <summary>Projects task status data from invocations.</summary>
public sealed class TaskStatusProjection
{
    /// <summary>Gets the session.</summary>
    public string? Session { get; init; }
    /// <summary>Gets the outcome.</summary>
    public string? Outcome { get; init; }
    /// <summary>Gets the interaction.</summary>
    public string? Interaction { get; init; }
    /// <summary>Gets the focus.</summary>
    public string? Focus { get; init; }
    /// <summary>Gets the input.</summary>
    public string? Input { get; init; }
    /// <summary>Gets the parent session.</summary>
    public string? ParentSession { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the workflow.</summary>
    public string Workflow { get; init; } = null!;
    /// <summary>Gets the version.</summary>
    public string Version { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
    /// <summary>Gets the event.</summary>
    public string Event { get; init; } = null!;
    /// <summary>Gets the parent.</summary>
    public string Parent { get; init; } = null!;
    /// <summary>Gets the call key.</summary>
    public string CallKey { get; init; } = null!;
}

/// <summary>Projects task interactions data from invocations.</summary>
public sealed class TaskInteractionsProjection
{
    /// <summary>Gets the title.</summary>
    public string? Title { get; init; }
    /// <summary>Gets the description.</summary>
    public string? Description { get; init; }
    /// <summary>Gets the record identifier.</summary>
    public string Id { get; init; } = null!;
    /// <summary>Gets the question.</summary>
    public string Question { get; init; } = null!;
    /// <summary>Gets the kind.</summary>
    public string Kind { get; init; } = null!;
    /// <summary>Gets the thread.</summary>
    public string Thread { get; init; } = null!;
}

/// <summary>Projects cancel children data from invocations.</summary>
public sealed class CancelChildrenProjection
{
    /// <summary>Gets the child.</summary>
    public string Child { get; init; } = null!;
    /// <summary>Gets the state.</summary>
    public string State { get; init; } = null!;
}
