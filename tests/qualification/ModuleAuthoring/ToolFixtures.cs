using Orux.Application.Ports;
using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Text.Json;
using Orux.Tools;
using Orux.Workflows;

namespace Qualification;

// Test the typed dispatcher and durable approvals without starting an external program.
internal sealed class ToolFixtures : IOruxModule, IConfigurableModule
{
    public string Section => "test_tools";

    public IReadOnlyDictionary<string, ModuleSetting> Settings { get; } =
        new Dictionary<string, ModuleSetting>
        {
            ["provider"] = new("ORUX_PROVIDER", "string", "Test model provider", ["fixture"]),
        };

    public void RegisterActivities(ActivityRegistry registry)
    {
    }

    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config)
    {
        void Add(
            string name,
            CallValue input,
            CallValue output,
            Func<JsonElement, object> result,
            bool approval = false,
            bool waitForCancellation = false)
        {
            var tool = new FixtureTool(
                catalog.Secrets,
                name,
                input,
                output,
                result,
                approval,
                waitForCancellation);
            catalog.AddResource(tool.Resource, requiresExplicitGrant: true);
            catalog.RegisterTool(name);
            services.AddSingleton<IRegisteredTool>(tool);
        }

        CallValue description = FieldsOf(new { description = "string" });
        CallValue review = FieldsOf(
            new
            {
                accepted = "boolean",
                summary = "string",
                findings = new { type = "array", items = new { type = "string" } },
            });
        Add("review_changes", description, review, Review);
        Add("invalid_review", description, review, _ => new { });
        Add("review_summary", review, new("string"), p => p.GetProperty("summary"));
        var optional = new CallValue(
            "schema",
            Contract: JsonSerializer.SerializeToElement(
                new
                {
                    type = "object",
                    properties = new { summary = new { type = new[] { "string", "null" } } },
                    additionalProperties = false,
                }));
        Add("optional_summary", description, optional, OptionalSummary);

        CallValue text = FieldsOf(new { text = "string" });
        CallValue count = FieldsOf(new { stdout = "string" });
        Add("approved_count", text, count, Count, true);
        Add("approved_wait", text, count, Count, approval: true, waitForCancellation: true);
        Add("count_words", text, count, Count);
        Add("uppercase", text, FieldsOf(new { result = "string" }), Uppercase);
        Add(
            "calculate_statistics",
            FieldsOf(new { values = new { type = "array", items = new { type = "number" } } }),
            FieldsOf(new { mean = "number", median = "number" }),
            Statistics);
    }

    private static object Review(JsonElement p)
    {
        string description = p.GetProperty("description").GetString()!;
        bool accepted = !string.IsNullOrWhiteSpace(description);
        string[] findings = accepted ? [] : ["Describe the change."];
        return new { accepted, summary = description, findings };
    }

    private static object OptionalSummary(JsonElement p)
    {
        string value = p.GetProperty("description").GetString()!;
        return value.Any(char.IsLetterOrDigit) ? new { summary = value } : new { };
    }

    private static object Uppercase(JsonElement p) =>
        new { result = p.GetProperty("text").GetString()!.ToUpperInvariant() };

    private static object Count(JsonElement p) =>
        new
        {
            stdout = p.GetProperty("text")
                .GetString()!
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

    private static object Statistics(JsonElement p)
    {
        double[] values = p.GetProperty("values").EnumerateArray().Select(v => v.GetDouble())
            .Order().ToArray();
        double median = (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
        return new { mean = values.Average(), median };
    }

    private static CallValue FieldsOf(object fields) =>
        new(
            "object",
            JsonSerializer.SerializeToElement(
                fields).Deserialize<Dictionary<string, JsonElement>>());
}

file sealed class FixtureTool(
    ProtectedValues secrets,
    string name,
    CallValue input,
    CallValue output,
    Func<JsonElement, object> result,
    bool approval,
    bool waitForCancellation) : GovernedTool(secrets)
{
    protected override CallValue Input => input;
    public override ToolDescriptor Descriptor { get; } = new(
        name,
        "1",
        "general",
        "native",
        input.ToolParameters(),
        JsonSerializer.SerializeToElement(output.Schema()),
        "json",
        "none",
        "none",
        0,
        approval);

    public override Resource Resource =>
        new("tool", name, 1, "v1", name) { Capabilities = Descriptor };

    protected override async Task<string> Dispatch(
        JsonElement arguments,
        string run,
        IToolOperations ledger,
        string call,
        CancellationToken cancellation)
    {
        if (waitForCancellation)
        {
            ledger.LocalIntent(run, call);
            await Task.Delay(Timeout.Infinite, cancellation);
        }
        return JsonSerializer.Serialize(result(arguments));
    }
}
