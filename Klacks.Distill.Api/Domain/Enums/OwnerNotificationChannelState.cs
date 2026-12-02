// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Where the owner's Telegram notification channel stands. <c>NotConfigured</c>: no bot or no paired recipient yet. <c>Ready</c>:
/// messages may go out. <c>TokenRejected</c>: Telegram refused the bot token. <c>RecipientUnreachable</c>: Telegram refused the chat.
/// Stored as a small integer: append new values at the end, never renumber.
/// </summary>
public enum OwnerNotificationChannelState : short
{
    NotConfigured = 0,
    Ready = 1,
    TokenRejected = 2,
    RecipientUnreachable = 3,
}
