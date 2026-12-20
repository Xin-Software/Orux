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

    private bool RankDocuments(
        string owner,
        string model,
        float[] query,
        List<string> ids,
        int exact
    )
    {
        const int maximum = 128;
        List<(string Id, double Score)> scores = writer.Rows(
            "SELECT e.id,e.vector " + CurrentEmbeddings
                + $" ORDER BY d.rowid DESC LIMIT {maximum + 1}",
            r => (
                Id: r.GetString(0),
                Score: r.IsDBNull(1) ? double.NaN :
                    Similarity(query, JsonSerializer.Deserialize<float[]>(r.GetString(1))!)
            ),
            owner,
            model
        );
        IEnumerable<string> semantic =
            scores.Take(maximum).Where(s => s.Score > 0)
                .OrderByDescending(s => s.Score).Select(s => s.Id);
        MergeRanks(ids, exact, semantic);
        return scores.Count <= maximum && scores.All(s => double.IsFinite(s.Score))
            && writer.Scalar(
                """
                SELECT 1 FROM document_embeddings e JOIN documents d ON e.id=d.id
                WHERE d.owner=$0 AND e.model<>$1 LIMIT 1
                """,
                owner,
                model
            ) == null;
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
