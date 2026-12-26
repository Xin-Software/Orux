using Orux.Core;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies that execution previews retain only safe, current output.</summary>
public sealed class ExecutionPreviewTests
{
    /// <summary>Checks that previews redact credentials and ignore stale attempt updates.</summary>
    [Fact]
    public void SplitCredentialsAndStaleAttemptsStayOutOfPreviews()
    {
        var catalog = new Catalog();
        catalog.Secrets.Register("example-token");
        ExecutionPreviews previews = catalog.Previews;
        previews.Update("run", "first", 1, "Output example-to");
        Assert.Equal("Output ", previews.Read("run")!.Text);
        previews.Update("run", "second", 2, "Output example-token received", process: true);
        previews.Clear("run", "first");
        Assert.Equal("Output [redacted] received", previews.Read("run")!.Text);
        Assert.Null(new Catalog().Previews.Read("run"));
        previews.Clear("run", "second");
        Assert.Null(previews.Read("run"));
    }

    /// <summary>Checks that an earlier short secret cannot expose a longer secret tail.</summary>
    [Fact]
    public void ShorterSecretsRegisteredFirstDoNotLeakLongerSuffixes()
    {
        var catalog = new Catalog();
        catalog.Secrets.Register("secret");
        catalog.Secrets.Register("secret-token-123");
        Assert.Equal("[redacted]", catalog.Secrets.Redact("secret-token-123"));
        Assert.Equal("[redacted]", catalog.Secrets.Redact("secret"));
        ExecutionPreviews previews = catalog.Previews;
        previews.Update("run", "longer", 1, "token secret-token-123.");
        Assert.Equal("token [redacted].", previews.Read("run")!.Text);
        previews.Update("run", "shorter", 2, "token secret.");
        Assert.Equal("token [redacted].", previews.Read("run")!.Text);
    }
}
