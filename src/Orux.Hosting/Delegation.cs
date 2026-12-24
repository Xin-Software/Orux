using Orux.Core;
using Orux.Workflows;
using Orux.Persistence.Sqlite;
using System.Net.Http.Headers;
using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Elsa.Workflows;
using Elsa.Workflows.Attributes;
using System.Net;

namespace Orux.Hosting;

/// <summary>Maps a configured external service to workflow delegation operations.</summary>
/// <param name="Origin">The base origin for the external service.</param>
/// <param name="Create">The route used to create external work.</param>
/// <param name="Status">The route used to retrieve the current state.</param>
/// <param name="Result">The route used to retrieve a completed result.</param>
/// <param name="IdField">The response field containing the external identifier.</param>
/// <param name="StateField">The response field containing the current state.</param>
/// <param name="ResultField">The response field containing the result.</param>
/// <param name="CompleteState">The configured successful terminal state.</param>
/// <param name="FailedState">The configured failed terminal state.</param>
/// <param name="TokenEnvironment">The optional key for the bearer credential.</param>
/// <param name="IdempotentCreate">Whether create can retry with the same key.</param>
/// <param name="HumanOnlyState">The external state that waits for human action.</param>
/// <param name="CheckpointField">The response field containing a checkpoint identifier.</param>
/// <param name="InputState">The external state that requests input.</param>
/// <param name="Respond">The route used to submit checkpoint input.</param>
/// <param name="Cancel">The route used to request cancellation.</param>
/// <param name="CancelledState">The configured cancelled terminal state.</param>
public sealed record ExternalContract(
    Uri Origin,
    string Create,
    string Status,
    string Result,
    string IdField,
    string StateField,
    string ResultField,
    string CompleteState,
    string FailedState,
    string? TokenEnvironment,
    bool IdempotentCreate = false,
    string? HumanOnlyState = null,
    string? CheckpointField = null,
    string? InputState = null,
    string? Respond = null,
    string? Cancel = null,
    string? CancelledState = null
);

/// <summary>Dispatches and polls work delegated to a configured external service.</summary>
public sealed partial class Delegation : IDisposable
{
    private readonly HttpClient http;
    private readonly ExternalContract contract;
    /// <summary>The digest of the delegation configuration.</summary>
    public string Revision { get; }

    /// <summary>Loads the external contract and configures its HTTP client.</summary>
    public Delegation(string path, ProtectedValues secrets, IConfiguration config)
    {
        byte[] bytes = Skills.ReadFile(path, 8192);
        contract = JsonSerializer.Deserialize<ExternalContract>(
            bytes,
            JsonSerializerOptions.Web
        ) ?? throw new InvalidDataException(
            "Missing endpoint"
        );
        Uri origin = contract.Origin;
        ValidateOrigin(origin);
        ValidateOperations();
        ValidateCancellation();
        ValidateCheckpoints();
        Revision = Convert.ToHexStringLower(SHA256.HashData(bytes));
        http = new(
            new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false,
                MaxResponseHeadersLength = 16
            }
        )
        {
            BaseAddress = origin,
            Timeout = TimeSpan.FromSeconds(
            5
        ),
            MaxResponseContentBufferSize = 16384
        };
        if (contract.TokenEnvironment != null || config["Delegation:Credential"] != null)
        {
            string secret = config[
                "Delegation:Credential"
            ] ?? config[
                contract.TokenEnvironment!
            ] ?? throw new InvalidOperationException(
                "Missing configured endpoint credential"
            );
            secrets.Register(secret);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                secret
            );
        }
    }

    private static void ValidateOrigin(Uri origin)
    {
        if (!origin.IsAbsoluteUri || origin.UserInfo.Length > 0 ||
            origin.PathAndQuery != "/" || origin.Fragment.Length > 0)
            throw new InvalidDataException("Invalid endpoint origin");
        if (origin.Scheme != "https" && (origin.Scheme != "http" ||
            !IPAddress.TryParse(origin.Host, out IPAddress? ip) || !IPAddress.IsLoopback(ip)))
            throw new InvalidDataException("Invalid endpoint origin");
    }

    private void ValidateOperations()
    {
        ValidateRoute(contract.Create, false);
        ValidateRoute(contract.Status, true);
        ValidateRoute(contract.Result, true);
        if (new[]
            {
                contract.IdField, contract.StateField, contract.ResultField,
                contract.CompleteState, contract.FailedState
            }
            .Any(InvalidName) || contract.CompleteState == contract.FailedState)
            throw new InvalidDataException("Invalid configured field or state");
    }

    private void ValidateCancellation()
    {
        if (contract.Cancel != null)
            ValidateRoute(contract.Cancel, true);
        if ((contract.Cancel == null) != (contract.CancelledState == null))
            throw new InvalidDataException("Invalid remote cancellation mapping");
        if (contract.CancelledState == null)
            return;
        if (InvalidName(contract.CancelledState) ||
            new[]
            {
                contract.HumanOnlyState, contract.InputState,
                contract.FailedState, contract.CompleteState
            }.Contains(
                contract.CancelledState
            ))
            throw new InvalidDataException("Invalid remote cancellation mapping");
    }

    private void ValidateCheckpoints()
    {
        if (contract.Respond != null)
            ValidateRoute(contract.Respond, true);
        string? input = contract.InputState;
        string? human = contract.HumanOnlyState;
        const string invalid = "Invalid human checkpoint mapping";
        if ((input == null) != (contract.Respond == null))
            throw new InvalidDataException(invalid);
        if (input != null && (input == human || Terminal(input)))
            throw new InvalidDataException(invalid);
        if ((human != null || input != null) && contract.CheckpointField == null)
            throw new InvalidDataException(invalid);
        if (human != null && Terminal(human))
            throw new InvalidDataException(invalid);
        if (new[] { input, human, contract.CheckpointField }.Any(
            name => name is string value && InvalidName(value)
        ))
            throw new InvalidDataException(invalid);
    }

    private static bool InvalidName(string value) =>
        string.IsNullOrWhiteSpace(value) || value.Length > 128;

    private bool Terminal(string state) =>
        state == contract.CompleteState || state == contract.FailedState;

    private static void ValidateRoute(string route, bool needsId)
    {
        if (string.IsNullOrEmpty(route) || !route.StartsWith('/') ||
            route.StartsWith("//") || route.Length > 256)
            throw new InvalidDataException("Invalid configured operation path");
        if (route.Contains("..") ||
            route.Replace("{id}", "").Any(
                c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '/')
            ) ||
            route.Split("{id}").Length != (needsId ? 2 : 1))
            throw new InvalidDataException("Invalid configured operation path");
    }

    /// <summary>Records and dispatches an external work request.</summary>
    public async Task StartAsync(RunStore db, string run, string prompt, CancellationToken ct)
    {
        db.DemandResource(run, "endpoint", "delegation");
        string key = db.CreateExternalIntent(run, Revision);
        async Task<string> Create()
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, contract.Create)
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(
                    new { input = prompt, correlationId = run }
                ),
                    Encoding.UTF8,
                    "application/json"
                )
            };
            request.Headers.Add("Idempotency-Key", key);
            return await FieldAsync(request, contract.IdField, 128, ct);
        }
        string externalId;
        try { externalId = await Create(); }
        catch (Exception e) when (contract.IdempotentCreate && !ct.IsCancellationRequested &&
            e is HttpRequestException or TaskCanceledException)
        {
            // A configured idempotent create must retain the key through this immediate retry.
            externalId = await Create();
        }
        if (!externalId.All(
            c => char.IsAsciiLetterOrDigit(
            c
        ) || c is '-' or '_'
        ) || externalId.Length == 0)
            throw new InvalidDataException("Invalid external identifier");
        db.ExternalAccepted(run, externalId);
    }

    /// <summary>Checks external work and records its latest state.</summary>
    public async Task Poll(RunStore db, Run run, string id, CancellationToken ct)
    {
        using var status = new HttpRequestMessage(
            HttpMethod.Get,
            contract.Status.Replace(
            "{id}",
            id
        )
        );
        using JsonDocument document = await JsonAsync(status, ct);
        string? state = Fields.Text(
            document.RootElement,
            contract.StateField,
            128
        ) ?? throw new InvalidDataException(
            "Missing external state"
        );
        if (contract.HumanOnlyState != null && state == contract.HumanOnlyState)
        {
            string? checkpoint = Fields.Text(document.RootElement, contract.CheckpointField!, 128);
            if (string.IsNullOrEmpty(
                checkpoint
            ) || !checkpoint.All(
                c => char.IsAsciiLetterOrDigit(
                c
            ) || c is '-' or '_'
            ))
                throw new InvalidDataException("Invalid checkpoint identity");
            db.ObserveCheckpoint(run.RunId, checkpoint);
            return;
        }
        db.ObserveCheckpoint(run.RunId, null);
        if (state == contract.CancelledState)
        {
            db.ExternalCancelled(run.RunId);
            return;
        }
        if (state == contract.FailedState)
        {
            db.ExternalFailed(run.RunId);
            return;
        }
        if (state != contract.CompleteState)
            return;
        using var result = new HttpRequestMessage(
            HttpMethod.Get,
            contract.Result.Replace(
            "{id}",
            id
        )
        );
        db.ExternalReady(
            run.RunId,
            db.Catalog.Secrets.Redact(
            await FieldAsync(
            result,
            contract.ResultField,
            8192,
            ct
        )
        )
        );
    }

    private async Task<string> FieldAsync(
        HttpRequestMessage request,
        string field,
        int max,
        CancellationToken ct
    )
    {
        using JsonDocument json = await JsonAsync(request, ct);
        return Fields.Text(
            json.RootElement,
            field,
            max
        ) ?? throw new InvalidDataException(
            "Missing configured response field"
        );
    }

    private async Task<JsonDocument> JsonAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using HttpResponseMessage response = await http.SendAsync(
            request,
            HttpCompletionOption.ResponseContentRead,
            ct
        );
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(
            "external_http_error"
        );
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
    }

    /// <inheritdoc/>
    public void Dispose() => http.Dispose();
}

/// <summary>Starts work on the configured delegation service.</summary>
[Activity("Orux")]
[Elsa.Workflows.Activities.Flowchart.Attributes.FlowNode("Done")]
public sealed class StartDelegation : ModuleActivity<string, string>
{
    /// <inheritdoc/>
    protected override async ValueTask<(string Result, string Outcome)> Evaluate(
        ActivityExecutionContext context,
        string input
    )
    {
        await context.GetRequiredService<Delegation>().StartAsync(
            context.GetRequiredService<RunStore>(),
            context.ExecutionRunId(),
            input,
            OperationTokens.Token(context)
        );
        return ("accepted", "Done");
    }
}

/// <summary>Waits for a receipt from delegated work.</summary>
[Activity("Orux")]
public sealed class WaitForDelegation : ReceiptWait
{
    /// <inheritdoc/>
    protected override string Source => "delegate";
}
