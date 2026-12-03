// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How Distill logs in to a source: with a stored password, with an access token obtained from a stored Microsoft refresh token,
/// with a stored Slack user token, with a stored Telegram session, as a linked device whose keys a helper keeps in its encrypted
/// store, or with a stored Mastodon access token that the owner created in his own instance. <see cref="PublicProfile"/> is no
/// credential at all: the account stores only a public user name (Hacker News). <see cref="DiscourseUserApiKey"/> is a Discourse
/// user API key with the scope <c>read</c> only, obtained through the forum's device authorisation. <see cref="MisskeyToken"/> is a Misskey access token with exactly the
/// permissions <c>read:notifications</c> and <c>read:chat</c>, obtained through MiAuth with polling. Stored as a number: append new values at the end, never renumber.
/// </summary>
public enum SourceAuthKind
{
    Password = 0,
    MicrosoftOAuth = 1,
    SlackUserToken = 2,
    TelegramSession = 3,
    LinkedDevice = 4,
    MastodonToken = 5,
    MisskeyToken = 6,
    DiscourseUserApiKey = 7,
    PublicProfile = 8,
}
