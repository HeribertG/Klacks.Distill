// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// A byte-array content that writes its first bytes on the first serialisation and other bytes on every later one: it stands for a
/// body that changes between the check of the read-only guard and the send.
/// </summary>
/// <param name="first">The bytes of the first serialisation</param>
/// <param name="later">The bytes of every later serialisation</param>
internal sealed class ShiftingByteArrayContent(byte[] first, byte[] later) : ByteArrayContent(first)
{
    private int _serialisations;

    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
        stream.WriteAsync(Interlocked.Increment(ref _serialisations) == 1 ? first : later).AsTask();

    protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellationToken) =>
        stream.WriteAsync(Interlocked.Increment(ref _serialisations) == 1 ? first : later, cancellationToken).AsTask();

    protected override bool TryComputeLength(out long length)
    {
        length = first.Length;
        return true;
    }
}
