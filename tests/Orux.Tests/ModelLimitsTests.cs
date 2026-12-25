using Microsoft.Extensions.AI;
using Orux.AI;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies model catalogue loading and JSON shape guards.</summary>
public sealed class ModelLimitsTests
{
    private sealed class StubProvider : IInferenceProvider
    {
        public string Id => "openai";

        public (Func<IChatClient> CreateClient, string RevisionSuffix) Prepare(
            ModelConfig profile
        ) => throw new NotSupportedException();
    }

    /// <summary>Valid catalogue entries load context and output limits.</summary>
    [Fact]
    public void ValidCatalogueEntriesResolveContextAndOutputLimits()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory.FullName, "models.dev.json"),
                """
                {
                  "openai": {
                    "models": {
                      "gpt-test": {
                        "limit": { "context": 128000, "output": 16384 }
                      }
                    }
                  }
                }
                """
            );
            ModelCatalogue catalogue = new(directory.FullName);
            InferenceCapabilities resolved = catalogue.Resolve(new StubProvider(), "gpt-test");
            Assert.Equal(128000, resolved.ContextTokens);
            Assert.Equal(16384, resolved.MaxOutputTokens);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>A non-object JSON root does not throw during catalogue load.</summary>
    [Fact]
    public void NonObjectRootDoesNotThrow()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "models.dev.json"), "[]");
            ModelCatalogue catalogue = new(directory.FullName);
            InferenceCapabilities resolved = catalogue.Resolve(new StubProvider(), "gpt-test");
            Assert.Null(resolved.ContextTokens);
            Assert.Null(resolved.MaxOutputTokens);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>Invalid catalogue shapes are skipped and valid entries still load.</summary>
    [Fact]
    public void InvalidCatalogueShapesAreSkippedAndValidEntriesStillLoad()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(
                Path.Combine(directory.FullName, "models.dev.json"),
                """
                {
                  "array-provider": [],
                  "string-provider": "skip",
                  "models-array": { "models": [] },
                  "models-string": { "models": "skip" },
                  "openai": {
                    "models": {
                      "array-model": [],
                      "string-model": "skip",
                      "bad-limit": { "limit": [] },
                      "gpt-test": {
                        "limit": { "context": 128000, "output": 16384 }
                      }
                    }
                  }
                }
                """
            );
            ModelCatalogue catalogue = new(directory.FullName);
            StubProvider provider = new();
            InferenceCapabilities resolved = catalogue.Resolve(provider, "gpt-test");
            Assert.Equal(128000, resolved.ContextTokens);
            Assert.Equal(16384, resolved.MaxOutputTokens);
            Assert.Null(catalogue.Resolve(provider, "array-model").ContextTokens);
            Assert.Null(catalogue.Resolve(provider, "string-model").ContextTokens);
            Assert.Null(catalogue.Resolve(provider, "bad-limit").ContextTokens);
            Assert.Null(catalogue.Resolve(provider, "bad-limit").MaxOutputTokens);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
