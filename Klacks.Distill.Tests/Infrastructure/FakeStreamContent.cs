// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// An answer body that is read straight from a stream, never buffered first, so a test can send a body of unknown length (as with
/// chunked transfer), one whose declared length understates it, or one that never ends.
/// </summary>
/// <param name="stream">The body, handed to the reader as it is</param>
/// <param name="declaredLength">The Content-Length the answer states, or null for none</param>
internal sealed class FakeStreamContent(Stream stream, long? declaredLength) : HttpContent
{
    protected override Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken) => Task.FromResult(stream);

    protected override async Task SerializeToStreamAsync(Stream target, TransportContext? context, CancellationToken cancellationToken) =>
        await stream.CopyToAsync(target, cancellationToken);

    protected override Task SerializeToStreamAsync(Stream target, TransportContext? context) =>
        SerializeToStreamAsync(target, context, CancellationToken.None);

    protected override bool TryComputeLength(out long length)
    {
        length = declaredLength ?? 0;
        return declaredLength.HasValue;
    }
}
