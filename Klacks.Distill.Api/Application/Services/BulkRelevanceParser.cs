// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Reads the verdict of the bulk pre-check. Only a JSON object with a boolean verdict counts; nothing is guessed.
/// </summary>
internal static class BulkRelevanceParser
{
    internal const string VerdictField = "deservesFullLook";

    private const char ObjectStart = '{';
    private const char ObjectEnd = '}';

    internal static bool TryParse(string content, out bool deservesFullLook)
    {
        deservesFullLook = false;
        var start = content.IndexOf(ObjectStart);
        var end = content.LastIndexOf(ObjectEnd);
        if (start < 0 || end <= start)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(content[start..(end + 1)]);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(VerdictField, out var verdict)
                || verdict.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return false;
            }

            deservesFullLook = verdict.GetBoolean();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
