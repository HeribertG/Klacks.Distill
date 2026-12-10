// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Only Telegram and Slack accounts learn the read state of their notes from the source (feature F37); every other kind, and a kind
/// stored with the wrong sign-in kind, does not.
/// </summary>
[TestFixture]
public class ChatReadStateKindsTests
{
    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken, true)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.TelegramSession, true)]
    [TestCase(SourceKind.Slack, SourceAuthKind.Password, false)]
    [TestCase(SourceKind.Mastodon, SourceAuthKind.MastodonToken, false)]
    [TestCase(SourceKind.Discourse, SourceAuthKind.DiscourseUserApiKey, false)]
    [TestCase(SourceKind.Misskey, SourceAuthKind.MisskeyToken, false)]
    [TestCase(SourceKind.HackerNews, SourceAuthKind.PublicProfile, false)]
    [TestCase(SourceKind.WhatsApp, SourceAuthKind.LinkedDevice, false)]
    [TestCase(SourceKind.Signal, SourceAuthKind.LinkedDevice, false)]
    [TestCase(SourceKind.Imap, SourceAuthKind.Password, false)]
    public void Only_telegram_and_slack_accounts_are_asked(SourceKind kind, SourceAuthKind authKind, bool expected) =>
        ChatReadStateKinds.Supports(new SourceAccount { Kind = kind, AuthKind = authKind }).ShouldBe(expected);
}
