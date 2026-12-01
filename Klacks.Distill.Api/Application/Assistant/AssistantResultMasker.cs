// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pass a skill result makes before the model sees it. The result is walked as a structure: every string is cleaned of format
/// characters and data-block tags (so no note text can open a block, hide behind invisible characters or hide a forged token), then
/// masked as text by the session; the fields that name a person or an account (sender name, sender address, account name, display
/// name) are masked as a whole whatever the dictionary knows, because the dictionary is capped. Numbers, enums, dates and ids are no
/// text; a string that is exactly an id stays. Text written by Distill itself (knowledge) is neither cleaned nor masked. The pass-through
/// session still cleans the text and masks nothing.
/// @param data - The result object of the skill
/// @param distillAuthored - True when Distill wrote the text itself
/// @param session - The masking session of the turn
/// </summary>

using System.Collections.Frozen;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Assistant;

internal static class AssistantResultMasker
{
    private static readonly FrozenSet<string> IdentityFields = new[] { "senderName", "senderAddress", "accountName", "displayName" }
        .ToFrozenSet(StringComparer.Ordinal);

    internal static JsonNode? Mask(object? data, bool distillAuthored, IPseudonymSession session)
    {
        if (distillAuthored)
        {
            return PseudonymValueWalker.Walk(data, static text => text);
        }

        return MaskNode(PseudonymValueWalker.Walk(data, PromptFields.Neutralise), session, isIdentity: false);
    }

    private static JsonNode? MaskNode(JsonNode? node, IPseudonymSession session, bool isIdentity)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                var copy = new JsonObject();
                foreach (var (name, child) in jsonObject)
                {
                    copy[name] = MaskNode(child, session, IdentityFields.Contains(name));
                }

                return copy;
            case JsonArray jsonArray:
                var items = new JsonArray();
                foreach (var child in jsonArray)
                {
                    items.Add(MaskNode(child, session, isIdentity));
                }

                return items;
            case JsonValue value when value.TryGetValue<string>(out var text):
                return JsonValue.Create(MaskText(text, session, isIdentity));
            default:
                return node?.DeepClone();
        }
    }

    private static string MaskText(string text, IPseudonymSession session, bool isIdentity)
    {
        if (Guid.TryParse(text, out _))
        {
            return text;
        }

        return isIdentity ? session.PseudonymizeIdentity(text) : session.PseudonymizeText(text);
    }
}
