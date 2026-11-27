// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// What the reader knows about the sender of a message while the bot switch is off: a person, a bot or app, or not known yet (the
/// message carries a bot id and a user id whose <c>is_bot</c> no lookup could give in this pass).
/// </summary>
internal enum SlackSenderKind
{
    Person = 0,
    Bot = 1,
    Unknown = 2,
}
