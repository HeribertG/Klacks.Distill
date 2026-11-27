// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// A message addressed to the owner that a step found, before the cap is applied. <see cref="Text"/> lives only in memory inside the
/// reader; in notify-only mode it leaves the reader only as a preview (or not at all), and the context messages are empty.
/// </summary>
internal sealed record SlackCandidate(
    string ExternalId,
    string ConversationId,
    string Ts,
    string UserId,
    string Text,
    ChatContext Context,
    string Label,
    bool InThread,
    IReadOnlyList<SlackMessage> ContextMessages,
    string? FirstFileMimeType,
    string? ThreadTs);
