using Microsoft.Extensions.DependencyInjection;
using Orux.Application;
using Orux.Application.RunCommands;
using Orux.Core;
using Orux.Hosting;
using Orux.Persistence.Sqlite;

namespace Orux.Tests;

internal static class TestAdmission
{
    internal static Run Admit(this SqliteDatabase db, string owner, Submission input)
    {
        using ServiceProvider services = new ServiceCollection().AddSingleton(db)
            .AddOruxApplication().BuildServiceProvider();
        ICommandBus commands = services.GetRequiredService<ICommandBus>();
        return commands.Send<AdmitRun, Run>(new(owner, input)).Value;
    }
}
