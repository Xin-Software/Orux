using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Orux.Lint;

/// <summary>Rejects local overrides of shared diagnostics.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressionPolicy : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor Rule = new(
        "QUALITY003",
        "Keep shared diagnostics active",
        "Remove the suppression or generated-code marker.",
        "Orux",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        customTags: [WellKnownDiagnosticTags.NotConfigurable]);

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        // A generated-code marker must not exempt its own file from this rule.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.RegisterSemanticModelAction(Check);
    }

    private static void Check(SemanticModelAnalysisContext context)
    {
        SyntaxTree tree = context.SemanticModel.SyntaxTree;
        AnalyzerConfigOptions options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        string path = options.TryGetValue("build_property.OruxRoot", out string? root)
            ? Path.GetRelativePath(root, tree.FilePath).Replace('\\', '/')
            : tree.FilePath;
        if (path.StartsWith("../", StringComparison.Ordinal)
            || path.Contains("/obj/", StringComparison.Ordinal)
            || path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase))
            return;

        IEnumerable<TextSpan> active = Violations(
            context.SemanticModel,
            path,
            context.CancellationToken);
        foreach (TextSpan span in active.Union(ConditionalViolations(context, path)))
            context.ReportDiagnostic(Diagnostic.Create(Rule, tree.GetLocation(span)));
    }

    // The lint build defines DEBUG. Also check code hidden from that build.
    private static IEnumerable<TextSpan> ConditionalViolations(
        SemanticModelAnalysisContext context,
        string path)
    {
        SemanticModel model = context.SemanticModel;
        SyntaxTree tree = model.SyntaxTree;
        CancellationToken token = context.CancellationToken;
        SyntaxNode root = tree.GetRoot(token);
        if (!root.ContainsDirectives || !root.DescendantTrivia().Any(
            t => t.IsKind(SyntaxKind.IfDirectiveTrivia)))
            return [];

        var settings = (CSharpParseOptions)tree.Options;
        SyntaxTree alternate = CSharpSyntaxTree.ParseText(
            tree.GetText(token),
            settings.WithPreprocessorSymbols(Array.Empty<string>()),
            tree.FilePath,
            token);
        Compilation compilation = model.Compilation.ReplaceSyntaxTree(tree, alternate);
        return Violations(compilation.GetSemanticModel(alternate), path, token);
    }

    private static IEnumerable<TextSpan> Violations(
        SemanticModel model,
        string path,
        CancellationToken token)
    {
        SyntaxTree tree = model.SyntaxTree;
        SyntaxNode root = tree.GetRoot(token);
        foreach (SyntaxTrivia trivia in root.DescendantTrivia())
        {
            if (trivia.GetStructure() is PragmaWarningDirectiveTriviaSyntax pragma
                && pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword)
                && !ApprovedOption(pragma, tree, path))
                yield return trivia.Span;
            if (trivia.Kind() is SyntaxKind.SingleLineCommentTrivia
                or SyntaxKind.MultiLineCommentTrivia
                && IsMarker(trivia.ToString()))
                yield return trivia.Span;
        }

        foreach (AttributeSyntax attribute in root.DescendantNodes().OfType<AttributeSyntax>())
        {
            string? type = model.GetTypeInfo(attribute, token).Type?.ToDisplayString();
            if (type is "System.CodeDom.Compiler.GeneratedCodeAttribute"
                or "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute"
                or "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute")
                yield return attribute.Span;
        }
    }

    private static bool ApprovedOption(
        PragmaWarningDirectiveTriviaSyntax pragma,
        SyntaxTree tree,
        string path)
    {
        SourceText text = tree.GetText();
        int line = text.Lines.IndexOf(pragma.SpanStart);
        if (line + 2 >= text.Lines.Count)
            return false;
        string statement = text.Lines[line + 1].ToString().Trim();
        string? rule = ApprovedRule(path, statement);
        return rule != null && pragma.ToString().Trim() == "#pragma warning disable " + rule
            && text.Lines[line + 2].ToString().Trim() == "#pragma warning restore " + rule;
    }

    private static string? ApprovedRule(string file, string statement) =>
        (file, statement) switch
        {
            ("src/Orux.AI/Module/ModelRequest.cs",
                "EnableInvocableFunctionBypassing = true,") => "MAAI001",
            ("tests/qualification/HarnessReview/Program.cs",
                "DisableCompaction = true,") => "MAAI001",
            ("src/Orux.AI/Module/InferenceProviders.cs",
                "IChatClient sdk = api.GetResponsesClient().AsIChatClient(model);"
            ) => "OPENAI001",
            ("src/Orux.AI/Module/StatelessResponses.cs",
                "return value is ResponseResult r ? ModelReaderWriter.Write(r) : null;"
            ) => "OPENAI001",
            ("src/Orux.AI/Module/StatelessResponses.cs",
                "c.RawRepresentationFactory = _ => new CreateResponseOptions { " +
                "StoredOutputEnabled = false };") => "OPENAI001",
            _ => null,
        };

    private static bool IsMarker(string comment) =>
        comment.Contains("<auto-generated", StringComparison.OrdinalIgnoreCase)
        || comment.Contains("<autogenerated", StringComparison.OrdinalIgnoreCase);
}
