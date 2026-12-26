using Microsoft.Extensions.DependencyInjection;
using Microsoft.Data.Sqlite;
using Orux.Core;
using Orux.Hosting;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text.Json;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies host isolation and safe handling of existing state.</summary>
public sealed class HostIsolationTests
{
    /// <summary>Requires explicit configuration before the host registers telemetry.</summary>
    [Theory]
    [InlineData(null, null, false)]
    [InlineData(" ", "false", false)]
    [InlineData("invalid endpoint", "TRUE", false)]
    [InlineData("http://127.0.0.1:4317", null, true)]
    public void TelemetryRequiresEndpoint(string? endpoint, string? disabled, bool enabled)
    {
        var services = new ServiceCollection();
        HostTelemetry.Register(services, endpoint, disabled);
        if (enabled)
            Assert.NotEmpty(services);
        else
            Assert.Empty(services);
    }

    /// <summary>Checks that the host fails closed before it creates storage.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    [InlineData("                                ")]
    public async Task InvalidTokenPreventsStartup(string? token)
    {
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => HostApplication.RunAsync(
                [],
                settings: new Dictionary<string, string?> { ["ORUX_TOKEN"] = token }));
        Assert.Contains("ORUX_TOKEN", error.Message);
    }

    /// <summary>Checks that startup rejects incompatible database state without writing.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IncompatibleStateIsRejectedBeforeEitherDatabaseChanges(bool efDatabase)
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        string database = Path.Combine(root.FullName, "elsa.db");
        string ledger = Path.Combine(root.FullName, "orux.db");
        try
        {
            File.WriteAllText(ledger, "existing ledger");
            if (efDatabase)
            {
                using var connection = new SqliteConnection(
                    new SqliteConnectionStringBuilder
                    {
                        DataSource = database,
                        Pooling = false
                    }.ToString());
                connection.Open();
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText =
                    "CREATE TABLE __EFMigrationsHistory (MigrationId TEXT PRIMARY KEY)";
                command.ExecuteNonQuery();
            }
            byte[]? original = efDatabase ? File.ReadAllBytes(database) : null;
            InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(
                () => HostApplication.RunAsync(
                [],
                settings: new Dictionary<string, string?>
                {
                    ["ORUX_STATE"] = root.FullName,
                    ["ORUX_TOKEN"] = Guid.NewGuid().ToString("N"),
                }));
            Assert.Contains("fresh ORUX_STATE", error.Message);
            Assert.Equal("existing ledger", File.ReadAllText(ledger));
            Assert.Equal(efDatabase, File.Exists(database));
            if (efDatabase)
                Assert.Equal(original, File.ReadAllBytes(database));
        }
        finally
        {
            root.Delete(true);
        }
    }

    /// <summary>Checks that independent hosts isolate resources, access, and runs.</summary>
    [Fact]
    public async Task IndependentHostsKeepCatalogsCredentialsAndAdmissionsSeparate()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        DirectoryInfo root = Directory.CreateTempSubdirectory();
        var hosts = new List<Task>();
        var delegation = new DelegationModule();
        string contract = Path.Combine(root.FullName, "endpoint.json");
        File.WriteAllText(
            contract,
            """
            {
                "origin":"http://127.0.0.1:8089",
                "create":"/tasks",
                "status":"/tasks/{id}",
                "result":"/tasks/{id}/result",
                "idField":"id",
                "stateField":"state",
                "resultField":"result",
                "completeState":"done",
                "failedState":"failed",
                "idempotentCreate":true
            }
            """);
        try
        {
            async Task<HttpClient> Start(string name)
            {
                using var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                listener.Stop();
                var catalog = new Catalog();
                catalog.AddResource(new("test", name, 1, "v1", name));
                string token = Guid.NewGuid().ToString("N");
                Task host = HostApplication.RunAsync(
                    [],
                    capabilities: catalog,
                    modules: [delegation],
                    settings: new Dictionary<string, string?>
                    {
                        ["ORUX_STATE"] = Path.Combine(root.FullName, name),
                        ["ORUX_EXTERNAL_CONTRACT"] = name == "first" ? contract : null,
                        ["ORUX_PORT"] = port.ToString(),
                        ["ORUX_TOKEN"] = token,
                        ["ORUX_EXAMPLE_WORKFLOWS"] = "1"
                    },
                    stoppingToken: stop.Token);
                hosts.Add(host);
                var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                    "Bearer",
                    token);
                while (!stop.IsCancellationRequested)
                {
                    if (host.IsCompleted)
                        await host;
                    try
                    {
                        using HttpResponseMessage ready = await client.GetAsync(
                            "/health/ready",
                            stop.Token);
                        if (ready.IsSuccessStatusCode)
                            return client;
                    }
                    catch (HttpRequestException)
                    {
                    }
                    await Task.Delay(50, stop.Token);
                }
                throw new TimeoutException("Host readiness");
            }

            using HttpClient first = await Start("first");
            using HttpClient second = await Start("second");
            const string cancel = "/v1/runs/unknown/external/cancel";
            using HttpResponseMessage configured = await first.PostAsync(cancel, null, stop.Token);
            using HttpResponseMessage unconfigured = await second.PostAsync(
                cancel,
                null,
                stop.Token);
            Assert.Equal(HttpStatusCode.Forbidden, configured.StatusCode);
            Assert.Contains("remote_cancel_disabled", await configured.Content.ReadAsStringAsync());
            using var anonymous = new HttpClient { BaseAddress = first.BaseAddress };
            foreach (string route in new[] { "/v1/runs", "/v1/ws", "/v1/types" })
            {
                using HttpResponseMessage rejected = await anonymous.GetAsync(route, stop.Token);
                Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
            }
            Assert.Equal(HttpStatusCode.NotFound, unconfigured.StatusCode);
            string resources = await second.GetStringAsync("/v1/resources?type=test", stop.Token);
            Assert.Contains("second", resources);
            Assert.DoesNotContain("first", resources);
            using HttpResponseMessage submitted = await first.PostAsJsonAsync(
                "/v1/runs",
                new
                {
                    workflow = "confirm",
                    input = new { value = "Wait" },
                    idempotencyKey = "isolation"
                },
                stop.Token);
            submitted.EnsureSuccessStatusCode();
            string? run = (await submitted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
                "runId").GetString();
            using HttpResponseMessage missing = await second.GetAsync(
                "/v1/runs/" + run,
                stop.Token);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            second.DefaultRequestHeaders.Authorization = first.DefaultRequestHeaders.Authorization;
            using HttpResponseMessage denied = await second.GetAsync("/v1/runs", stop.Token);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        finally
        {
            await stop.CancelAsync();
            await Task.WhenAll(hosts);
            root.Delete(true);
        }
    }
}
