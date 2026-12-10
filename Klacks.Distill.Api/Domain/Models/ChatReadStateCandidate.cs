// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One stored chat note whose read state and answered flag a Telegram or Slack pass (or a recheck on the owner's return) asks about
/// (feature F37).
/// </summary>
/// <param name="ExternalId">The external id of its message reference (<c>TelegramMessageId</c> or <c>ChatMessageId</c>)</param>
/// <param name="ChatContext">Where the message reached the owner (direct, group, mention, reply), or null when not stored</param>
/// <param name="ThreadTs">The Slack thread timestamp the message sits in, or null (always null for Telegram)</param>
/// <param name="SourceAnswered">Whether a check already found it answered; such a note needs no answered check any more</param>
public sealed record ChatReadStateCandidate(string ExternalId, ChatContext? ChatContext, string? ThreadTs, bool SourceAnswered);
