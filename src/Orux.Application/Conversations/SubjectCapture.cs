namespace Orux.Application.Conversations;

internal sealed class SubjectCapture(
    IConversationStore conversationData)
{
    // Capture the accepted action. A deferred activation can select another subject later.
    internal void CaptureSubject(string work, string run) =>
        conversationData.CaptureSubject(work, run);
}
