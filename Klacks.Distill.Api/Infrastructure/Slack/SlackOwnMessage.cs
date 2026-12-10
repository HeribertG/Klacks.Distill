// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// A message the owner himself wrote, as a Slack read saw it (feature F37): where, when and in which thread. No text.
/// </summary>
/// <param name="ConversationId">The conversation it was written in</param>
/// <param name="Ts">Its timestamp</param>
/// <param name="ThreadRoot">The timestamp of the thread it sits in; its own timestamp for a top-level message</param>
internal sealed record SlackOwnMessage(string ConversationId, string Ts, string ThreadRoot);
