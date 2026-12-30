namespace Orux.Application.Persistence;

/// <summary>Searches only the current, visible revisions for one owner.</summary>
public interface IMemoryReader
{
    /// <summary>Returns a page of notes with an optional continuation offset.</summary>
    MemoryPage Search(string owner, string query, string? run, long offset, int pageSize = 25);
}

/// <summary>Persists notes, revision history and search entries together.</summary>
public interface IMemoryStore : IMemoryReader
{
    /// <summary>Loads the current revision or a blank note for a known source run.</summary>
    MemoryNote? Load(string owner, string run);

    /// <summary>Applies the next revision if its predecessor still matches.</summary>
    bool Save(MemoryNote note);
}
