using Orux.Application.Resources.Commands;
using Orux.Application.Accounting;
using Xin.Libs.Framework;
using Orux.Application;
using Orux.Application.Ports;
using Orux.Application.Workflows;
using Orux.Workflows;
using System.Text.Json;

namespace Orux.AI;

internal sealed partial class WorkflowModel
{
    internal GuardedClient OpenClient(WorkflowRow row, string run, ActivityExecutionContext context)
    {
        IBlockState db = context.GetRequiredService<IBlockState>();
        if (row.Provider != null)
        {
            catalog.Secrets.Reject(row.Provider);
            catalog.Secrets.Reject(row.Model);
            try
            {
                return OpenProvider(row, run, context, db);
            }
            catch (Exception error) when (ConfigurationError(error.Message))
            {
                accounting.SetReason(run, error.Message);
                throw;
            }
        }
        string alias = row.Model;
        if (row.InferenceSettings?.ContainsKey("model") == true)
        {
            WorkflowDesign graph = catalog.DesignFor(
                context.GetRequiredService<IBlockState>().BlockVersion(run))!;
            if (!catalog.Models.Any(
                profile => profile.Id == alias && WorkflowDesign.ModelAllowed(profile, graph.Id)))
                throw new InvalidDataException("model_profile_unavailable");
            resources.DemandResource(run, "model", alias);
        }
        Model model = models.Resolve(alias);
        GuardedClient profile = model.Open(run, resources, accounting, runLimits, row);
        ModelChoice choice = catalog.Models.Single(candidate => candidate.Id == alias);
        db.BlockEvent(
            run,
            row.Id,
            context.Id,
            "inference.bound",
            new
            {
                choice.Provider,
                choice.Model,
                choice.Revision,
                maxOutputTokens = model.OutputLimit(row),
                contextBytes = model.ContextLimit(row),
            });
        profile.CompactHistory = row.History;
        return profile;
    }

    private static bool ConfigurationError(string message) => message switch
    {
        "provider_authentication_required" or "resource_grant_denied" => true,
        "unknown_provider_connection" or "unsupported_provider_options" => true,
        "invalid_model_settings" or "provider_binding_changed" => true,
        "inference_binding_changed" or "provider_client_capacity" => true,
        _ => false,
    };

    private GuardedClient OpenProvider(
        WorkflowRow row,
        string run,
        ActivityExecutionContext context,
        IBlockState db)
    {
        string provider = row.Provider!;
        string model = row.Model;
        string? reasoning = row.ReasoningEffort;
        int? output = row.MaxOutputTokens;
        string? pinned = context.GetProperty<string>("inferenceBinding");
        int size =
            row.ContextBytes
            ?? (
                pinned == null
                    ? Capacity.Current.RequestBytes
                    : JsonSerializer
                        .Deserialize<JsonElement>(pinned)
                        .GetProperty("contextBytes")
                        .GetInt32()
            );
        if (
            catalog
                .Resources.FirstOrDefault(r => r.Type == "provider" && r.Id == provider)
                ?.Capabilities
                is IWorkflowResourceValidation capabilities
            && capabilities.Validate(row) != null
        )
        {
            throw new InvalidDataException("invalid_model_settings");
        }
        GuardedClient client = connections.Open(
            provider,
            model,
            output,
            size,
            reasoning,
            row.Temperature,
            row.ProviderOptions,
            run,
            resources,
            accounting,
            runLimits,
            revision =>
            {
                var binding = new
                {
                    provider,
                    model,
                    revision,
                    maxOutputTokens = output,
                    contextBytes = size,
                    reasoning,
                    row.Temperature,
                    row.ProviderOptions,
                };
                string serialized = JsonSerializer.Serialize(binding);

                if (pinned != null && pinned != serialized)
                    throw new InvalidDataException("inference_binding_changed");
                context.SetProperty("inferenceBinding", serialized);
                db.BlockEvent(run, row.Id, context.Id, "inference.bound", binding);
            });
        if (row.StreamResponse)
        {
            if (!connections.Streaming(provider, model))
            {
                client.Dispose();
                throw new InvalidDataException("streaming_unavailable");
            }
            client.Previews = catalog.Previews;
        }
        if (row.ResponseSchema != null && connections.NativeSchema(provider, model))
            client.ResponseSchema = row.ResponseSchema;
        client.CompactHistory = row.History;
        return client;
    }
}
