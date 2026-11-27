// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class TelegramKindTests
{
    [Test]
    public void The_stored_numbers_are_appended_and_never_renumbered()
    {
        ((int)SourceKind.Telegram).ShouldBe(2);
        ((int)SourceAuthKind.TelegramSession).ShouldBe(3);
        ((int)MessagePlatform.Telegram).ShouldBe(4);
        ((int)ChatContext.Reply).ShouldBe(4);
        ((int)ChatCursorKind.DialogList).ShouldBe(4);
    }

    [Test]
    public void Telegram_with_a_session_is_a_valid_pair_and_a_chat_account()
    {
        var account = new SourceAccount { Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession };

        SourceAccountKinds.IsValidPair(SourceKind.Telegram, SourceAuthKind.TelegramSession).ShouldBeTrue();
        SourceAccountKinds.IsTelegram(account).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeTrue();
        SourceAccountKinds.IsSlack(account).ShouldBeFalse();
        SourceAccountKinds.IsMailbox(account).ShouldBeFalse();
    }

    [TestCase(SourceKind.Telegram, SourceAuthKind.Password)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Slack, SourceAuthKind.TelegramSession)]
    [TestCase(SourceKind.Imap, SourceAuthKind.TelegramSession)]
    public void Every_other_pair_with_telegram_is_routed_nowhere(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };

        SourceAccountKinds.IsValidPair(kind, authKind).ShouldBeFalse();
        SourceAccountKinds.IsTelegram(account).ShouldBeFalse();
        SourceAccountKinds.IsChat(account).ShouldBe(SourceAccountKinds.IsSlack(account));
    }

    [Test]
    public void A_slack_account_is_a_chat_account_and_a_mailbox_is_not()
    {
        SourceAccountKinds.IsChat(new SourceAccount { Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken }).ShouldBeTrue();
        SourceAccountKinds.IsChat(new SourceAccount { Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password }).ShouldBeFalse();
    }
}
