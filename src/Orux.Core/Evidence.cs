using System.Text.Json;

namespace Orux.Core;

public sealed record Evidence(long RecordRevision, bool Incomplete, Usage Usage, long RemainingCalls, long ToolFailures);
public sealed record Annotation(long Sequence, string Actor, string Note);
