// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What kind of source an account reads. Stored as a number: append new values at the end, never renumber. WhatsApp and
/// Signal are read only in <see cref="SourceProcessingMode.NotifyOnly"/> (no AI); Telegram is read as previews only for now (its stored mode may be Distill, its effective mode is NotifyOnly, see SourceProcessingRules); WhatsApp and Signal are linked devices whose
/// messages a helper process delivers (<see cref="SourceAuthKind.LinkedDevice"/>). Mastodon is a chat account whose notification
/// list holds the mentions, replies and direct messages addressed to the owner; it may use AI like Slack.
/// </summary>
public enum SourceKind
{
    Imap = 0,
    Slack = 1,
    Telegram = 2,
    WhatsApp = 3,
    Signal = 4,
    Mastodon = 5,
}
