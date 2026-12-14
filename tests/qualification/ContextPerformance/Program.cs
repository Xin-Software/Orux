using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.AI;
using Orux.AI;
using Orux.Core;

Console.WriteLine(
    JsonSerializer.Serialize(
        new
        {
            runtime = Environment.Version.ToString(),
            architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            processors = Environment.ProcessorCount
        }
    )
);
foreach (int count in new[] { 1, 16, 64 })
{
    ChatMessage[] messages = Enumerable.Range(0, count)
        .Select(i => new ChatMessage(ChatRole.User, i + new string('x', 512)))
        .ToArray();
    JsonElement context = ContextMessages.Write(messages);
    byte[] encoded = JsonSerializer.SerializeToUtf8Bytes(context);
    Measure("map_to_provider", () => ContextMessages.Read(context));
    Measure("map_from_provider", () => ContextMessages.Write(messages));
    Measure("serialize", () => JsonSerializer.SerializeToUtf8Bytes(context));
    Measure(
        "restore_and_validate",
        () =>
        {
            JsonElement value = JsonSerializer.Deserialize<JsonElement>(encoded);
            ContextContract.Validate(value);
            return value;
        }
    );
    Measure("replace", () => ContextMessages.Write(messages.Take(Math.Max(1, count / 2))));

    void Measure(string operation, Func<object> action)
    {
        for (int i = 0; i < 30; i++)
            _ = action();

        for (int sample = 0; sample < 5; sample++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            long allocated = GC.GetAllocatedBytesForCurrentThread();
            int collections = GC.CollectionCount(0);
            Stopwatch timer = Stopwatch.StartNew();
            for (int i = 0; i < 200; i++)
                _ = action();
            timer.Stop();

            Process process = Process.GetCurrentProcess();
            Console.WriteLine(
                JsonSerializer.Serialize(
                    new
                    {
                        count,
                        bytes = encoded.Length,
                        operation,
                        sample,
                        microseconds = timer.Elapsed.TotalMicroseconds / 200,
                        allocatedBytes = (GC.GetAllocatedBytesForCurrentThread() - allocated) / 200,
                        gen0 = GC.CollectionCount(0) - collections,
                        heap = GC.GetTotalMemory(false),
                        rss = process.WorkingSet64,
                        peak = process.PeakWorkingSet64
                    }
                )
            );
        }
    }
}
