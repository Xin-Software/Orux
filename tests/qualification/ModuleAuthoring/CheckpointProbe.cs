using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Resources;
using System.Text.Json;
using Orux.Workflows;

namespace Qualification;

internal sealed class CheckpointProbe(bool fail) : IOruxModule
{
    public void RegisterActivities(ActivityRegistry registry)
    {
    }

    public void Configure(
        IServiceCollection services,
        Catalog catalog,
        string stateDirectory,
        IConfiguration config) => services.AddSingleton<ICheckpoints>(
            sp => new Probe(
                sp.GetRequiredService<ApplicationRuntime>().Checkpoints, stateDirectory, fail));

    private sealed class Probe(ICheckpoints inner, string directory, bool fail) : ICheckpoints
    {
        public string? Read(string run) => inner.Read(run);

        public string? Receipt(string run, string visit) => inner.Receipt(run, visit);

        public void Complete(string run, string visit, string body) =>
            inner.Complete(run, visit, body);

        public void Save(string run, long expected, string body, bool observed)
        {
            using JsonDocument document = JsonDocument.Parse(body);
            if (document.RootElement.GetProperty("subStatus").GetInt32() != 0)
            {
                if (fail && File.Exists(Path.Combine(directory, "fail-save")))
                {
                    File.WriteAllText(Path.Combine(directory, "fail-save.observed"), "");
                    throw new JsonException("Injected checkpoint failure.");
                }
                if (!fail)
                {
                    File.WriteAllText(Path.Combine(directory, "background-ready"), "");
                    if (!SpinWait.SpinUntil(
                        () => File.Exists(Path.Combine(directory, "background-release")),
                        15000))
                        throw new TimeoutException();
                }
            }
            inner.Save(run, expected, body, observed);
        }
    }
}
