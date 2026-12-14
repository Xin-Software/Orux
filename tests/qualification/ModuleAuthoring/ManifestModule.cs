using Orux.Core;
using Orux.Workflows;
using System.ComponentModel.DataAnnotations;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities.Flowchart.Attributes;
using Elsa.Workflows.Attributes;
using Elsa.Workflows.Models;

namespace Qualification;

/// <summary>An entry in the artifact manifest used for qualification.</summary>
/// <param name="Name">The artifact name.</param>
/// <param name="Bytes">The artifact size in bytes.</param>
public sealed record ManifestItem(string Name, int Bytes);

/// <summary>Validates a manifest against the configured limits.</summary>
[Activity("Qualification")]
[FlowNode("Accepted", "Rejected")]
public sealed class CheckManifest : ModuleActivity<ManifestItem[], string>
{
    /// <summary>Gets or sets the largest accepted total size in bytes.</summary>
    [Input(DefaultValue = 1024)]
    [Range(1, 1048576)]
    public Input<int> MaximumBytes { get; set; } = default!;

    /// <summary>Gets or sets whether an empty manifest is accepted.</summary>
    [Input(DefaultValue = false)]
    public Input<bool> AllowEmpty { get; set; } = default!;

    /// <summary>Validates artifact names, sizes, and total manifest size.</summary>
    protected override ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        ManifestItem[] input
    )
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        long total = 0;
        foreach (ManifestItem item in input)
        {
            string name = item.Name;
            int bytes = item.Bytes;
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name) || bytes < 0)
            {
                return ValueTask.FromResult(("Invalid manifest", "Rejected"));
            }
            total += bytes;
        }
        if (names.Count == 0 && !AllowEmpty.Get(
            context
        ))
            return ValueTask.FromResult(
                ("Empty manifest", "Rejected")
            );
        return total <= MaximumBytes.Get(context)
            ? ValueTask.FromResult(($"Accepted {names.Count} artifacts, {total} bytes", "Accepted"))
            : ValueTask.FromResult(("Size limit exceeded", "Rejected"));
    }
}

/// <summary>Reports whether a count is positive.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class PositiveCount : ModuleActivity<int, bool>
{
    /// <summary>Returns true when the count is greater than zero.</summary>
    protected override ValueTask<(bool Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        int input
    ) =>
        ValueTask.FromResult((input > 0, "Done"));
}

/// <summary>Exercises a delay that can be cancelled.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class CooperativeDelay : ModuleActivity<int, int>
{
    /// <summary>Waits for the requested duration or observes operation cancellation.</summary>
    protected override async ValueTask<(int Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        int input
    )
    {
        await Task.Delay(input, OperationTokens.Token(context));
        return (input, "Done");
    }
}

/// <summary>Simulates work that must settle after cancellation.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class SettlingDelay : ModuleActivity<int, int>
{
    /// <summary>Completes the delay without observing operation cancellation.</summary>
    protected override async ValueTask<(int Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        int input
    )
    {
        // Simulate an operation which has already committed and cannot undo its completion.
        await Task.Delay(input);
        return (input, "Done");
    }
}

/// <summary>Exercises recovery from an unexpected activity failure.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class UnexpectedFault : ModuleActivity<int, int>
{
    /// <summary>Raises a qualification fault after a short delay.</summary>
    protected override async ValueTask<(int Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        int input
    )
    {
        await Task.Delay(50);
        throw new InvalidOperationException("Qualification integrity fault");
    }
}

/// <summary>Classifies findings in the review batch.</summary>
public enum Severity
{
    /// <summary>An informational finding.</summary>
    Info,

    /// <summary>A warning finding.</summary>
    Warning
}

/// <summary>An item reported by a review.</summary>
/// <param name="Severity">The severity assigned to the finding.</param>
/// <param name="Message">The finding text.</param>
public sealed record Finding(Severity Severity, string Message);

/// <summary>A batch of findings supplied to the review activity.</summary>
public sealed class ReviewBatch
{
    /// <summary>Gets the findings in the batch.</summary>
    public required Finding[] Findings { get; init; }

    /// <summary>Gets the optional maximum number of findings.</summary>
    [Range(1, 10)]
    public int? Limit { get; init; }

    /// <summary>Gets any labels assigned to the batch.</summary>
    public List<string>? Tags { get; init; }
}

/// <summary>Counts findings in a review batch.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class CountFindings : ModuleActivity<ReviewBatch, int>
{
    /// <summary>
    /// Returns the number of findings unless the batch exceeds its optional limit.
    /// </summary>
    protected override ValueTask<(int Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        ReviewBatch input
    ) =>
        input.Limit is { } limit && input.Findings.Length > limit
            ? throw new InvalidDataException("Batch exceeds configured limit.")
            : ValueTask.FromResult((input.Findings.Length, "Done"));
}

/// <summary>Tests discovery of an activity with an unsupported date input.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class UnsupportedDate : ModuleActivity<DateTime, bool>
{
    /// <summary>Returns success for the supplied input in the qualification fixture.</summary>
    protected override ValueTask<(bool Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        DateTime input
    ) =>
        ValueTask.FromResult((true, "Done"));
}

/// <summary>A label with an annotated minimum length.</summary>
/// <param name="Label">The label being checked.</param>
public sealed record ValidatedLabel([property: MinLength(2)] string Label);

/// <summary>Tests discovery of a label with annotated validation.</summary>
[Activity("Qualification")]
[FlowNode("Done")]
public sealed class CheckLabel : ModuleActivity<ValidatedLabel, bool>
{
    /// <summary>Returns success for the supplied label in the qualification fixture.</summary>
    protected override ValueTask<(bool Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        ValidatedLabel input
    ) =>
        ValueTask.FromResult((true, "Done"));
}

internal sealed class ManifestModule(
    bool grant,
    bool unsupported = false,
    bool unsupportedAttribute = false
) : IOruxModule, IConfigurableModule
{
    public string Section => "manifest";
    public IReadOnlyDictionary<string, ModuleSetting> Settings { get; } =
        new Dictionary<string, ModuleSetting>
        {
            ["grant"] = new(
                "Manifest:Grant",
                "boolean",
                "Install the manifest-validator grant",
                DefaultValue: "false"
            )
        };

    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config
    )
    {
        if (grant || config.GetValue<bool>("Manifest:Grant"))
            catalog.AddResource(
                new Resource(
                "validator",
                "artifact-manifest",
                1,
                "v1",
                "Validate artifact manifests"
            )
            );
    }

    public void RegisterActivities(Elsa.Features.Services.IModule elsa)
    {
        if (unsupportedAttribute)
            elsa.AddAuthorableActivity<CheckLabel>();
        if (unsupported)
            elsa.AddAuthorableActivity<UnsupportedDate>();
        elsa.AddAuthorableActivity<PositiveCount>();
        elsa.AddAuthorableActivity<CooperativeDelay>();
        elsa.AddAuthorableActivity<SettlingDelay>();
        elsa.AddAuthorableActivity<UnexpectedFault>();
        elsa.AddAuthorableActivity<CountFindings>();
        elsa.AddAuthorableActivity<CheckManifest>("validator", "artifact-manifest");
    }
}
