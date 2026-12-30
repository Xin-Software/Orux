using Orux.Application.Resources;
using Orux.Application.Workflows;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Orux.Tools;

// Only the administrator supplies the program and fixed arguments. Each schema
// occupies exactly one argv position and names one required input property.
/// <summary>Describes a program with literal and typed arguments.</summary>
public sealed record ExecutableDefinition(
    string Name,
    string Description,
    string Executable,
    JsonElement[] Arguments,
    bool Approval = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    JsonElement Output = default) : IExecutableCommand
{
    /// <summary>Maximum combined size of all executable definitions in bytes.</summary>
    public const int MaximumBytes = 65536;

    string IExecutableCommand.Protocol => "argv";

    private static readonly JsonSerializerOptions options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Returns the authoritative definition file for this server.</summary>
    public static string FilePath(string state) => Path.Combine(state, "executable-tools.json");

    /// <summary>Reads one candidate definition without invoking the program.</summary>
    public static ExecutableDefinition Parse(string path) => ReadFile<ExecutableDefinition>(path);

    /// <summary>Loads the definition array and rejects ambiguous registrations.</summary>
    public static ExecutableDefinition[] Read(string state)
    {
        string path = FilePath(state);
        if (!File.Exists(path))
            return [];
        ExecutableDefinition[] definitions = ReadFile<ExecutableDefinition[]>(path);
        HashSet<string> names = [];
        foreach (ExecutableDefinition definition in definitions)
        {
            if (definition == null)
                throw new InvalidDataException("Expected an array of executable definitions.");
            if (!names.Add(definition.Name))
                throw new InvalidDataException($"Duplicate executable tool {definition.Name}.");
        }
        return definitions;
    }

    private static T ReadFile<T>(string path) where T : class
    {
        if (!OperatingSystem.IsLinux())
            throw new InvalidDataException("Executable definitions require Linux MXC.");
        try
        {
            return JsonSerializer.Deserialize<T>(Skills.ReadFile(path, MaximumBytes), options)
                ?? throw new InvalidDataException($"Expected a definition in {path}.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException(
                $"Invalid {path} at line {error.LineNumber + 1}, field {error.Path}. "
                    + "Check required fields, duplicate names and types.",
                error);
        }
    }

    /// <summary>Checks both schemas and returns the current tool revision.</summary>
    public string Validate()
    {
        Input().CheckSchema();
        _ = StructuredOutput;
        return Identify(MxcRuntime.Digest(Approval)).Revision;
    }

    private JsonElement? StructuredOutput => Output.ValueKind == JsonValueKind.Undefined
        ? null : ValueSchema.Compile(Output).Document;

    JsonElement? IExecutableCommand.StructuredOutput => StructuredOutput;

    CallValue IExecutableCommand.Input() => Input();

    private CallValue Input()
    {
        if (BuiltInTools.Reserved(Name))
            throw new InvalidDataException($"Built-in tool name {Name} is reserved.");
        if (!WorkflowDesign.Identifier(Name) || string.IsNullOrWhiteSpace(Description)
            || Description.Length > 512 || Arguments.Length > 64)
            throw new InvalidDataException(
                "Check name, description (1–512 characters) and arguments (up to 64).");
        Dictionary<string, JsonElement> fields = [];
        bool operands = false;
        foreach (JsonElement argument in Arguments)
        {
            if (argument.ValueKind == JsonValueKind.String)
            {
                string literal = argument.GetString()!;
                CheckString(literal);
                operands |= literal == "--";
                continue;
            }
            JsonProperty field = Parameter(argument);
            ValidateParameter(field.Value, operands);
            if (!fields.TryAdd(field.Name, field.Value))
                throw new InvalidDataException("Duplicate executable input.");
        }
        return new("object", fields);
    }

    private static JsonProperty Parameter(JsonElement argument)
    {
        if (argument.ValueKind != JsonValueKind.Object || argument.GetPropertyCount() != 1)
            throw new InvalidDataException("Expected a single named executable input.");
        return argument.EnumerateObject().Single();
    }

    private static void ValidateParameter(JsonElement schema, bool operands)
    {
        ValueSchema input = ValueSchema.Compile(schema);
        if (input.Nullable || input.Type is not ("string" or "integer" or "boolean"))
            throw new InvalidDataException("Expected a string, integer or boolean argument.");
        if (schema.TryGetProperty("enum", out JsonElement choices))
        {
            foreach (JsonElement choice in choices.EnumerateArray())
                if (choice.ValueKind == JsonValueKind.String)
                    CheckString(choice.GetString()!);
        }
        else if (!operands)
            throw new InvalidDataException("Use an explicit enum before fixed --.");
    }

    private static string CheckString(string value)
    {
        if (value.Contains('\0'))
            throw new InvalidDataException("Executable arguments cannot contain NUL.");
        return value;
    }

    Executable IExecutableCommand.Bind(JsonElement input) =>
        new(Executable, Arguments.Select(a => Argument(a, input)).ToArray());

    private static string Argument(JsonElement argument, JsonElement input)
    {
        if (argument.ValueKind == JsonValueKind.String)
            return argument.GetString()!;
        JsonProperty field = Parameter(argument);
        string text = Format(input.GetProperty(field.Name));
        if (!field.Value.TryGetProperty("enum", out _) && text is ['-' or '@', ..])
            throw ValueSchema.Error(field.Name, "Use an explicit enum for option-like values.");
        return text;
    }

    private static string Format(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
            return CheckString(value.GetString()!);
        if (value.ValueKind == JsonValueKind.Number)
            return value.GetDecimal().ToString("0", CultureInfo.InvariantCulture);
        return value.GetBoolean() ? "true" : "false";
    }

    (string Revision, ProgramIdentity? Identity) IExecutableCommand.Identify(string runtime) =>
        Identify(runtime);

    private (string Revision, ProgramIdentity Identity) Identify(string runtime)
    {
        (string target, byte[] binary) = ContainedFile.InspectExecutable(Executable);
        byte[] contract = JsonSerializer.SerializeToUtf8Bytes(
            new { runtime, target, binary, tool = this });
        string revision = Convert.ToHexStringLower(SHA256.HashData(contract));
        return (revision, new(target, Convert.ToHexStringLower(binary)));
    }
}
