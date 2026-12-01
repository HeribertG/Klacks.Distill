// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A readable stream over fixed bytes that hands out at most a fixed number of bytes per read, so a reader sees an event split at arbitrary points.
/// </summary>
/// <param name="body">Text that is served as UTF-8 bytes</param>
/// <param name="chunkSize">Largest number of bytes one read returns</param>
internal sealed class ChunkedReadStream(string body, int chunkSize) : MemoryStream(Encoding.UTF8.GetBytes(body))
{
    public override int Read(byte[] buffer, int offset, int count) =>
        base.Read(buffer, offset, Math.Min(count, chunkSize));

    public override int Read(Span<byte> buffer) =>
        base.Read(buffer[..Math.Min(buffer.Length, chunkSize)]);

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        base.ReadAsync(buffer[..Math.Min(buffer.Length, chunkSize)], cancellationToken);

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        base.ReadAsync(buffer, offset, Math.Min(count, chunkSize), cancellationToken);
}
