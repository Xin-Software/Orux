using Orux.Core;

namespace Orux.Application.Access;

/// <summary>Provides grant authority operations.</summary>
public sealed partial class GrantAuthority
{
    private readonly ICommandBus commands;
    private readonly IExecutionStore executionData;
    private readonly IGrantStore grantData;
    private readonly ILedgerSynchronization synchronization;
    private readonly BrainPolicy Policy;
    private readonly Catalog Catalog;
    private readonly GrantAccessReader grantAccessReader;

    internal GrantAuthority(
        ICommandBus commands,
        IExecutionStore executionData,
        IGrantStore grantData,
        ILedgerSynchronization synchronization,
        BrainPolicy Policy,
        Catalog Catalog,
        GrantAccessReader grantAccessReader)
    {
        this.commands = commands;
        this.executionData = executionData;
        this.grantData = grantData;
        this.synchronization = synchronization;
        this.Policy = Policy;
        this.Catalog = Catalog;
        this.grantAccessReader = grantAccessReader;
    }
}
