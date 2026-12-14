using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Orux.Lint;

/// <summary>Allows partial switches without hiding missing named enum cases.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SwitchDefaults : DiagnosticSuppressor
{
    private static readonly SuppressionDescriptor OptionalDefault = new(
        "ORUX003",
        "IDE0010",
        "A switch statement need not handle other values when no named cases are missing."
    );

    /// <inheritdoc />
    public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions =>
        [OptionalDefault];

    /// <inheritdoc />
    public override void ReportSuppressions(SuppressionAnalysisContext context)
    {
        foreach (Diagnostic diagnostic in context.ReportedDiagnostics)
        {
            // Fail closed if a new SDK changes the diagnostic properties.
            if (diagnostic.Properties.TryGetValue("MissingCases", out string? cases)
                && bool.TryParse(cases, out bool missing) && !missing)
                context.ReportSuppression(Suppression.Create(OptionalDefault, diagnostic));
        }
    }
}
