using System.Text.Json;
using Orux.Tools;

namespace Orux.Hosting;

internal static partial class Administration
{
    private static int ExecutableCommand(InstallPaths paths, string[] args)
    {
        if (args is ["tools", "validate", var file])
            return Describe(ExecutableDefinition.Parse(file));
        bool edit = args[1] is "register" or "retire";
        using FileStream? offline = edit ? Offline(paths) : null;
        Dictionary<string, ExecutableDefinition> tools =
            ExecutableDefinition.Read(paths.Data).ToDictionary(t => t.Name);
        switch (args)
        {
            case ["tools", "list"]:
                Console.WriteLine(JsonSerializer.Serialize(tools.Keys.Order()));
                return 0;
            case ["tools", "inspect", var name]:
                return Describe(
                    tools.GetValueOrDefault(name)
                        ?? throw new InvalidDataException($"Unknown executable tool {name}.")
                );
            case ["tools", "retire", var id]:
                if (!tools.Remove(id))
                    throw new InvalidDataException($"Unknown executable tool {id}.");
                break;
            case ["tools", "register", _] or ["tools", "register", _, "--replace"]:
                if (!Register(tools, ExecutableDefinition.Parse(args[2]), args.Length == 4))
                    return 0;
                break;
            default:
                throw new InvalidDataException(
                    "Use tools validate FILE, register FILE [--replace], list, inspect NAME "
                        + "or retire NAME."
                );
        }
        RequireIdleStore(paths.Data);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(tools.Values, JsonSerializerOptions.Web);
        if (bytes.Length > ExecutableDefinition.MaximumBytes)
            throw new InvalidDataException("Executable definitions exceed 64 KiB.");
        PrivateFiles.Write(ExecutableDefinition.FilePath(paths.Data), bytes);
        Console.WriteLine("Restart the server. Review grants and republish affected workflows.");
        return 0;
    }

    private static int Describe(ExecutableDefinition definition)
    {
        Console.WriteLine(
            JsonSerializer.Serialize(
                new { definition, revision = definition.Validate() },
                JsonSerializerOptions.Web
            )
        );
        return 0;
    }

    private static bool Register(
        Dictionary<string, ExecutableDefinition> tools,
        ExecutableDefinition candidate,
        bool replace
    )
    {
        candidate.Validate();
        if (tools.TryGetValue(candidate.Name, out ExecutableDefinition? current))
        {
            if (JsonElement.DeepEquals(
                JsonSerializer.SerializeToElement(candidate),
                JsonSerializer.SerializeToElement(current)
            ))
            {
                Console.WriteLine("Definition unchanged.");
                return false;
            }
            if (!replace)
                throw new InvalidDataException(
                    $"Tool {candidate.Name} already exists. Use --replace to change it."
                );
        }
        tools[candidate.Name] = candidate;
        return true;
    }
}
