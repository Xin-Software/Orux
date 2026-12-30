namespace Orux.Application.Persistence;

/// <summary>Reads run record projections.</summary>
public interface IRunRecordReader
{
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
}

/// <summary>Persists run record changes in the command transaction.</summary>
public interface IRunRecordStore : IRunRecordReader
{
    /// <summary>Annotate.</summary>
    void Annotate(string run, long seq, string actor, string note);
    /// <summary>Record metric.</summary>
    void RecordMetric(string run, string name, double value, long seq);
}
