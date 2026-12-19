using System.Reflection;
using System.Runtime.ExceptionServices;
using Elsa.Extensions;
using Elsa.Workflows;
using Elsa.Workflows.Activities;
using Elsa.Workflows.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Orux.AI;
using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies inherited skill loading error handling.</summary>
public sealed class SkillLoadingTests
{
    private static readonly Type SkillLoadingType =
        typeof(AuthoredAgent).Assembly.GetType("Orux.AI.SkillLoading", throwOnError: true)!;

    private static string Skill(string name, string instructions) =>
        "---\nname: " + name + "\ndescription: " + name + " skill\n---\n" + instructions;

    private static WorkflowRow Agent(string loading) =>
        new("agent", "Agent", "Managed Agent", "", [], SkillLoading: loading);

    private static async Task<(ServiceProvider Services, ActivityExecutionContext Context)>
        Context(IEnvironmentFiles? files = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddElsa();
        if (files != null)
        {
            services.AddSingleton(files);
            services.AddSingleton(DispatchProxy.Create<IToolOperations, UnusedLedger>());
        }
        ServiceProvider provider = services.BuildServiceProvider();
        var root = new Sequence();
        WorkflowGraph graph = await provider.GetRequiredService<IWorkflowGraphBuilder>()
            .BuildAsync(new Workflow { Root = root });
        WorkflowExecutionContext workflow = await WorkflowExecutionContext.CreateAsync(
            provider,
            graph,
            Guid.NewGuid().ToString()
        );
        ActivityExecutionContext context =
            await workflow.CreateActivityExecutionContextAsync(root);
        workflow.AddActivityExecutionContext(context);
        return (provider, context);
    }

    private static object? Invoke(string name, params object?[] arguments)
    {
        try
        {
            return SkillLoadingType.GetMethod(
                name,
                BindingFlags.NonPublic | BindingFlags.Static
            )!
                .Invoke(null, arguments);
        }
        catch (TargetInvocationException error) when (error.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    /// <summary>
    /// Checks that duplicate inherited skill names use the skill validation error.
    /// </summary>
    [Fact]
    public async Task DuplicateInheritedSkillNamesThrowInvalidData()
    {
        (ServiceProvider? services, ActivityExecutionContext? context) = await Context();
        await using ServiceProvider owned = services;
        var files = new Dictionary<string, string>
        {
            ["skills/one/SKILL.md"] = Skill("review", "First."),
            ["skills/two/SKILL.md"] = Skill("review", "Second."),
        };
        InvalidDataException error = Assert.Throws<InvalidDataException>(
            () => Invoke(
                "Inherit",
                context,
                Agent("onDemand"),
                new List<SkillDefinition>(),
                files
            )
        );
        Assert.Equal(
            "skills · Supply unique names and nonempty skill fields.",
            error.Message
        );
    }

    /// <summary>
    /// Checks that a missing inherited skill file uses the skill change error.
    /// </summary>
    [Fact]
    public async Task MissingInheritedSkillFileThrowsInvalidData()
    {
        var files = new MissingSkillFiles();
        (ServiceProvider? services, ActivityExecutionContext? context) = await Context(files);
        await using ServiceProvider owned = services;
        Invoke(
            "Inherit",
            context,
            Agent("onDemand"),
            new List<SkillDefinition>(),
            new Dictionary<string, string>
            {
                ["skills/review/SKILL.md"] = Skill("review", "Review the change."),
            }
        );
        var tools = new List<AITool>();
        Invoke(
            "AddTool",
            tools,
            new SkillDefinition[] { new("review", "review skill", "") },
            context
        );
        AIFunction reader = Assert.IsAssignableFrom<AIFunction>(tools[0]);
        InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(
            async () => await reader.InvokeAsync(
                new AIFunctionArguments { ["name"] = "review" }
            )
        );
        Assert.Equal("name · The requested skill changed.", error.Message);
    }

    private sealed class MissingSkillFiles : IEnvironmentFiles
    {
        public Task<Dictionary<string, string>> Read(
            IToolOperations ledger,
            string run,
            string? pattern,
            bool headers,
            CancellationToken cancellation
        ) => Task.FromResult(new Dictionary<string, string>());
    }

    private class UnusedLedger : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new NotSupportedException(targetMethod?.Name);
    }
}
