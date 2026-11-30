// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Reads the body of an answer into memory, but never more than a cap.
/// </summary>
internal static class CappedBody
{
    private const int ReadBufferBytes = 81920;

    /// <param name="response">The answer whose body is read</param>
    /// <param name="maxBytes">The most that is read</param>
    /// <returns>The body, or null when it is bigger than the cap</returns>
    internal static async Task<byte[]?> ReadAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadBufferBytes];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
