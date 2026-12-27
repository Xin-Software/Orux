namespace Orux.Application.Persistence;

/// <summary>Reads execution projections.</summary>
public interface IExecutionReader
{
    /// <summary>Returns protects provider for runs.</summary>
    bool ProtectsProvider(string name);
    /// <summary>Returns admission receipt for runs.</summary>
    List<AdmissionReceiptProjection> AdmissionReceipt(string child, string parent);
    /// <summary>Returns checkout tree for runs.</summary>
    List<CheckoutTreeProjection> CheckoutTree(string root);
    /// <summary>Returns current work for runs.</summary>
    List<CurrentWorkProjection> CurrentWork(string run, string? id);
    /// <summary>Returns execution for runs.</summary>
    List<ExecutionProjection> Execution(string id);
    /// <summary>Returns executions for runs.</summary>
    List<ExecutionsProjection> Executions(
        string owner,
        long cursor,
        string? workflow,
        string? status,
        int pageLimit);
    /// <summary>Returns expire executions for runs.</summary>
    List<ExpireExecutionsProjection> ExpireExecutionsRuns(string cutoff);
    /// <summary>Gets owner by identifier.</summary>
    string? GetOwnerById(string parent);
    /// <summary>Gets prompt by identifier.</summary>
    string? GetPromptById(string run);
    /// <summary>Gets record revision by identifier.</summary>
    long? GetRecordRevisionById(string run);
    /// <summary>Gets session by identifier.</summary>
    string? GetSessionById(string id);
    /// <summary>Gets state by identifier.</summary>
    string? GetStateById(string run);
    /// <summary>Gets updated by identifier.</summary>
    string? GetUpdatedById(string runId);
    /// <summary>Gets version by identifier.</summary>
    string? GetVersionById(string run);
    /// <summary>Gets workflow by identifier.</summary>
    string? GetWorkflowById(string run);
    /// <summary>Returns history for runs.</summary>
    List<HistoryProjection> History(string owner, string workflow, int limit);
    /// <summary>Reads runs data for executions.</summary>
    long? ReadExecutions(string owner, string after);
    /// <summary>Owns run.</summary>
    bool OwnsRun(string run, string owner);
    /// <summary>Reads runs data for issue.</summary>
    string? ReadIssue(string run);
    /// <summary>Reads runs data for objective progress.</summary>
    long? ReadObjectiveProgress(string run);
    /// <summary>Reads runs data for receive event.</summary>
    string? ReadReceiveEventRuns(string run);
    /// <summary>Reads runs data for remaining age.</summary>
    string? ReadRemainingAge(string runId);
    /// <summary>Reads runs data for workspace.</summary>
    string? ReadWorkspace(string run);
    /// <summary>Finds source run.</summary>
    bool FindSourceRun(string owner, string run);
    /// <summary>Records change.</summary>
    ExecutionRecordChange? RecordChange(string run, string owner);
    /// <summary>Resolves environment.</summary>
    List<ResolveEnvironmentProjection> ResolveEnvironment(string id);
    /// <summary>Returns selected workspace for runs.</summary>
    List<SelectedWorkspaceProjection> SelectedWorkspace(string id);
    /// <summary>Returns session queue changed for runs.</summary>
    List<string> SessionQueueChanged(string run);
    /// <summary>Gets revision by run.</summary>
    string? GetRevisionByRun(string id);
    /// <summary>Gets reason by run.</summary>
    string? GetReasonByRun(string id);
    /// <summary>Reads runs data for tree activity charges.</summary>
    long ReadTreeActivityCharges(string ancestor);
    /// <summary>Checks for external failures in runs.</summary>
    bool HasExternalFailures(string id);
    /// <summary>Checks for remote cancellations in runs.</summary>
    bool HasRemoteCancellations(string id);
    /// <summary>Gets checkpoint by run.</summary>
    string? GetCheckpointByRun(string id);
    /// <summary>Returns execution pressure for runs.</summary>
    List<PinnedLimitsProjection> ExecutionPressureRuns(string id);
    /// <summary>Returns prior mutation for mutation receipts.</summary>
    List<PriorMutationProjection> PriorMutation(string run, string visit);
    /// <summary>Returns resolved for resolutions.</summary>
    List<ResolvedProjection> Resolved(string run);
    /// <summary>Gets event by run.</summary>
    string? GetEventByRun(string run);
    /// <summary>Gets value by run.</summary>
    string? GetValueByRun(string run);
    /// <summary>Reads inbox data for receive event.</summary>
    string? ReadReceiveEventInbox(string id);
    /// <summary>Returns annotations for annotations.</summary>
    List<AnnotationsProjection> Annotations(string run);
    /// <summary>Next annotation sequence.</summary>
    long NextAnnotationSequence(string run);
    /// <summary>Counts run.</summary>
    long CountRun(string run);
    /// <summary>Returns metrics for metrics.</summary>
    List<MetricsProjection> Metrics(string run);
    /// <summary>Next metric sequence.</summary>
    long NextMetricSequence(string run);
    /// <summary>Cancels child invocations.</summary>
    List<CancelChildrenProjection> CancelChildren(string id);
    /// <summary>Cancels the visit.</summary>
    List<CancelVisitProjection> CancelVisit(string run, string visit);
    /// <summary>Returns child invocations for invocations.</summary>
    List<long> ChildInvocations(string parent, long cursor, int pageLimit);
    /// <summary>Returns child projection changed for invocations.</summary>
    List<string> ChildProjectionChanged(string run);
    /// <summary>Returns descendant projection changed for invocations.</summary>
    List<string> DescendantProjectionChanged(string run);
    /// <summary>Gets binding by child.</summary>
    string? GetBindingByChild(string run);
    /// <summary>Gets depth by child.</summary>
    long? GetDepthByChild(string parent);
    /// <summary>Gets root by child.</summary>
    string? GetRootByChild(string parent);
    /// <summary>Checks for matching child records in invocations.</summary>
    bool HasChild(string run);
    /// <summary>Checks for matching parent records in invocations.</summary>
    bool HasParent(string parent);
    /// <summary>Returns invocation policy current for invocations.</summary>
    List<InvocationPolicyCurrentProjection> InvocationPolicyCurrent(string run);
    /// <summary>Returns objective progress for invocations.</summary>
    List<ObjectiveProgressProjection> ObjectiveProgressInvocations(string run);
    /// <summary>Returns outstanding delegates for invocations.</summary>
    List<string> OutstandingDelegates(string root);
    /// <summary>Has ambiguous effects.</summary>
    bool HasAmbiguousEffects(string run);
    /// <summary>Reads invocations data for approved task session.</summary>
    bool IsTaskSession(string run, string session);
    /// <summary>Reads invocations data for await allowance.</summary>
    bool HasExhaustedBudget(string runId);
    /// <summary>Find budget root.</summary>
    string? FindBudgetRoot(string run);
    /// <summary>Reads invocations data for capacity wait.</summary>
    string? ReadCapacityWait(string root);
    /// <summary>Reads invocations data for check call limits.</summary>
    bool HasStoppedAncestor(string parent);
    /// <summary>Counts active descendants.</summary>
    long CountActiveDescendants(string root);
    /// <summary>Counts descendants.</summary>
    long CountDescendants(string root);
    /// <summary>Reads invocations data for child invocations.</summary>
    long? ReadChildInvocations(string parent, string after);
    /// <summary>Reads invocations data for claim.</summary>
    bool HasUnconsumedCalls(string runId);
    /// <summary>Reads invocations data for delegate session.</summary>
    bool HasOutstandingDelegate(string session, string root);
    /// <summary>Has invocation.</summary>
    bool HasInvocation(
        string prior,
        string binding,
        string input,
        string? revision,
        string bookmark);
    /// <summary>Reads invocations data for existing call child.</summary>
    string? ReadExistingCallChild(string parent, string visit, string callKey);
    /// <summary>Reads invocations data for forecast.</summary>
    bool HasForecastCall(string run, string key);
    /// <summary>Has unsettled children.</summary>
    bool HasUnsettledChildren(string parent, string visit);
    /// <summary>Checks for unsettled descendants.</summary>
    bool HasUnsettledDescendants(string parent);
    /// <summary>Reads invocations data for invocations page.</summary>
    List<InvocationsPageProjection> ReadInvocationsPage(
        string parent,
        string? visit,
        string? bookmark,
        long? after,
        int? limit);
    /// <summary>Matches bookmark.</summary>
    bool MatchesBookmark(string parent, string visit, string bookmark);
    /// <summary>Has parent bookmark.</summary>
    bool HasParentBookmark(string parent, string visit, string bookmark);
    /// <summary>Reads invocations data for notify caller.</summary>
    string? ReadNotifyCaller(string id);
    /// <summary>Reads invocations data for session run.</summary>
    string? ReadSessionRun(string run);
    /// <summary>Reads invocations data for subscribe workflow.</summary>
    bool IsIndependentInvocation(string run);
    /// <summary>Count tree tool admissions.</summary>
    long CountTreeToolAdmissions(string ancestor);
    /// <summary>Is waiting.</summary>
    bool IsWaiting(string parent, string visit);
    /// <summary>Returns ready for invocations.</summary>
    bool Ready(string parent, string visit);
    /// <summary>Returns shared call budget changed for invocations.</summary>
    List<string> SharedCallBudgetChanged(string root);
    /// <summary>Returns task interactions for invocations.</summary>
    List<TaskInteractionsProjection> TaskInteractions(long offset);
    /// <summary>Returns task status for invocations.</summary>
    List<TaskStatusProjection> TaskStatus(
        long offset,
        string workflowPrefix,
        string? parent,
        string? key);
    /// <summary>Returns trace parent for invocations.</summary>
    List<TraceParentProjection> TraceParent(string run);
    /// <summary>Returns outstanding work for workflow subscriptions.</summary>
    List<OutstandingWorkProjection> OutstandingWork(string thread);
    /// <summary>Reads workflow subscriptions data for notify subscribers.</summary>
    string? ReadNotifySubscribers(string run);
    /// <summary>Returns workflow subscriptions for workflow subscriptions.</summary>
    List<WorkflowSubscriptionsProjection> WorkflowSubscriptions(
        string thread);
    /// <summary>Returns answered for block questions.</summary>
    List<AnsweredProjection> Answered(string run);
    /// <summary>Returns expire executions for block questions.</summary>
    List<string> ExpireExecutionsBlockQuestions(string expires);
    /// <summary>Returns questions for block questions.</summary>
    List<QuestionsProjection> Questions(string owner, string? id, string? run);
    /// <summary>Pending question id.</summary>
    string? PendingQuestionId(string run, string v);
    /// <summary>Reads block questions data for question answer.</summary>
    string? ReadQuestionAnswer(string visit);
    /// <summary>Reads block questions data for resolved visit.</summary>
    string? ReadResolvedVisit(string v, string run);
    /// <summary>Response key.</summary>
    string? ResponseKey(string id, string owner);
    /// <summary>Returns execution pressure for activity occurrences.</summary>
    List<string> ExecutionPressureActivityOccurrences(string run);
    /// <summary>Gets number by visit.</summary>
    long? GetNumberByVisit(string visit);
    /// <summary>Gets run by visit.</summary>
    string? GetRunByVisit(string visit);
    /// <summary>Returns objective progress for activity occurrences.</summary>
    List<string> ObjectiveProgressActivityOccurrences(string run);
    /// <summary>Returns occurrence for activity occurrences.</summary>
    List<OccurrenceProjection> Occurrence(string run, string id);
    /// <summary>Returns occurrences for activity occurrences.</summary>
    List<OccurrenceProjection> Occurrences(
        string run,
        long cursor,
        int pageLimit);
    /// <summary>Reads activity occurrences data for execution pressure.</summary>
    string? ReadExecutionPressure(string run);
    /// <summary>Reads activity occurrences data for model binding.</summary>
    string? ReadModelBinding(string? visit, string run);
    /// <summary>Reads activity occurrences data for occurrences.</summary>
    long? ReadOccurrences(string run, string after);
    /// <summary>Returns evidence value for occurrence evidence.</summary>
    List<EvidenceValueProjection> EvidenceValue(
        string occurrence,
        string direction,
        string port,
        string run);
    /// <summary>Reads block values data for assign typed variable.</summary>
    string? ReadAssignTypedVariable(string run, string? variableKey);
    /// <summary>Reads block values data for block value.</summary>
    string? ReadBlockValue(string run, string name);
    /// <summary>Reads block values data for existing call.</summary>
    string? ReadExistingCallBlockValues(string prior);
    /// <summary>Reads the terminal outcome selected by the workflow.</summary>
    string? ReplyOutcome(string run);
    /// <summary>Reads execution catalog data for record environments.</summary>
    string? ReadRecordEnvironments();
}

/// <summary>Persists execution changes in the command transaction.</summary>
public interface IExecutionStore : IExecutionReader
{
    /// <summary>Assign session.</summary>
    void AssignSession(string root, string session);
    /// <summary>Change state.</summary>
    void ChangeState(string id, string state, string? result, string updated);
    /// <summary>Replaces checkpoint.</summary>
    void ReplaceCheckpoint(string run, string checkpointAt);
    /// <summary>Advance record revision.</summary>
    void AdvanceRecordRevision(string run);
    /// <summary>Record environment changes.</summary>
    void RecordEnvironmentChanges(string revision, string previous);
    /// <summary>Replaces reason.</summary>
    void ReplaceReason(string run, string reason);
    /// <summary>Returns try set reason for runs.</summary>
    int TrySetReason(string run, string reason);
    /// <summary>Returns clear quiet for runs.</summary>
    void ClearQuiet(string id);
    /// <summary>Marks quiet.</summary>
    void MarkQuiet(string id);
    /// <summary>Returns charge activation for runs.</summary>
    void ChargeActivation(string id);
    /// <summary>Marks external failure.</summary>
    void MarkExternalFailure(string id);
    /// <summary>Marks remote cancelled.</summary>
    void MarkRemoteCancelled(string id);
    /// <summary>Sets remote checkpoint.</summary>
    void SetRemoteCheckpoint(string id, string? checkpoint);
    /// <summary>Pins execution limits.</summary>
    void PinExecutionLimits(string id, int calls, int tools, int activities);
    /// <summary>Inserts mutation receipts data for assign typed variable.</summary>
    void RecordVariableMutation(
        string run,
        string visit,
        string? variable,
        string value);
    /// <summary>Write resolution.</summary>
    void WriteResolution(
        string run,
        string type,
        string resourceId,
        string revision);
    /// <summary>Receive event.</summary>
    void ReceiveEvent(
        string eventArg,
        string run,
        string value,
        string digest);
    /// <summary>Annotate.</summary>
    void Annotate(string run, long seq, string actor, string note);
    /// <summary>Record metric.</summary>
    void RecordMetric(string run, string name, double value, long seq);
    /// <summary>Admit child.</summary>
    void AdmitChild(
        string child,
        string parent,
        string root,
        int depth,
        string visit,
        string callKey,
        string binding,
        string? contract,
        string bookmark,
        bool tool,
        string? traceSpan);
    /// <summary>Arm calls.</summary>
    void ArmCalls(string run, string visit);
    /// <summary>Updates invocations data for assign child context.</summary>
    void SetChildContext(string root);
    /// <summary>Cancel invocations.</summary>
    void CancelInvocations(string run, string visit);
    /// <summary>Consume calls.</summary>
    void ConsumeCalls(string parent, string visit);
    /// <summary>Start task.</summary>
    void StartTask(string child);
    /// <summary>Subscribe initiator.</summary>
    void SubscribeInitiator(string run, string eventId);
    /// <summary>Subscribe workflow.</summary>
    void SubscribeWorkflow(string run, string thread);
    /// <summary>Stage question.</summary>
    int StageQuestion(
        string id,
        string run,
        string block,
        string kind,
        string title,
        string description,
        string options,
        string created,
        string expires);
    /// <summary>Stage approval question.</summary>
    void StageApprovalQuestion(
        string id,
        string run,
        string block,
        string title,
        string description,
        string options,
        string created,
        string expires,
        string visit);
    /// <summary>Cancel questions.</summary>
    bool CancelQuestions(string run, string visit);
    /// <summary>Close interaction.</summary>
    bool CloseInteraction(string run, string state);
    /// <summary>Resolve question.</summary>
    void ResolveQuestion(string id, string response, string key, string owner);
    /// <summary>Publish question.</summary>
    bool PublishQuestion(string v, string runId);
    /// <summary>Begin visit.</summary>
    void BeginVisit(
        string run,
        string visit,
        string block,
        string title,
        string started);
    /// <summary>Start activity.</summary>
    void StartActivity(
        string run,
        string visit,
        string block,
        string started,
        string status,
        string? completed,
        double duration,
        int activations,
        string? title);
    /// <summary>Finish activity.</summary>
    void FinishActivity(
        string run,
        string ownerOccurrence,
        string now,
        string path,
        string phase);
    /// <summary>Record compaction.</summary>
    void RecordCompaction(string run, string visit, string compaction);
    /// <summary>Record semantics.</summary>
    void RecordSemantics(
        string run,
        string visit,
        string contributions);
    /// <summary>Sets behavior.</summary>
    void SetBehavior(
        string run,
        string visit,
        string recovery);
    /// <summary>Sets binding.</summary>
    void SetBinding(string run, string visit, string binding);
    /// <summary>Adds outcome.</summary>
    void AddOutcome(string run, string visit, string? value);
    /// <summary>Sets continuation.</summary>
    void SetContinuation(
        string run,
        string visit,
        string continuation);
    /// <summary>Sets provenance field.</summary>
    void SetProvenanceField(
        string run,
        string visit,
        string path,
        string payload);
    /// <summary>Record operational result.</summary>
    int RecordOperationalResult(
        string run,
        string visit,
        string kind,
        string behavior,
        string payload);
    /// <summary>Record refusal.</summary>
    void RecordRefusal(
        string run,
        string? visit,
        int limit,
        int requested,
        string unit,
        long remaining);
    /// <summary>Record window.</summary>
    void RecordWindow(
        string run,
        string visit,
        string attempt,
        int estimate,
        int? window);
    /// <summary>Write evidence.</summary>
    int WriteEvidence(
        string visit,
        string direction,
        string port,
        string availability,
        string? value,
        string resultCase,
        long? payloadId);
    /// <summary>Expire evidence.</summary>
    void ExpireEvidence(string run);
    /// <summary>Inserts block values data for assign typed variable.</summary>
    void SetBlockVariable(string run, string? name, string value);
    /// <summary>Put block value.</summary>
    int PutBlockValue(string run, string name, string? value);
    /// <summary>Sets the initial value when a run has no assignment yet.</summary>
    void InitializeVariable(string run, string? name, string value);
    /// <summary>Save selection.</summary>
    void SaveSelection(string run, string value);
    /// <summary>Loads the accepted visit and its optional outcome.</summary>
    WorkflowReply? LoadReply(string run);
    /// <summary>Reserves the only reply for this run and stores its outcome.</summary>
    void SaveReply(WorkflowReply reply);
    /// <summary>Record environments.</summary>
    int RecordEnvironments(string? resources);
    /// <summary>Release dispatch.</summary>
    void ReleaseDispatch(string run);
    /// <summary>Claim dispatch.</summary>
    void ClaimDispatch(string run);

    /// <summary>Reuses an identical payload within one run or persists it once.</summary>
    long StoreEvidence(string run, byte[] digest, string body);
}
