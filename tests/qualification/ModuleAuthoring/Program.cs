using Orux.Hosting;
using Orux.Workflows;
using Qualification;

List<IOruxModule> modules = SelectModules(args);
if (Environment.GetEnvironmentVariable("ORUX_TEST_TOOLS") == "1")
    modules = [new Orux.Tools.LocalToolsModule(), new ToolFixtures(), new Orux.AI.AiModule()];
if (args is ["--session-crash", var point])
    modules = [new SessionCrash(point)];
if (args.Contains("--ai"))
    modules.Add(new Orux.AI.AiModule());
await HostApplication.RunAsync(args.FirstOrDefault() == "--admin" ? args : [], modules: modules);

static List<IOruxModule> SelectModules(string[] args)
{
    if (args.Contains("--fail-native-save") || args.Contains("--pause-background-completion"))
        return [new ManifestModule(false, false, false), new CheckpointProbe(args.Contains("--fail-native-save"))];
    if (args.Contains("--crash-background-receipt"))
        return [new ManifestModule(false, false, false), new SessionCrash("after-receipt")];
    if (args.Contains("--crash-delivery"))
        return [new SessionCrash("after-delivery")];
    if (args.Any(a => a.EndsWith("-probe") || a.StartsWith("--crash-")
        || a is "--pause-background-completion" or "--fail-native-save"))
        throw new NotSupportedException("This probe targets the retired engine.");
    if (args.Contains("--omit"))
        return [];
    return
    [
        new ManifestModule(
            args.Contains("--grant"),
            args.Contains("--unsupported"),
            args.Contains("--unsupported-attribute")
        )
    ];
}
