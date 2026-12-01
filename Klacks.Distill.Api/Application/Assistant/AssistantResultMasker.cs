// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pass a skill result makes before the model sees it, in one walk over the structure. Every string is cleaned of format
/// characters and data-block tags (so no note text can open a block, hide behind invisible characters or hide a forged token), then
/// masked as text by the session; the fields that name a person or an account (sender name, sender address, account name, display
/// name) are masked as a whole whatever the dictionary knows, because the dictionary is capped. Numbers, enums, dates and ids are no
/// text and are left as they are (the walk never hands them over), so a released word such as a platform name stays readable even
/// when a sender is named alike. Text written by Distill itself (knowledge) is neither cleaned nor masked. The pass-through session
/// still cleans the text and masks nothing.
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

        return PseudonymValueWalker.Walk(
            data,
            (name, text) =>
            {
                var clean = PromptFields.Neutralise(text);
                return name is not null && IdentityFields.Contains(name) ? session.PseudonymizeIdentity(clean) : session.PseudonymizeText(clean);
            });
    }
}
