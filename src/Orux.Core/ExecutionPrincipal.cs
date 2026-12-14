namespace Orux.Core;

/// <summary>Identifies the workflow execution and operator roles.</summary>
[Flags]
public enum ExecutionRole
{
    /// <summary>Identifies a workflow runner.</summary>
    Runner = 1,

    /// <summary>Identifies a workflow operator.</summary>
    Operator = 2
}

/// <summary>Identifies the subject and permissions used for a workflow operation.</summary>
/// <param name="Subject">The subject identifier.</param>
/// <param name="Roles">The roles assigned to the subject.</param>
/// <param name="ResourceGrants">The resource grants assigned to the subject, if specified.</param>
public sealed record ExecutionPrincipal(
    string Subject,
    ExecutionRole Roles,
    IReadOnlySet<string>? ResourceGrants = null
)
{
    /// <summary>Indicates whether the subject has the operator role.</summary>
    public bool IsOperator => Roles.HasFlag(ExecutionRole.Operator);
}

/// <summary>Holds the principals used for local workflow operations.</summary>
/// <param name="Runner">The principal used for local execution.</param>
/// <param name="Operator">The principal used for local operator actions.</param>
public sealed record LocalPrincipals(ExecutionPrincipal Runner, ExecutionPrincipal Operator)
{
    /// <summary>Provides separate local identities for runner and operator actions.</summary>
    public static LocalPrincipals Dedicated { get; } = new(
        new("local-runner", ExecutionRole.Runner),
        new("local-operator", ExecutionRole.Operator)
    );
}
