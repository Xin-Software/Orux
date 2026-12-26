using Orux.Core;

namespace Orux.Application.Ledger;

internal sealed class UsageStore(LedgerSession db)
{
    internal AttemptsMap Attempts => db.Storage.Usage.Attempts;
    internal BudgetWaitsMap BudgetWaits => db.Storage.Usage.BudgetWaits;
    internal OperatingAdmissionsMap OperatingAdmissions => db.Storage.Usage.OperatingAdmissions;
    internal OperatingPeriodsMap OperatingPeriods => db.Storage.Usage.OperatingPeriods;
    internal OperatingHoldsMap OperatingHolds => db.Storage.Usage.OperatingHolds;
    internal WeeklyChargesMap WeeklyCharges => db.Storage.Usage.WeeklyCharges;
    internal ModelEvidenceMap ModelEvidence => db.Storage.Usage.ModelEvidence;
    internal RecallReceiptsMap RecallReceipts => db.Storage.Usage.RecallReceipts;
    internal RecallDeliveriesMap RecallDeliveries => db.Storage.Usage.RecallDeliveries;
    internal RecallAmbiguitiesMap RecallAmbiguities => db.Storage.Usage.RecallAmbiguities;
    internal void Report(string attempt, long? cached, long? reasoning, CacheWrites? writes)
    {
        if (Attempts.Report(
            attempt,
            cached,
            reasoning,
            writes?.Total,
            writes?.Short,
            writes?.Extended) != 1)
            throw new InvalidOperationException("settlement_conflict");
    }
}
