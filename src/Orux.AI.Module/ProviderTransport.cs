using Orux.Core;

namespace Orux.AI;

// Both SDK adapters use ResponseHeadersRead. Bound the body before handing it to
// the SDK, including error bodies, chunked transfer and event streams.
internal sealed class ProviderTransport(HttpMessageHandler inner) : DelegatingHandler(inner)
{
    internal static HttpClient Create() => Create(false);

    internal static HttpClient Create(bool breakpoints) =>
        new(Chain(breakpoints))
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };

    private static HttpMessageHandler Chain(bool breakpoints)
    {
        var transport = new ProviderTransport(
            new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }
        );
        return breakpoints ? new OpenAIBreakpoints(transport) : transport;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);
        try
        {
            int limit = Capacity.Current.ResponseBytes;
            HttpContent original = response.Content;
            if (
                original.Headers.ContentEncoding.Any(
                    e =>
                    !e.Equals("identity", StringComparison.OrdinalIgnoreCase)
                )
            )
                throw new InvalidDataException("unsupported_provider_encoding");
            if (original.Headers.ContentLength > limit)
                throw new ResponseLimitException();
            var content = new StreamContent(
                new LimitedStream(await original.ReadAsStreamAsync(cancellationToken), limit)
            );
            foreach (KeyValuePair<string, IEnumerable<string>> header in original.Headers)
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            response.Content = content;
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    internal sealed class ResponseLimitException() : IOException("provider_response_limit");

    private sealed class LimitedStream(Stream source, int remaining) : Stream
    {
        private int Consume(int count)
        {
            remaining -= count;
            return remaining < 0 ? throw new ResponseLimitException() : count;
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            Consume(source.Read(buffer, offset, Math.Min(count, remaining + 1)));

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken token
        ) => ReadAsync(buffer.AsMemory(offset, count), token).AsTask();

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken token = default
        ) =>
            Consume(
                await source.ReadAsync(buffer[..Math.Min(buffer.Length, remaining + 1)], token)
            );

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                source.Dispose();
            base.Dispose(disposing);
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) =>
            throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException();
    }
}
