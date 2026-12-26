namespace Orux.Persistence.Sqlite;

internal sealed class UsageStore(SqliteWriteContext db)
{
    internal SectionReportsMap SectionReports { get; } = new(db);
    internal PromptChangesMap PromptChanges { get; } = new(db);
    internal CacheWritesMap CacheWrites { get; } = new(db);
    internal UsageDetailMap UsageDetail { get; } = new(db);
    internal AttemptsMap Attempts { get; } = new(db);
    internal BrainLimitsMap BrainLimits { get; } = new(db);
    internal ActionProposalsMap ActionProposals { get; } = new(db);
    internal BudgetWaitsMap BudgetWaits { get; } = new(db);
    internal CommandDigestsMap CommandDigests { get; } = new(db);
    internal OperatingAdmissionsMap OperatingAdmissions { get; } = new(db);
    internal CompletedLeasesMap CompletedLeases { get; } = new(db);
    internal OperatingPeriodsMap OperatingPeriods { get; } = new(db);
    internal OperatingHoldsMap OperatingHolds { get; } = new(db);
    internal WeeklyChargesMap WeeklyCharges { get; } = new(db);
    internal OutputLimitsMap OutputLimits { get; } = new(db);
    internal ModelEvidenceMap ModelEvidence { get; } = new(db);
    internal RecallReceiptsMap RecallReceipts { get; } = new(db);
    internal RecallDeliveriesMap RecallDeliveries { get; } = new(db);
    internal RecallAmbiguitiesMap RecallAmbiguities { get; } = new(db);
}
