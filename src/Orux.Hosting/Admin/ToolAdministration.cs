using System.Text;
using System.Text.Json;
using Orux.Tools;

namespace Orux.Hosting;

internal static class ToolAdministration
{
    internal static async Task<int> TestTool(
        string address,
        string token,
        string tool,
        string? workspace,
        bool environment
    )
    {
        using var http = new HttpClient(
            new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }
        )
        { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        char[] buffer = new char[8193];
        int length = await Console.In.ReadBlockAsync(buffer, 0, buffer.Length);
        string prompt = new(buffer, 0, length);
        if (Encoding.UTF8.GetByteCount(
            prompt
        ) > 8192)
            throw new InvalidDataException(
            "Test input exceeds 8192 bytes."
        );
        using var input = JsonDocument.Parse(prompt);
        if (input.RootElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException(
            "Supply a JSON object on stdin."
        );
        async Task<JsonElement> Post(string path, object body)
        {
            using HttpResponseMessage reply = await http.PostAsJsonAsync(path, body);
            if (!reply.IsSuccessStatusCode)
                throw new InvalidDataException(
                    $"Server rejected the tool test ({(int)reply.StatusCode}). "
                        + "Check registration, grants and workspace selection."
            );
            return await reply.Content.ReadFromJsonAsync<JsonElement>();
        }
        var options = new Dictionary<string, string> { ["tool"] = tool };
        if (workspace != null)
            options[environment ? "environmentId" : "workspaceId"] = workspace;
        JsonElement test = await Post("/v1/workflows/manage/tool-test-session", options);
        JsonElement run = await Post(
            "/v1/runs",
            new
            {
                sessionId = test.GetProperty("sessionId").GetString(),
                input = new { value = input.RootElement },
                idempotencyKey = Guid.NewGuid().ToString("N")
            }
        );
        string? id = run.GetProperty("runId").GetString();
        Console.WriteLine($"Test execution {id}");
        return await WaitForTest(http, id);
    }

    private static async Task<int> WaitForTest(HttpClient http, string? id)
    {
        for (int i = 0; i < 240; i++)
        {
            JsonElement current = await http.GetFromJsonAsync<JsonElement>("/v1/runs/" + id);
            string? status = current.GetProperty("state").GetString();
            if (status == "completed")
            {
                JsonElement result = current.GetProperty("result");
                Console.WriteLine(
                    result.ValueKind == JsonValueKind.String
                        ? result.GetString()
                        : result.GetRawText()
                );
                return 0;
            }
            if (status == "suspended" && await AwaitingResponse(http, id))
            {
                Console.WriteLine("Awaiting a response. Open Requests.");
                return 0;
            }
            if (status is not ("queued" or "running" or "resuming" or "suspended"))
                throw new InvalidDataException(
                $"Execution {status}. Inspect {id} in Executions."
            );
            await Task.Delay(250);
        }
        throw new InvalidDataException($"Execution is still active. Inspect {id} in Executions.");
    }

    private static async Task<bool> AwaitingResponse(HttpClient http, string? id)
    {
        JsonElement requests = await http.GetFromJsonAsync<JsonElement>(
            "/v1/interactions?runId=" + id
        );
        return requests.EnumerateArray().Any(r => r.GetProperty("state").ValueEquals("pending"));
    }

    internal static int CreateWorkspace(InstallPaths paths, string name)
    {
        if (!WorkspaceTools.ValidName(name))
            throw new InvalidDataException("Use a short lowercase workspace identifier.");
        if (EnvironmentRegistry.Read(paths.Data, verify: false).Projects.ContainsKey(name))
            throw new InvalidDataException("Direct workspace already registered.");
        string root = WorkspaceTools.Root(paths.Data);
        PrivateFiles.DirectoryAt(root);
        using FileStream held = PrivateFiles.Lock(Path.Combine(root, ".lock"));
        string marker = Path.Combine(root, name + ".workspace");
        if (!PrivateFiles.Check(
            marker
        ) && Directory.EnumerateFiles(
            root,
            "*.workspace"
        ).Count() >= WorkspaceTools.MaximumRoots)
            throw new InvalidDataException("Workspace limit reached.");
        string directory = Path.Combine(root, name);
        PrivateFiles.DirectoryAt(directory);
        if (!File.Exists(
            marker
        ))
            PrivateFiles.Write(
            marker,
            Encoding.ASCII.GetBytes(
            Guid.NewGuid().ToString(
            "N"
        )
        )
        );
        Console.WriteLine(
            $"Workspace directory: {directory}. "
                + $"Configure workspace/{name} and tool grants, then restart."
        );
        return 0;
    }
}
