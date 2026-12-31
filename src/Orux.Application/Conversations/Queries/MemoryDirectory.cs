namespace Orux.Application.Conversations.Queries;

// References describe eligible targets. Only opening an exchange delivers its evidence.
internal sealed class MemoryDirectory(
    IDocumentReader documents,
    IConversationReader reader,
    IDiscoveryReader discovery,
    long ceiling)
{
    internal Dictionary<string, object> Describe(IReadOnlyDictionary<string, long> selected)
    {
        var result = new Dictionary<string, object>();
        foreach ((string id, long revision) in selected.Take(8))
            if (Document(id, revision) is { } doc)
                result[id] = View(doc);
        return result;
    }

    internal object Revision(string address)
    {
        string[] parts = address.Split(':');
        if (parts.Length == 3 && long.TryParse(parts[2], out long revision) && revision > 0
            && Document(parts[1], revision) is { } doc)
            return new { id = address, doc.Revision, evidence = doc.Payload, index = View(doc) };
        return new { unavailable = true };
    }

    private object View(StoredDocument doc)
    {
        MemoryReference card = MemoryReference.Document(doc);
        return new
        {
            card.Title,
            card.Description,
            links = Links(doc),
            sources = Sources(doc),
            revisions = Revisions(doc),
        };
    }

    private StoredDocument? Document(string id, long? revision = null)
    {
        StoredDocument? doc = documents.ReadDocument("local", id, revision);
        if (doc is not { Personal: true, EvidenceEvents: not null })
            return null;
        if (doc.Name is not (PersonalLearning.FindingType or PersonalLearning.KnowledgeType
            or PersonalLearning.OverviewType))
            return null;
        return doc.EvidenceEvents.All(e => Source(e) != null) ? doc : null;
    }

    private IEnumerable<object> Links(StoredDocument doc)
    {
        foreach (DocumentLink link in doc.Links.Take(8))
            if (Document(link.Id) is { } target)
                yield return MemoryReference.Document(target, link.Kind).Present();
    }

    private IEnumerable<object> Sources(StoredDocument doc)
    {
        foreach (string id in doc.EvidenceEvents!.TakeLast(8))
            if (Source(id) is { } row)
                yield return MemoryReference.Exchange(ExperienceHandler.Project(row), "source")
                    .Present();
    }

    private IEnumerable<object> Revisions(StoredDocument doc)
    {
        foreach (int delta in new[] { -1, 1 })
        {
            long revision = doc.Revision + delta;
            if (revision < 1 || Document(doc.Id, revision) is not { } target)
                continue;
            string kind = delta < 0 ? "previous" : "next";
            MemoryReference link = MemoryReference.Document(target, kind) with
            {
                Id = $"revision:{doc.Id}:{revision}",
            };
            yield return link.Present();
        }
    }

    private readonly Dictionary<string, ExperienceProjection?> cache = [];

    private ExperienceProjection? Source(string id)
    {
        if (!cache.TryGetValue(id, out ExperienceProjection? row))
        {
            if (discovery.ExperienceSequence(id) is long seq && seq <= ceiling)
                row = reader.ExperiencePage(null, seq, seq, 1, ExperienceWindows.Compact)
                    .SingleOrDefault();
            cache[id] = row;
        }
        return row;
    }
}
