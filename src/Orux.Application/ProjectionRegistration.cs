using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Orux.Application;

public abstract partial class ApplicationLedger
{
    private static class ProjectionRegistration<TLedger> where TLedger : ApplicationLedger
    {
        internal static void Register(IServiceCollection services)
        {
            Add<IBeliefRevisionProjection>(services, db => db.runtime.Learning.Beliefs);
            Add<IBrainStimulusProjection>(services, db => db.runtime.Brain.Stimuli);
            Add<IConversationAttentionProjection>(services, db => db.runtime.Attention);
            Add<IDiscoveryCycleProjection>(services, db => db.runtime.Discovery);
            Add<IEffortHistoryProjection>(services, db => db.runtime.Effort);
            Add<IExperimentReviewsProjection>(services, db => db.runtime.Learning.Experiments);
            Add<IAccountingProjection>(services, db => db.runtime.Accounting);
            Add<IConversationProjection>(services, db => db.runtime.Conversation);
            Add<ISessionsProjection>(services, db => db.runtime.Sessions);
            Add<IToolOperationsProjection>(services, db => db.runtime.Tools);
            Add<IMemoryRecallIndexProjection>(services, db => db.runtime.Memory);
            Add<IProcedureAuthorityProjection>(services, db => db.runtime.Learning.Procedures);
            Add<IPublicationPolicyProjection>(services, db => db.runtime.Learning.Publications);
            Add<IWorkflowCallsProjection>(services, db => db.runtime.Calls);
        }

        private static void Add<T>(IServiceCollection services, Func<TLedger, T> resolve)
            where T : class =>
            services.TryAddSingleton(sp => resolve(sp.GetRequiredService<TLedger>()));
    }
}
