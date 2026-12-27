namespace Orux.Application.Ledger;

public sealed partial class DocumentLibrary
{
    /// <summary>Saves an operator memory against its source execution.</summary>
    public MemoryRevision SaveMemory(
        string owner,
        string run,
        string text,
        long expectedRevision) =>
        writer.Commands.Send<SaveMemoryCommand, MemoryRevision>(
            new SaveMemoryCommand(owner, run, text, expectedRevision)).Require();

    /// <summary>Removes the saved text and revisions without changing the source run.</summary>
    public MemoryRevision ForgetMemory(string owner, string run, long expectedRevision) =>
        writer.Commands.Send<ForgetMemoryCommand, MemoryRevision>(
            new ForgetMemoryCommand(owner, run, expectedRevision)).Require();

    /// <summary>Finds current operator memories by literal phrase or recent activity.</summary>
    public MemoryPage SearchMemories(string owner, string query, string? run, long offset) =>
        writer.Storage.Notes.Search(owner, query, run, offset);
}
