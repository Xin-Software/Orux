using Microsoft.Extensions.DependencyInjection;
using Orux.Application;

namespace Orux.Tests;

internal static class TestAdmission
{
    internal static Run Admit(this ApplicationRuntime db, string owner, Submission input)
    {
        using ServiceProvider services = new ServiceCollection().AddSingleton(db)
            .AddOruxApplication().BuildServiceProvider();
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        return commands.Send<AdmitRun, Run>(new(owner, input)).Require();
    }

    internal static Run GetRun(this ApplicationRuntime db, string owner, string id) =>
        db.Queries.Get<GetRunQuery, Run>(new(owner, id)).Require();

    internal static List<Run> ListRuns(this ApplicationRuntime db, string owner) =>
        db.Queries.Get<ListRunsQuery, List<Run>>(new(owner)).Require();

    internal static Run CancelRun(this ApplicationRuntime db, string owner, string id) =>
        db.Commands.Send<CancelRunCommand, Run>(new(owner, id)).Require();

    internal static Run? PriorRun(
        this ApplicationRuntime db,
        string owner,
        string key,
        string fingerprint) =>
        db.Queries.Get<FindPriorRunQuery, Run?>(new(owner, key, fingerprint)).Require();
}
