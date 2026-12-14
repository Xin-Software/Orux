using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Orux.Core;

namespace Orux.Tools;

// Only the administrator supplies the program and fixed arguments. Each schema
// occupies exactly one argv position and names one required input property.
internal sealed record ExecutableDefinition(
    string Name,
    string Description,
    string Executable,
    JsonElement[] Arguments,
    bool Approval = false
) : IExecutableCommand
{
    string IExecutableCommand.Protocol => "argv";

    private static readonly JsonSerializerOptions options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    internal static IEnumerable<ExecutableDefinition> Read(string state)
    {
        string path = Path.Combine(state, "executable-tools.json");
        if (!File.Exists(path))
            return [];
        if (!OperatingSystem.IsLinux())
            throw new InvalidDataException("Executable definitions require Linux MXC.");
        try
        {
            byte[] data = Skills.ReadFile(path, 65536);
            ExecutableDefinition[]? definitions =
                JsonSerializer.Deserialize<ExecutableDefinition[]>(data, options);
            if (definitions == null || definitions.Any(d => d == null))
                throw new InvalidDataException("Expected an array in executable-tools.json.");
            return definitions;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException(
                $"Invalid executable-tools.json at line {error.LineNumber + 1}. "
                    + "Check field names and types.",
                error
            );
        }
    }

    public CallValue Input()
    {
        if (!WorkflowDesign.Identifier(Name) || string.IsNullOrWhiteSpace(Description)
            || Description.Length > 512 || Arguments.Length > 64)
            throw new InvalidDataException("Invalid executable tool definition.");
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

    public Executable Bind(JsonElement input) =>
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

    public string Revision(string runtime)
    {
        if (!OperatingSystem.IsLinux() || Path.GetDirectoryName(Executable) != "/usr/bin"
            || Path.GetFullPath(Executable) != Executable)
            throw new InvalidDataException("Expected a canonical Linux path in /usr/bin.");
        if (!File.Exists(Executable) || new FileInfo(Executable).LinkTarget != null
            || !File.GetUnixFileMode(Executable).HasFlag(UnixFileMode.OtherExecute))
            throw new InvalidDataException("Expected an executable file directly in /usr/bin.");
        using FileStream file = File.OpenRead(Executable);
        byte[] binary = SHA256.HashData(file);
        byte[] contract = JsonSerializer.SerializeToUtf8Bytes(new { runtime, binary, tool = this });
        return Convert.ToHexStringLower(SHA256.HashData(contract));
    }
}
