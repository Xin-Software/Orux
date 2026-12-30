using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Orux.Lint;

/// <summary>Restricts process launch and root workflow dispatch to their owners.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExecutionBoundary : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "ORUX007",
        "Respect execution ownership",
        "Use governed tool dispatch or native workflow invocation instead of {0}.",
        "Orux",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterOperationAction(
            Check,
            OperationKind.Invocation,
            OperationKind.MethodReference,
            OperationKind.ObjectCreation,
            OperationKind.PropertyReference,
            OperationKind.FieldReference);
    }

    private static void Check(OperationAnalysisContext context)
    {
        ISymbol? member = context.Operation switch
        {
            IInvocationOperation call => call.TargetMethod,
            IMemberReferenceOperation reference => reference.Member,
            IObjectCreationOperation creation => creation.Constructor,
            _ => null,
        };
        if (member?.ContainingType is not { } type)
            return;
        string ns = type.ContainingNamespace.ToDisplayString();
        string target = ns + "." + type.Name + "." + member.Name;
        ISymbol caller = context.ContainingSymbol;
        string owner = $"{caller.ContainingNamespace}.{caller.ContainingType?.Name}";
        if (!Permitted(target, ns, member.Name, owner, caller))
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), member));
    }

    private static bool Permitted(
        string target,
        string ns,
        string method,
        string owner,
        ISymbol caller)
    {
        string assembly = caller.ContainingAssembly.Name;
        if (ns.StartsWith("Microsoft.Mxc.", StringComparison.Ordinal))
            return MxcOwners.Contains(owner);
        if (ns.StartsWith("Elsa.", StringComparison.Ordinal) && WorkflowStarts.Contains(method))
            return owner == "Orux.Workflows.Execution"
                || assembly is "ElsaPersistence" or "ElsaPorts";
        return target switch
        {
            "Orux.Tools.MxcProvider.Dispatch" => GovernedDispatch(caller),
            "System.Diagnostics.Process.Start" => ProcessOwner(assembly, owner, caller.Name),
            "Orux.Application.RunCommands.AdmitRun..ctor"
                or "Orux.Application.Ports.IRunAdmission.Admit" =>
                assembly == "Orux.Tests" || Admission.Contains(owner),
            _ => !Owners.TryGetValue(target, out string[]? allowed) || allowed.Contains(owner),
        };
    }

    private static bool ProcessOwner(string assembly, string owner, string method) =>
        (assembly, owner, method) is
            ("Orux.Tools", "Orux.Tools.StoragePaths", "Inspect")
            or ("Orux.Hosting", "Orux.Hosting.ConfigurationCommands", "Edit")
            or ("Orux.Tools", "Orux.Tools.GitHubAuthentication", "Read")
            or ("Orux.Tools", "Orux.Tools.BrainHost", "Execute");

    private static bool GovernedDispatch(ISymbol caller)
    {
        while (caller is IMethodSymbol { OverriddenMethod: { } parent })
            caller = parent;
        return caller.Name == "Dispatch" &&
            caller.ContainingType?.ToDisplayString() == "Orux.Tools.GovernedTool";
    }

    private static readonly string[] Admission =
        ["Orux.Hosting.RpcSession", "Orux.Hosting.ExecutionRoutes", "PortProbe.ScopeProbe"];

    private static readonly Dictionary<string, string[]> Owners = new()
    {
        ["Orux.Tools.StoragePaths.Inspect"] =
            ["Orux.Tools.EnvironmentRegistry", "Orux.Tests.NativeShellTests",
                "Orux.Tests.ExecutableToolTests"],
        ["Orux.Tools.EnvironmentRegistry.Inspect"] = ["Orux.Hosting.Administration"],
        ["Orux.Tools.BrainHost.Run"] = ["Orux.Tools.BrainDispatch"],
        ["Orux.Tools.BrainDispatch.Command"] = ["Orux.Tools.MxcProvider"],
        ["Orux.Tools.BrainDispatch.Probe"] = ["Orux.Tools.BrainCommands"],
        ["Orux.Tools.MxcExecution.Run"] =
            ["Orux.Tools.MxcProvider", "Orux.Tools.MxcRuntime", "Orux.Tools.BrainDispatch"],
        ["Orux.Tools.MxcProvider.Execute"] =
            ["Orux.Tools.MxcProvider", "Orux.Tests.NativeShellTests"],
        ["Orux.Application.Ports.IToolOperations.SettleProcess"] =
            ["Orux.Tools.MxcProvider"],
        ["Orux.Application.ToolExecution.ToolOperations.SettleProcess"] =
            ["Orux.Tools.MxcProvider"],
    };

    private static readonly string[] MxcOwners =
    [
        "Orux.Tools.MxcRuntime",
        "Orux.Tools.MxcProvider",
        "Orux.Tools.MxcExecution",
        "Orux.Tests.NativeShellTests",
    ];

    private static readonly string[] WorkflowStarts =
        ["CreateAndRunInstanceAsync", "RunInstanceIfPendingAsync", "RunInstanceAsync"];
}
