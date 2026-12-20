using System.Text.Json;

namespace Orux.Persistence.Sqlite;

internal sealed record EmbeddingJob(
    string Id,
    long Revision,
    string Hash,
    string Model,
    string Input
);

public sealed partial class RunStore
{
    private const string CurrentEmbeddings =
        """
        FROM documents d JOIN document_embeddings e
        ON e.id=d.id AND d.revision=e.revision AND d.hash=e.hash
        WHERE d.owner=$0 AND e.model=$1
        """;

    internal EmbeddingJob? NextEmbedding(string owner, string model)
    {
        lock (writer.Sync)
            return writer.Rows(
                "SELECT e.id,e.revision,e.hash,e.input " + CurrentEmbeddings
                    + " AND e.vector IS NULL AND e.attempts<3 ORDER BY e.attempts,e.rowid LIMIT 1",
                r => new EmbeddingJob(
                    r.GetString(0),
                    r.GetInt64(1),
                    r.GetString(2),
                    model,
                    r.GetString(3)
                ),
                owner,
                model
            ).SingleOrDefault();
    }

    internal void FinishEmbedding(EmbeddingJob job, float[]? vector) => writer.Write(
        () => writer.Exec(
            """
            UPDATE document_embeddings SET vector=$4,attempts=attempts+1
            WHERE id=$0 AND revision=$1 AND hash=$2 AND model=$3
            """,
            job.Id,
            job.Revision,
            job.Hash,
            job.Model,
            vector == null ? null : JsonSerializer.Serialize(vector)
        )
    );

    private sealed record VectorMatch(string Id, long Revision, double Score);
    private sealed record VectorRanking(VectorMatch[] Matches, bool Complete);

    // Keep only the highest scores from each prefix. Load bounded pages and release
    // the writer between pages. New documents cannot extend an in-flight scan.
    private VectorRanking RankDocuments(
        DocumentFilter filter,
        string model,
        float[] query,
        CancellationToken cancellation
    )
    {
        long last;
        lock (writer.Sync)
            last = (long?)writer.Scalar("SELECT max(rowid) FROM document_embeddings") ?? 0;
        long cursor = 0;
        bool complete = true;
        VectorMatch[] best = [];
        while (cursor < last)
        {
            cancellation.ThrowIfCancellationRequested();
            List<VectorPageEntry> page = ReadVectors(filter, model, cursor, last);
            if (page.Count == 0)
                break;
            cursor = page[^1].Row;
            VectorMatch[] scores = page.Select(
                e => new VectorMatch(
                    e.Id,
                    e.Revision,
                    e.Vector == null ? double.NaN :
                        Similarity(query, JsonSerializer.Deserialize<float[]>(e.Vector)!)
                )
            ).ToArray();
            complete &= scores.All(s => double.IsFinite(s.Score));
            best = best.Concat(scores.Where(s => s.Score > 0))
                .OrderByDescending(s => s.Score).Take(20).ToArray();
        }
        return new(best, complete);
    }

    private sealed record VectorPageEntry(long Row, string Id, long Revision, string? Vector);

    private List<VectorPageEntry> ReadVectors(
        DocumentFilter filter,
        string model,
        long cursor,
        long last
    )
    {
        lock (writer.Sync)
            return writer.Rows(
                """
                SELECT e.rowid,e.id,e.revision,CASE WHEN e.model=$3 THEN e.vector END
                FROM document_embeddings e CROSS JOIN documents d ON d.id=e.id
                AND d.revision=e.revision AND d.hash=e.hash
                WHERE e.rowid>$4 AND e.rowid<=$5 AND
                """ + DocumentScope + " ORDER BY e.rowid LIMIT 64",
                r => new VectorPageEntry(r.GetInt64(0), r.GetString(1), r.GetInt64(2), Text(r, 3)),
                filter.Owner,
                filter.Personal,
                filter.Name,
                model,
                cursor,
                last
            );
    }

    // Keep exact references first. Combine the two rankings without comparing BM25
    // scores directly with cosine similarity. Prefer semantic matches on equal ranks.
    private static void MergeRanks(List<string> ids, int exact, IEnumerable<string> semantic)
    {
        var votes = new Dictionary<string, double>();
        foreach (IEnumerable<string> ranking in new[] { semantic, ids.Skip(exact) })
        {
            int position = 0;
            foreach (string id in ranking)
                votes[id] = votes.GetValueOrDefault(id) + 1.0 / ++position;
        }
        ids.RemoveRange(exact, ids.Count - exact);
        ids.AddRange(votes.OrderByDescending(pair => pair.Value).Select(pair => pair.Key));
    }

    private static double Similarity(float[] a, float[] b)
    {
        if (a.Length != b.Length)
            return double.NaN;
        double dot = 0, left = 0, right = 0;
        for (int i = 0; i < a.Length; ++i)
        {
            dot += (double)a[i] * b[i];
            left += (double)a[i] * a[i];
            right += (double)b[i] * b[i];
        }
        return dot / Math.Sqrt(left * right);
    }
}
