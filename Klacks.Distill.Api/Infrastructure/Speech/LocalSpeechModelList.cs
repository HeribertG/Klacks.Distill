// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Speech;

/// <summary>
/// Reads the answer of <c>v1/models</c> of the local speech service: a JSON object (a UTF-8 byte order mark is skipped) whose
/// <c>data</c> is an array of objects, each with an <c>id</c>. Anything else is no usable answer.
/// </summary>
internal static class LocalSpeechModelList
{
    /// <param name="body">The bytes of the answer</param>
    /// <param name="ids">The listed ids; empty when the answer is not usable</param>
    /// <returns>True when the answer has the expected shape</returns>
    internal static bool TryReadIds(byte[] body, out IReadOnlySet<string> ids)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        ids = found;
        try
        {
            using var document = JsonDocument.Parse(body.AsMemory(CappedContentReader.SkipBom(body)));
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(LocalTtsContract.DataProperty, out var data)
                || data.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (var model in data.EnumerateArray())
            {
                if (model.ValueKind != JsonValueKind.Object)
                {
                    found.Clear();
                    return false;
                }

                if (model.TryGetProperty(LocalTtsContract.IdProperty, out var id) && id.ValueKind == JsonValueKind.String)
                {
                    found.Add(id.GetString()!);
                }
            }

            return true;
        }
        catch (JsonException)
        {
            found.Clear();
            return false;
        }
    }
}
