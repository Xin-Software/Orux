using System.Text.Json;
using Microsoft.Data.Sqlite;
using Orux.Tools;

namespace Orux.Hosting;

internal static partial class Administration
{
    private static FileStream Offline(InstallPaths paths)
    {
        paths.Prepare();
        return new FileStream(
            Path.Combine(paths.Data, "writer.lock"),
            FileMode.OpenOrCreate,
            FileAccess.ReadWrite,
            FileShare.None
        );
    }

    private static int EnvironmentCommand(InstallPaths paths, string[] args)
    {
        paths.Prepare();
        using FileStream registryLock = PrivateFiles.Lock(
            Path.Combine(paths.Data, ".environments.lock")
        );

        var registry = EnvironmentRegistry.Read(paths.Data, verify: false);
        if (args is ["environment", "list"])
        {
            var variables = registry.Environments.Keys.ToDictionary(
                id => id,
                id => CommandVariables.Read(paths.Data, id)
                    .ToDictionary(pair => pair.Key, pair => pair.Value.Sensitive)
            );
            var listing = new { registry.Projects, registry.Environments, variables };
            Console.WriteLine(JsonSerializer.Serialize(listing, JsonSerializerOptions.Web));
            return 0;
        }
        if (args.Length < 3 || !WorkspaceTools.ValidName(args[2]))
            throw new InvalidDataException(
                "Expected a lowercase environment or workspace identifier."
            );
        if (args is ["environment", "set" or "unset", _, ..])
            return ChangeVariable(paths, registry, args);
        return ChangeRegistration(paths, registry, args);
    }

    private static int ChangeRegistration(
        InstallPaths paths,
        EnvironmentRegistry registry,
        string[] args
    )
    {
        string name = args[2];
        bool adding = args is ["environment", "register", ..];
        using FileStream? offline = adding ? null : Offline(paths);
        if (!adding)
            RequireIdleStore(paths.Data);
        switch (args)
        {
            case ["workspace", "register", _, var directory]:
                if (
                    File.Exists(Path.Combine(WorkspaceTools.Root(paths.Data), name + ".workspace"))
                    || registry.Projects.ContainsKey(name)
                )
                    throw new InvalidDataException("Duplicate workspace.");
                Mount project = EnvironmentRegistry.Inspect(directory);
                registry.ValidateNew(project, paths.Data, paths.ConfigDir);
                registry.Projects.Add(name, project);
                break;
            case ["environment", "retire", _]:
                if (!registry.Environments.Remove(name))
                    throw new InvalidDataException("Unknown environment.");
                break;
            case ["environment", "register" or "update", _, var storage, ..]:
                RegisterEnvironment(paths, registry, args, storage);
                break;
            default:
                throw new InvalidDataException(
                    "Expected environment list, register, update or retire."
                );
        }
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(registry);
        if (
            bytes.Length > 65536
            || registry.Projects.Count > 16
            || registry.Environments.Count > 32
        )
            throw new InvalidDataException("Environment registry capacity exceeded.");
        // Never inherit values left behind by an interrupted retirement.
        if (adding)
            File.Delete(CommandVariables.FilePath(paths.Data, name));
        PrivateFiles.Write(EnvironmentRegistry.FilePath(paths.Data), bytes);
        if (args is ["environment", "retire", _])
            File.Delete(CommandVariables.FilePath(paths.Data, name));
        Console.WriteLine("Registration saved. Check resource grants before use.");
        return 0;
    }

    private static int ChangeVariable(
        InstallPaths paths,
        EnvironmentRegistry registry,
        string[] args
    )
    {
        string id = args[2];
        if (!registry.Environments.ContainsKey(id))
            throw new InvalidDataException("Unknown environment.");
        string path = CommandVariables.FilePath(paths.Data, id);
        Dictionary<string, CommandVariable> values = CommandVariables.Read(paths.Data, id);
        switch (args)
        {
            case ["environment", "set", _, _] or ["environment", "set", _, _, "--sensitive"]:
                string key = args[3];
                char[] buffer = new char[CommandVariables.MaximumBytes + 1];
                int length = Console.In.ReadBlock(buffer, 0, buffer.Length);
                string value = new(buffer, 0, length);
                CommandVariables.Validate(key, value);
                values[key] = new(value, args.Length == 5);
                break;
            case ["environment", "unset", _, var name]:
                values.Remove(name);
                break;
            default:
                throw new InvalidDataException("Expected environment set or unset ID NAME.");
        }
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(values);
        if (bytes.Length > CommandVariables.MaximumBytes)
            throw new InvalidDataException("Environment variable capacity exceeded.");
        PrivateFiles.Write(path, bytes);
        return 0;
    }

    private static void RequireIdleStore(string data)
    {
        string db = Path.Combine(data, "orux.db");
        if (File.Exists(db))
        {
            using var connection = new SqliteConnection(
                new SqliteConnectionStringBuilder
                {
                    DataSource = db,
                    Mode = SqliteOpenMode.ReadOnly,
                }.ToString()
            );
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT 1 FROM sqlite_master WHERE name='checkouts'";
            if (command.ExecuteScalar() != null)
            {
                command.CommandText = "SELECT 1 FROM checkouts WHERE holder IS NOT NULL";
                if (command.ExecuteScalar() != null)
                    throw new InvalidDataException("An execution still owns checkout.");
            }
            command.CommandText =
                "SELECT 1 FROM runs WHERE state IN "
                    + "('queued','running','resuming','suspended','cancelling','uncertain') "
                    + "LIMIT 1";
            if (command.ExecuteScalar() != null)
                throw new InvalidDataException(
                    "Drain active and resolve uncertain runs before changing resource policy."
                );
        }
    }

    private static void RegisterEnvironment(
        InstallPaths paths,
        EnvironmentRegistry registry,
        string[] args,
        string storage
    )
    {
        string name = args[2];
        if (registry.Environments.ContainsKey(name) != (args[1] == "update"))
            throw new InvalidDataException(
                "Use register for new environments or update for existing ones."
            );
        string? workspace = null;
        string access = "none";
        Dictionary<string, string> shared = [];
        int options = args.Skip(4)
            .TakeWhile(a => !a.StartsWith("--", StringComparison.Ordinal))
            .Count();
        if (
            options == 2
            && args[5] is "read" or "write"
            && registry.Projects.ContainsKey(args[4])
        )
        {
            workspace = args[4];
            access = args[5];
        }
        else if (options != 0)
            throw new InvalidDataException(
                "Expected registered workspace and read or write."
            );
        List<string> programs = [];
        string[] flags = args.Skip(4 + options).ToArray();
        bool shell = flags.Contains("--grant-shell");
        bool network = flags.Contains("--allow-network");
        bool github = flags.Contains("--inherit-github-auth");
        ValidateNetwork(network, github);
        string[] switches =
        [
            "--grant-shell", "--grant-environment", "--allow-network",
            "--inherit-guidance", "--inherit-github-auth",
        ];
        int seconds = ParseEnvironmentOptions(
            flags.Where(flag => !switches.Contains(flag)),
            workspace,
            shared,
            programs
        );
        Mount home = EnvironmentRegistry.Inspect(storage);
        registry.ValidateNew(home, paths.Data, paths.ConfigDir, name);
        Mount[] mounts = programs.Select(path => EnvironmentRegistry.Inspect(path)).ToArray();
        registry.ValidatePrograms(mounts, paths.Data, paths.ConfigDir, home);
        registry.Environments[name] = new(
            name,
            home,
            workspace,
            access,
            Guid.NewGuid().ToString("N"),
            shared,
            seconds,
            mounts
        )
        {
            GrantEnvironment = shell || flags.Contains("--grant-environment"),
            GrantShell = shell,
            AllowNetwork = network,
            InheritGitHubAuth = github,
            InheritGuidance = flags.Contains("--inherit-guidance"),
        };
    }

    private static void ValidateNetwork(bool network, bool github)
    {
        if (github && !network)
            throw new InvalidDataException("GitHub authentication requires --allow-network.");
        if (network && !OperatingSystem.IsLinux())
            throw new InvalidDataException("External networking requires Linux MXC.");
    }

    private static int ParseEnvironmentOptions(
        IEnumerable<string> arguments,
        string? workspace,
        Dictionary<string, string> shared,
        List<string> programs
    )
    {
        int seconds = 30;
        foreach (string option in arguments)
        {
            string[] pair = option.Split('=', 2);
            if (pair is ["--programs", var path])
            {
                programs.Add(path);
                continue;
            }
            if (
                pair is ["--timeout", var duration]
                && int.TryParse(duration, out seconds)
                && seconds is >= 1 and <= 600
            )
                continue;
            if (
                workspace == null
                || pair is not ["--share-read" or "--share-write", var relative]
                || !AddSharedLocation(shared, relative, pair[0])
            )
                throw new InvalidDataException(
                    "Use --programs=/path, --timeout=1..600, --share-read=relative/path or "
                        + "--share-write=relative/path with a workspace."
                );
        }
        return seconds;
    }

    private static bool AddSharedLocation(
        Dictionary<string, string> shared,
        string relative,
        string option
    ) =>
        shared.Count < 16
        && Core.EnvironmentPolicy.ValidLocation(relative)
        && shared.TryAdd(relative, option == "--share-write" ? "write" : "read");
}
