using Microsoft.AspNetCore.Http;
using Orux.Core;
using Orux.Hosting;
using System.Globalization;
using Xunit;

namespace Orux.Tests;

/// <summary>Verifies that event ingress bounds request body reads.</summary>
public sealed class EventIngressTests
{
    private const int BodyLimit = 16384;

    /// <summary>Checks that an oversized stream stops early with event_too_large.</summary>
    [Fact]
    public async Task OversizedStreamStopsEarly()
    {
        byte[] data = new byte[64 * 1024];
        var body = new MeasuredBody(data);
        EventIngress ingress = new("source", [], null);
        ApiError error = await Assert.ThrowsAsync<ApiError>(
            () => ingress.Receive(Context(body), null!)
        );
        Assert.Equal(413, error.Status);
        Assert.Equal("event_too_large", error.Message);
        Assert.True(body.BytesRead > BodyLimit);
        Assert.True(body.BytesRead <= BodyLimit + 1);
    }

    /// <summary>Checks that an oversized content length is rejected before reading.</summary>
    [Fact]
    public async Task OversizedContentLengthIsRejectedBeforeReading()
    {
        var body = new MeasuredBody(new byte[64 * 1024]);
        EventIngress ingress = new("source", [], null);
        ApiError error = await Assert.ThrowsAsync<ApiError>(
            () => ingress.Receive(Context(body, BodyLimit + 1), null!)
        );
        Assert.Equal(413, error.Status);
        Assert.Equal("event_too_large", error.Message);
        Assert.Equal(0, body.BytesRead);
    }

    /// <summary>Checks that a body at the limit reaches signature verification.</summary>
    [Fact]
    public async Task ExactLimitReachesSignatureVerification()
    {
        var body = new MeasuredBody(new byte[BodyLimit]);
        EventIngress ingress = new("source", [], null);
        ApiError error = await Assert.ThrowsAsync<ApiError>(
            () => ingress.Receive(Context(body, BodyLimit), null!)
        );
        Assert.Equal(401, error.Status);
        Assert.Equal("invalid_signature", error.Message);
        Assert.Equal(BodyLimit, body.BytesRead);
    }

    private static HttpContext Context(Stream body, long? length = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Body = body;
        context.Request.ContentLength = length;
        string seconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(
            CultureInfo.InvariantCulture
        );
        context.Request.Headers["Orux-Timestamp"] = seconds;
        context.Request.Headers["Orux-Event-Id"] = Guid.NewGuid().ToString("N");
        return context;
    }

    private sealed class MeasuredBody(byte[] data) : Stream
    {
        private int index;

        public int BytesRead { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => data.Length;

        public override long Position
        {
            get => index;
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count) =>
            Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            int count = Math.Min(buffer.Length, data.Length - index);
            if (count == 0)
                return 0;
            data.AsSpan(index, count).CopyTo(buffer);
            index += count;
            BytesRead += count;
            return count;
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => ValueTask.FromResult(Read(buffer.Span));

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
