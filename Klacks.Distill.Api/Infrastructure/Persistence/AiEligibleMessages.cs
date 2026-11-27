// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The one filter every query must use that selects message references (or their notes, sender names, labels or previews) for any
/// model request: the bulk re-check today, and in later stages the memory and embeddings (1b), the command loop (1c), the MCP server
/// and any model-written digest. A reference with <see cref="MessageRef.ExcludedFromAi"/> set never passes it.
/// </summary>
public static class AiEligibleMessages
{
    public static IQueryable<MessageRef> AiEligible(this IQueryable<MessageRef> messages) =>
        messages.Where(message => !message.ExcludedFromAi);
}
