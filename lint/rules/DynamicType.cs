using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Orux.Lint;

/// <summary>Checks type bindings so that ordinary names such as obj.dynamic remain legal.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DynamicType : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "ORUX002",
        "Avoid dynamic typing",
        "Replace dynamic with a statically checked type.",
        "Orux",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true
    );

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(CheckName, SyntaxKind.IdentifierName);
    }

    private static void CheckName(SyntaxNodeAnalysisContext context)
    {
        if (context.Node.GetFirstToken().ValueText != "dynamic")
            return;
        SymbolInfo info = context.SemanticModel.GetSymbolInfo(
            context.Node,
            context.CancellationToken
        );
        if (info.Symbol is IDynamicTypeSymbol)
            context.ReportDiagnostic(Diagnostic.Create(Rule, context.Node.GetLocation()));
    }
}
