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
    object? GetOwnerById(string parent);
    /// <summary>Gets prompt by identifier.</summary>
    object? GetPromptById(string run);
    /// <summary>Gets record revision by identifier.</summary>
    object? GetRecordRevisionById(string run);
    /// <summary>Gets session by identifier.</summary>
    object? GetSessionById(string id);
    /// <summary>Gets state by identifier.</summary>
    object? GetStateById(string run);
    /// <summary>Gets updated by identifier.</summary>
    object? GetUpdatedById(string runId);
    /// <summary>Gets version by identifier.</summary>
    object? GetVersionById(string run);
    /// <summary>Gets workflow by identifier.</summary>
    object? GetWorkflowById(string run);
    /// <summary>Returns history for runs.</summary>
    List<HistoryProjection> History(string owner, string workflow, int limit);
    /// <summary>Reads runs data for executions.</summary>
    object? ReadExecutions(string owner, string after);
    /// <summary>Reads runs data for get usage.</summary>
    long? ReadGetUsage(string run, string owner);
    /// <summary>Reads runs data for issue.</summary>
    object? ReadIssue(string run);
    /// <summary>Reads runs data for objective progress.</summary>
    object? ReadObjectiveProgress(string run);
    /// <summary>Reads runs data for receive event.</summary>
    object? ReadReceiveEventRuns(string run);
    /// <summary>Reads runs data for remaining age.</summary>
    object? ReadRemainingAge(string runId);
    /// <summary>Reads runs data for workspace.</summary>
    object? ReadWorkspace(string run);
    /// <summary>Finds source run.</summary>
    long? FindSourceRun(string owner, string run);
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
    long? HasExternalFailures(string id);
    /// <summary>Checks for remote cancellations in runs.</summary>
    long? HasRemoteCancellations(string id);
    /// <summary>Gets checkpoint by run.</summary>
    string? GetCheckpointByRun(string id);
    /// <summary>Returns execution pressure for runs.</summary>
    List<PinnedLimitsProjection> ExecutionPressureRuns(string id);
    /// <summary>Returns prior mutation for mutation receipts.</summary>
    List<PriorMutationProjection> PriorMutation(string run, string visit);
    /// <summary>Returns resolved for resolutions.</summary>
    List<ResolvedProjection> Resolved(string run);
    /// <summary>Gets event by run.</summary>
    object? GetEventByRun(string run);
    /// <summary>Gets value by run.</summary>
    object? GetValueByRun(string run);
    /// <summary>Reads inbox data for receive event.</summary>
    object? ReadReceiveEventInbox(string id);
    /// <summary>Returns annotations for annotations.</summary>
    List<AnnotationsProjection> Annotations(string run);
    /// <summary>Reads annotations data for annotate.</summary>
    object? ReadAnnotate(string run);
    /// <summary>Counts run.</summary>
    object? CountRun(string run);
    /// <summary>Returns metrics for metrics.</summary>
    List<MetricsProjection> Metrics(string run);
    /// <summary>Reads metrics data for record metric.</summary>
    object? ReadRecordMetric(string run);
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
    object? GetBindingByChild(string run);
    /// <summary>Gets depth by child.</summary>
    object? GetDepthByChild(string parent);
    /// <summary>Gets root by child.</summary>
    object? GetRootByChild(string parent);
    /// <summary>Checks for matching child records in invocations.</summary>
    long? HasChild(string run);
    /// <summary>Checks for matching parent records in invocations.</summary>
    long? HasParent(string parent);
    /// <summary>Returns invocation policy current for invocations.</summary>
    List<InvocationPolicyCurrentProjection> InvocationPolicyCurrent(string run);
    /// <summary>Returns objective progress for invocations.</summary>
    List<ObjectiveProgressProjection> ObjectiveProgressInvocations(string run);
    /// <summary>Returns outstanding delegates for invocations.</summary>
    List<string> OutstandingDelegates(string root);
    /// <summary>Reads invocations data for ambiguous effects.</summary>
    long? ReadAmbiguousEffects(string run);
    /// <summary>Reads invocations data for approved task session.</summary>
    long? ReadApprovedTaskSession(string run, string session);
    /// <summary>Reads invocations data for await allowance.</summary>
    long? ReadAwaitAllowance(string runId);
    /// <summary>Reads invocations data for budget root.</summary>
    object? ReadBudgetRoot(string run);
    /// <summary>Reads invocations data for capacity wait.</summary>
    object? ReadCapacityWait(string root);
    /// <summary>Reads invocations data for check call limits.</summary>
    long? ReadCheckCallLimits(string parent);
    /// <summary>Counts active descendants.</summary>
    object? CountActiveDescendants(string root);
    /// <summary>Counts descendants.</summary>
    object? CountDescendants(string root);
    /// <summary>Reads invocations data for child invocations.</summary>
    object? ReadChildInvocations(string parent, string after);
    /// <summary>Reads invocations data for claim.</summary>
    long? ReadClaim(string runId);
    /// <summary>Reads invocations data for delegate session.</summary>
    long? ReadDelegateSession(string session, string root);
    /// <summary>Reads invocations data for existing call.</summary>
    long? ReadExistingCallInvocations(
        string prior,
        string binding,
        string input,
        string? revision,
        string bookmark);
    /// <summary>Reads invocations data for existing call child.</summary>
    object? ReadExistingCallChild(string parent, string visit, string callKey);
    /// <summary>Reads invocations data for forecast.</summary>
    long? ReadForecast(string run, string key);
    /// <summary>Reads invocations data for has unsettled children.</summary>
    long? ReadHasUnsettledChildren(string parent, string visit);
    /// <summary>Reads invocations data for has unsettled children ancestor.</summary>
    long? ReadHasUnsettledChildrenAncestor(string parent);
    /// <summary>Reads invocations data for invocations page.</summary>
    List<InvocationsPageProjection> ReadInvocationsPage(
        string parent,
        string? visit,
        string? bookmark,
        long? after,
        int? limit);
    /// <summary>Reads invocations data for matches bookmark.</summary>
    long? ReadMatchesBookmark(string parent, string visit, string bookmark);
    /// <summary>Reads invocations data for matches bookmark parent.</summary>
    long? ReadMatchesBookmarkParent(string parent, string visit, string bookmark);
    /// <summary>Reads invocations data for notify caller.</summary>
    object? ReadNotifyCaller(string id);
    /// <summary>Reads invocations data for session run.</summary>
    object? ReadSessionRun(string run);
    /// <summary>Reads invocations data for subscribe workflow.</summary>
    long? ReadSubscribeWorkflow(string run);
    /// <summary>Reads invocations data for tree tool admissions.</summary>
    object? ReadTreeToolAdmissions(string ancestor);
    /// <summary>Reads invocations data for waiting.</summary>
    long? ReadWaiting(string parent, string visit);
    /// <summary>Returns ready for invocations.</summary>
    long? Ready(string parent, string visit);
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
    object? ReadNotifySubscribers(string run);
    /// <summary>Returns workflow subscriptions for workflow subscriptions.</summary>
    List<WorkflowSubscriptionsProjection> WorkflowSubscriptions(
        string thread);
    /// <summary>Returns answered for block questions.</summary>
    List<AnsweredProjection> Answered(string run);
    /// <summary>Returns expire executions for block questions.</summary>
    List<string> ExpireExecutionsBlockQuestions(string expires);
    /// <summary>Returns questions for block questions.</summary>
    List<QuestionsProjection> Questions(string owner, string? id, string? run);
    /// <summary>Reads block questions data for have questions.</summary>
    object? ReadHaveQuestions(string run, string v);
    /// <summary>Reads block questions data for question answer.</summary>
    object? ReadQuestionAnswer(string visit);
    /// <summary>Reads block questions data for resolved visit.</summary>
    object? ReadResolvedVisit(string v, string run);
    /// <summary>Reads block questions data for respond.</summary>
    object? ReadRespond(string id, string owner);
    /// <summary>Returns execution pressure for activity occurrences.</summary>
    List<string> ExecutionPressureActivityOccurrences(string run);
    /// <summary>Gets number by visit.</summary>
    object? GetNumberByVisit(string visit);
    /// <summary>Gets run by visit.</summary>
    object? GetRunByVisit(string visit);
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
    object? ReadExecutionPressure(string run);
    /// <summary>Reads activity occurrences data for model binding.</summary>
    object? ReadModelBinding(string? visit, string run);
    /// <summary>Reads activity occurrences data for occurrences.</summary>
    object? ReadOccurrences(string run, string after);
    /// <summary>Returns evidence value for occurrence evidence.</summary>
    List<EvidenceValueProjection> EvidenceValue(
        string occurrence,
        string direction,
        string port,
        string run);
    /// <summary>Reads block values data for assign typed variable.</summary>
    object? ReadAssignTypedVariable(string run, string? variableKey);
    /// <summary>Reads block values data for block value.</summary>
    object? ReadBlockValue(string run, string name);
    /// <summary>Reads block values data for existing call.</summary>
    object? ReadExistingCallBlockValues(string prior);
    /// <summary>Reads block values data for set reply core.</summary>
    object? ReadSetReplyCore(string run);
    /// <summary>Reads block values data for set reply core value.</summary>
    object? ReadSetReplyCoreValue(string run);
    /// <summary>Reads evidence payloads data for evidence payload.</summary>
    object? ReadEvidencePayload(string run, byte[] digest, string body);
    /// <summary>Reads evidence payloads data for evidence payload identifier.</summary>
    object? ReadEvidencePayloadId(string run, byte[] digest, string body);
    /// <summary>Reads execution catalog data for record environments.</summary>
    object? ReadRecordEnvironments();
}

/// <summary>Persists execution changes in the command transaction.</summary>
public interface IExecutionStore : IExecutionReader
{
    /// <summary>Updates runs data for assign child context.</summary>
    int UpdateAssignChildContextRuns(string root, string session);
    /// <summary>Updates runs data for change.</summary>
    int UpdateChange(string id, string state, string? result, string updated);
    /// <summary>Replaces checkpoint.</summary>
    int ReplaceCheckpoint(string run, string checkpointAt);
    /// <summary>Updates runs data for record revision.</summary>
    int UpdateRecordRevision(string run);
    /// <summary>Updates runs data for record environments.</summary>
    int UpdateRecordEnvironments(string revision, string previous);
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
    int RecordVariableMutation(
        string run,
        string visit,
        string? variable,
        string value);
    /// <summary>Updates mutation receipts data for retire contexts.</summary>
    int UpdateRetireContexts();
    /// <summary>Inserts resolutions data for write resolution.</summary>
    int InsertWriteResolution(
        string run,
        string type,
        string resourceId,
        string revision);
    /// <summary>Inserts inbox data for receive event.</summary>
    int InsertReceiveEvent(
        string eventArg,
        string run,
        string value,
        string digest);
    /// <summary>Inserts annotations data for annotate.</summary>
    int InsertAnnotate(string run, long seq, string actor, string note);
    /// <summary>Inserts metrics data for record metric.</summary>
    int InsertRecordMetric(string run, string name, double value, long seq);
    /// <summary>Inserts invocations data for admit calls.</summary>
    int InsertAdmitCalls(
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
    /// <summary>Updates invocations data for arm calls.</summary>
    int UpdateArmCalls(string run, string visit);
    /// <summary>Updates invocations data for assign child context.</summary>
    int SetChildContext(string root);
    /// <summary>Updates invocations data for cancel visit.</summary>
    int UpdateCancelVisitInvocations(string run, string visit);
    /// <summary>Updates invocations data for consume.</summary>
    int UpdateConsume(string parent, string visit);
    /// <summary>Updates invocations data for start task.</summary>
    int UpdateStartTask(string child);
    /// <summary>Inserts workflow subscriptions data for subscribe initiator.</summary>
    int InsertSubscribeInitiator(string run, string eventId);
    /// <summary>Inserts workflow subscriptions data for subscribe workflow.</summary>
    int InsertSubscribeWorkflow(string run, string thread);
    /// <summary>Inserts block questions data for stage question.</summary>
    int InsertStageQuestion(
        string id,
        string run,
        string block,
        string kind,
        string title,
        string description,
        string options,
        string created,
        string expires);
    /// <summary>Inserts block questions data for stage tool approval.</summary>
    int InsertStageToolApproval(
        string id,
        string run,
        string block,
        string title,
        string description,
        string options,
        string created,
        string expires,
        string visit);
    /// <summary>Updates block questions data for cancel visit.</summary>
    int UpdateCancelVisitBlockQuestions(string run, string visit);
    /// <summary>Updates block questions data for close interaction.</summary>
    int UpdateCloseInteraction(string run, string state);
    /// <summary>Updates block questions data for respond.</summary>
    int UpdateRespond(string id, string response, string key, string owner);
    /// <summary>Updates block questions data for wait questions.</summary>
    int UpdateWaitQuestions(string v, string runId);
    /// <summary>Inserts activity occurrences data for begin visit.</summary>
    int InsertBeginVisit(
        string run,
        string visit,
        string block,
        string title,
        string started);
    /// <summary>Inserts activity occurrences data for record activity.</summary>
    int InsertRecordActivity(
        string run,
        string visit,
        string block,
        string started,
        string status,
        string? completed,
        double duration,
        int activations,
        string? title);
    /// <summary>Updates activity occurrences data for record activity.</summary>
    int UpdateRecordActivity(
        string run,
        string ownerOccurrence,
        string now,
        string path,
        string phase);
    /// <summary>Updates activity occurrences data for record compaction.</summary>
    int UpdateRecordCompaction(string run, string visit, string compaction);
    /// <summary>Updates activity occurrences data for record occurrence semantics.</summary>
    int UpdateRecordOccurrenceSemantics(
        string run,
        string visit,
        string contributions);
    /// <summary>Sets behavior.</summary>
    int SetBehavior(
        string run,
        string visit,
        string recovery);
    /// <summary>Sets binding.</summary>
    int SetBinding(string run, string visit, string binding);
    /// <summary>Adds outcome.</summary>
    int AddOutcome(string run, string visit, string? value);
    /// <summary>Sets continuation.</summary>
    int SetContinuation(
        string run,
        string visit,
        string continuation);
    /// <summary>Sets provenance field.</summary>
    int SetProvenanceField(
        string run,
        string visit,
        string path,
        string payload);
    /// <summary>Updates activity occurrences data for record operational result.</summary>
    int UpdateRecordOperationalResult(
        string run,
        string visit,
        string kind,
        string behavior,
        string payload);
    /// <summary>Updates activity occurrences data for record refusal.</summary>
    int UpdateRecordRefusal(
        string run,
        string? visit,
        int limit,
        int requested,
        string unit,
        long remaining);
    /// <summary>Updates activity occurrences data for record window.</summary>
    int UpdateRecordWindow(
        string run,
        string visit,
        string attempt,
        int estimate,
        int? window);
    /// <summary>Inserts occurrence evidence data for write evidence.</summary>
    int InsertWriteEvidence(
        string visit,
        string direction,
        string port,
        string availability,
        string? value,
        string resultCase,
        long? payloadId);
    /// <summary>Updates occurrence evidence data for expire evidence.</summary>
    int UpdateExpireEvidence(string run);
    /// <summary>Inserts block values data for assign typed variable.</summary>
    int SetBlockVariable(string run, string? name, string value);
    /// <summary>Inserts block values data for put block value.</summary>
    int InsertPutBlockValue(string run, string name, string? value);
    /// <summary>Inserts block values data for run.</summary>
    int InsertRun(string run, string? name, string value);
    /// <summary>Inserts block values data for save selection.</summary>
    int InsertSaveSelection(string run, string value);
    /// <summary>Inserts block values data for set reply core.</summary>
    int InsertSetReplyCore(string run, string value);
    /// <summary>Inserts block values data for set reply core run.</summary>
    int InsertSetReplyCoreRun(string run, string value);
    /// <summary>Inserts execution catalog data for record environments.</summary>
    int InsertRecordEnvironments(string? resources);
    /// <summary>Deletes dispatching data for release.</summary>
    int DeleteRelease(string run);
    /// <summary>Inserts dispatching data for claim.</summary>
    int InsertClaim(string run);
}
