// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reads a list of ids the model sent: a JSON array of id strings, a list of strings, or one id string alone. The list must hold
/// from one to <see cref="AssistantActionDefaults.MaxTargets"/> ids, each a valid id; duplicates are dropped. Anything else is no list.
/// </summary>
public static class AssistantIdListReader
{
    public static bool TryRead(object? raw, out IReadOnlyList<Guid> ids)
    {
        ids = [];
        var texts = raw switch
        {
            JsonElement { ValueKind: JsonValueKind.Array } array => array.EnumerateArray()
                .Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : null).ToList(),
            JsonElement { ValueKind: JsonValueKind.String } single => [single.GetString()],
            string single => [single],
            IEnumerable sequence => sequence.Cast<object?>().Select(item => item as string).ToList(),
            _ => null,
        };
        if (texts is null || texts.Count == 0 || texts.Count > AssistantActionDefaults.MaxTargets)
        {
            return false;
        }

        var read = new List<Guid>(texts.Count);
        foreach (var text in texts)
        {
            if (text is null || !Guid.TryParse(text.Trim(), out var id))
            {
                return false;
            }

            if (!read.Contains(id))
            {
                read.Add(id);
            }
        }

        ids = read;
        return true;
    }
}
