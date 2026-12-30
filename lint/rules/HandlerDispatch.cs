using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Orux.Lint;

/// <summary>Follows application method calls from handlers to nested dispatch.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class HandlerDispatch : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "ORUX008",
        "Keep handlers independent",
        "Handler {0} reaches {1}. Use a reader or a domain event.",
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
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.AssemblyName != "Orux.Application")
            return;
        var calls = new ConcurrentBag<(IMethodSymbol Caller, IMethodSymbol Target)>();
        context.RegisterOperationAction(
            operation =>
            {
                if (operation.ContainingSymbol is not IMethodSymbol caller)
                    return;
                IMethodSymbol? method = operation.Operation switch
                {
                    IInvocationOperation call => call.TargetMethod,
                    IMethodReferenceOperation reference => reference.Method,
                    IPropertyReferenceOperation property => property.Property.GetMethod,
                    IObjectCreationOperation creation => creation.Constructor,
                    _ => null,
                };
                if (method != null)
                {
                    IMethodSymbol target = method.ReducedFrom ?? method;
                    calls.Add((caller.OriginalDefinition, target.OriginalDefinition));
                }
            },
            OperationKind.Invocation,
            OperationKind.MethodReference,
            OperationKind.PropertyReference,
            OperationKind.ObjectCreation);
        context.RegisterCompilationEndAction(end => Check(end, calls));
    }

    private static void Check(
        CompilationAnalysisContext context,
        ConcurrentBag<(IMethodSymbol Caller, IMethodSymbol Target)> calls)
    {
        ILookup<ISymbol, IMethodSymbol> callers =
            calls.ToLookup(
                c => (ISymbol)c.Target,
                c => c.Caller,
                SymbolEqualityComparer.Default);
        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var pending = new Queue<IMethodSymbol>();
        foreach (IMethodSymbol target in calls.Select(c => c.Target).Where(IsDispatch))
            pending.Enqueue(target);

        while (pending.TryDequeue(out IMethodSymbol? method))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(method))
                continue;
            foreach (IMethodSymbol caller in callers[method])
            {
                if (caller.Name is "Handle" or "HandleAsync" &&
                    caller.ContainingType.AllInterfaces.Any(i =>
                        i.Name is "ICommandHandler" or "IQueryHandler" or "IEventHandler"))
                    context.ReportDiagnostic(
                        Diagnostic.Create(Rule, caller.Locations[0], caller, method));
                pending.Enqueue(caller);
            }
        }
    }

    private static bool IsDispatch(IMethodSymbol target)
    {
        INamedTypeSymbol type = target.ContainingType;
        return type.ContainingNamespace.ToDisplayString() == "Xin.Libs.Framework"
            && type.Name is "ICommandBus" or "IQueryBus" or "CommandBus" or "QueryBus";
    }
}
