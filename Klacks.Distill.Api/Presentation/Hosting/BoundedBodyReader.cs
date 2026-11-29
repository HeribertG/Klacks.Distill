// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Presentation.Hosting;

/// <summary>
/// Reads a request body into memory and never reads more than the limit: the first byte past the limit ends the read, so a chunked
/// body without a length, or a server without a body limit, cannot make the application buffer more than <c>maxBytes</c> plus one
/// buffer.
/// </summary>
internal static class BoundedBodyReader
{
    private const int ReadBufferBytes = 64 * 1024;

    /// <param name="body">The request body</param>
    /// <param name="maxBytes">The most the body may hold</param>
    /// <returns>The bytes of the body; null when it is larger than <paramref name="maxBytes"/></returns>
    internal static async Task<byte[]?> ReadAsync(Stream body, int maxBytes, CancellationToken cancellationToken)
    {
        using var collected = new MemoryStream();
        var buffer = new byte[ReadBufferBytes];
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (collected.Length + read > maxBytes)
            {
                return null;
            }

            collected.Write(buffer, 0, read);
        }

        return collected.ToArray();
    }
}
