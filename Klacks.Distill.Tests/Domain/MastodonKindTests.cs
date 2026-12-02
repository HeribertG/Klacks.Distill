// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MastodonKindTests
{
    [Test]
    public void The_new_enum_values_are_appended_with_fixed_numbers()
    {
        ((int)SourceKind.Mastodon).ShouldBe(5);
        ((int)SourceAuthKind.MastodonToken).ShouldBe(5);
        ((int)MessagePlatform.Mastodon).ShouldBe(7);
        ((int)ChatCursorKind.NotificationList).ShouldBe(5);
    }

    [Test]
    public void The_pair_mastodon_with_a_token_is_valid_and_any_other_pair_with_mastodon_is_not()
    {
        SourceAccountKinds.IsValidPair(SourceKind.Mastodon, SourceAuthKind.MastodonToken).ShouldBeTrue();

        foreach (var authKind in Enum.GetValues<SourceAuthKind>().Where(kind => kind != SourceAuthKind.MastodonToken))
        {
            SourceAccountKinds.IsValidPair(SourceKind.Mastodon, authKind).ShouldBeFalse();
        }

        foreach (var kind in Enum.GetValues<SourceKind>().Where(kind => kind != SourceKind.Mastodon))
        {
            SourceAccountKinds.IsValidPair(kind, SourceAuthKind.MastodonToken).ShouldBeFalse();
        }

        SourceAccountKinds.ValidPairs.Where(pair => pair.Kind == SourceKind.Mastodon || pair.AuthKind == SourceAuthKind.MastodonToken)
            .ShouldBe([(SourceKind.Mastodon, SourceAuthKind.MastodonToken)]);
        SourceAccountKinds.ValidPairs.ShouldBeUnique();
    }

    [Test]
    public void A_mastodon_account_is_a_chat_account_and_not_a_mailbox_or_linked_device()
    {
        var account = new SourceAccount { Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken };

        SourceAccountKinds.IsMastodon(account).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeTrue();
        SourceAccountKinds.IsMailbox(account).ShouldBeFalse();
        SourceAccountKinds.IsLinkedDevice(account).ShouldBeFalse();
        SourceAccountKinds.IsSlack(account).ShouldBeFalse();
        SourceAccountKinds.IsTelegram(account).ShouldBeFalse();
        SourceAccountKinds.NetworkOf(account).ShouldBeNull();
    }

    [Test]
    public void Mastodon_is_a_chat_kind_for_retention()
    {
        SourceAccountKinds.ChatKinds.ShouldContain(SourceKind.Mastodon);
        SourceAccountKinds.IsChatKind(SourceKind.Mastodon).ShouldBeTrue();
    }

    [Test]
    public void A_mastodon_account_may_carry_only_the_mastodon_platform()
    {
        var account = new SourceAccount { Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken };

        var platforms = SourceAccountKinds.PlatformsOf(account);

        platforms.ShouldNotBeNull();
        platforms.ShouldBe([MessagePlatform.Mastodon]);
    }

    [TestCase(SourceKind.Mastodon, SourceAuthKind.Password)]
    [TestCase(SourceKind.Mastodon, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Slack, SourceAuthKind.MastodonToken)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MastodonToken)]
    public void A_mastodon_account_with_a_mismatching_pair_has_no_platforms(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };

        SourceAccountKinds.PlatformsOf(account).ShouldBeNull();
        SourceAccountKinds.IsMastodon(account).ShouldBeFalse();
        SourceAccountKinds.IsChat(account).ShouldBeFalse();
    }

    [Test]
    public void No_other_account_may_carry_the_mastodon_platform()
    {
        foreach (var (kind, authKind) in SourceAccountKinds.ValidPairs.Where(pair => pair.Kind != SourceKind.Mastodon))
        {
            var platforms = SourceAccountKinds.PlatformsOf(new SourceAccount { Kind = kind, AuthKind = authKind });

            platforms.ShouldNotBeNull();
            platforms.ShouldNotContain(MessagePlatform.Mastodon);
        }
    }
}
