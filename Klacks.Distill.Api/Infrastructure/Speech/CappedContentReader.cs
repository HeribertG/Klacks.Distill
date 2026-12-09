// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Reads the body of an answer of the local speech service, but never more than a given number of bytes, and tells how many bytes
/// of a leading UTF-8 byte order mark a JSON reader skips.
/// </summary>
internal static class CappedContentReader
{
    private const int ReadBufferBytes = 8 * 1024;

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <param name="content">The body of the answer</param>
    /// <param name="maxBytes">The most bytes accepted</param>
    /// <returns>The bytes; null when the body is longer than <paramref name="maxBytes"/></returns>
    internal static async Task<byte[]?> ReadAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var collected = new MemoryStream();
        var buffer = new byte[ReadBufferBytes];
        int read;
        while ((read = await stream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (collected.Length + read > maxBytes)
            {
                return null;
            }

            collected.Write(buffer, 0, read);
        }

        return collected.ToArray();
    }

    /// <param name="body">The bytes of an answer</param>
    /// <returns>How many bytes of a leading byte order mark to skip</returns>
    internal static int SkipBom(byte[] body) => body.AsSpan().StartsWith(Utf8Bom.AsSpan()) ? Utf8Bom.Length : 0;
}
