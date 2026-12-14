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
if (args.Contains("--completion-probe"))
    modules.Add(new CompletionProbe());
if (args.Contains("--fail-native-save"))
    modules.Add(new PersistenceFailure());
if (args.Contains("--history-probe"))
    modules.Add(new HistoryProbe());
if (args.Contains("--persistence-probe"))
    modules.Add(new PersistenceProbe(args));
await HostApplication.RunAsync(args.FirstOrDefault() == "--admin" ? args : [], modules: modules);

static List<IOruxModule> SelectModules(string[] args)
{
    if (args.Contains("--pause-background-completion"))
        return [new ManifestModule(false, false, false), new BackgroundResumeGate()];
    if (args.Contains("--crash-background-receipt"))
        return [new ManifestModule(false, false, false), new BackgroundReceiptCrash()];
    if (args.Contains("--crash-delivery"))
        return [new DeliveryCrash()];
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
