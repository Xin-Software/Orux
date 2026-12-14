using Orux.Tools;
using Orux.Hosting;
using Orux.AI;

await HostApplication.RunAsync(
    args,
    modules: [new LocalToolsModule(), new DelegationModule(), new AiModule()]
);
