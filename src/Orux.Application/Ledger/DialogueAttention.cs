namespace Orux.Application.Ledger;

/// <summary>Provides conversation attention operations.</summary>
public sealed partial class ConversationAttention
{
    internal sealed record DialogueMatch(long Seq, string EventId, string Message, int Strength);
}
