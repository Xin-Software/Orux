using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Orux.Application;

public abstract partial class ApplicationLedger
{
    private static class ProjectionRegistration<TLedger> where TLedger : ApplicationLedger
    {
        internal static void Register(IServiceCollection services)
        {
            Add<IBeliefRevisionProjection>(services, db => db.Resolve<BeliefRevision>());
            Add<IBrainStimulusProjection>(services, db => db.Resolve<BrainStimulus>());
            Add<IConversationAttentionProjection>(
                services,
                db => db.Resolve<ConversationAttention>());
            Add<IDiscoveryCycleProjection>(services, db => db.Resolve<DiscoveryCycle>());
            Add<IEffortHistoryProjection>(services, db => db.Resolve<EffortHistory>());
            Add<IExperimentReviewsProjection>(services, db => db.Resolve<ExperimentReviews>());
            Add<IAccountingProjection>(services, db => db.Resolve<LedgerAccounting>());
            Add<IConversationProjection>(services, db => db.Resolve<LedgerConversation>());
            Add<ISessionsProjection>(services, db => db.Resolve<LedgerSessions>());
            Add<IToolOperationsProjection>(services, db => db.Resolve<LedgerToolOperations>());
            Add<IMemoryRecallIndexProjection>(services, db => db.Resolve<MemoryRecallIndex>());
            Add<IProcedureAuthorityProjection>(services, db => db.Resolve<ProcedureAuthority>());
            Add<IPublicationPolicyProjection>(services, db => db.Resolve<PublicationPolicy>());
            Add<IWorkflowCallsProjection>(services, db => db.Resolve<WorkflowCalls>());
        }

        private static void Add<T>(IServiceCollection services, Func<TLedger, T> resolve)
            where T : class =>
            services.TryAddSingleton(sp => resolve(sp.GetRequiredService<TLedger>()));
    }
}
