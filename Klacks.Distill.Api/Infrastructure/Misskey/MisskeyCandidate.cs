// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// One note or chat message to hand on in a Misskey pass: its external id (<c>note:</c> or <c>chat:</c> plus the id), the addressed
/// item with the strongest context (direct message, then reply, then mention; the newest among equals), which gives the kind, the
/// sender, the text and the time, and the ids of every item of the pass that points to it, oldest first (several notifications can
/// name one note; a chat message has its own id only). Its string form shows no id, name or text.
/// </summary>
/// <param name="ExternalId">The external id of the message</param>
/// <param name="Lead">The item with the strongest context</param>
/// <param name="ItemIds">The notification ids (or the chat message id) of the pass for this message, oldest first</param>
internal sealed record MisskeyCandidate(string ExternalId, AddressedNotification Lead, IReadOnlyList<string> ItemIds)
{
    private bool PrintMembers(StringBuilder builder) => false;
}
