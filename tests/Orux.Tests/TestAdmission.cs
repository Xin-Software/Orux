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
}
