// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class HackerNewsKindTests
{
    [Test]
    public void The_pair_hacker_news_with_public_profile_is_valid_and_no_other_pair_with_kind_7_is()
    {
        SourceAccountKinds.IsValidPair(SourceKind.HackerNews, SourceAuthKind.PublicProfile).ShouldBeTrue();

        foreach (var authKind in Enum.GetValues<SourceAuthKind>().Where(kind => kind != SourceAuthKind.PublicProfile))
        {
            SourceAccountKinds.IsValidPair(SourceKind.HackerNews, authKind).ShouldBeFalse();
        }

        foreach (var kind in Enum.GetValues<SourceKind>().Where(kind => kind != SourceKind.HackerNews))
        {
            SourceAccountKinds.IsValidPair(kind, SourceAuthKind.PublicProfile).ShouldBeFalse();
        }
    }

    [Test]
    public void A_hacker_news_account_is_a_chat_account_not_a_mailbox_or_linked_device()
    {
        var account = HackerNews();

        SourceAccountKinds.IsHackerNews(account).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeTrue();
        SourceAccountKinds.IsChatKind(SourceKind.HackerNews).ShouldBeTrue();
        SourceAccountKinds.IsMailbox(account).ShouldBeFalse();
        SourceAccountKinds.IsLinkedDevice(account).ShouldBeFalse();
        SourceAccountKinds.IsMastodon(account).ShouldBeFalse();
        SourceAccountKinds.NetworkOf(account).ShouldBeNull();
    }

    [Test]
    public void It_holds_no_secret_and_no_other_kind_does()
    {
        SourceAccountKinds.HoldsNoSecret(HackerNews()).ShouldBeTrue();

        foreach (var (kind, authKind) in SourceAccountKinds.ValidPairs.Where(pair => pair.Kind != SourceKind.HackerNews))
        {
            SourceAccountKinds.HoldsNoSecret(new SourceAccount { Kind = kind, AuthKind = authKind }).ShouldBeFalse($"{kind}/{authKind}");
        }

        SourceAccountKinds.HoldsNoSecret(new SourceAccount { Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.Password })
            .ShouldBeFalse();
    }

    [Test]
    public void It_may_carry_only_the_hacker_news_platform()
    {
        SourceAccountKinds.PlatformsOf(HackerNews()).ShouldBe([MessagePlatform.HackerNews]);

        foreach (var (kind, authKind) in SourceAccountKinds.ValidPairs.Where(pair => pair.Kind != SourceKind.HackerNews))
        {
            SourceAccountKinds.PlatformsOf(new SourceAccount { Kind = kind, AuthKind = authKind })!
                .ShouldNotContain(MessagePlatform.HackerNews);
        }
    }

    [Test]
    public void The_new_enum_values_have_fixed_numbers()
    {
        ((int)SourceKind.HackerNews).ShouldBe(7);
        ((int)SourceAuthKind.PublicProfile).ShouldBe(8);
        ((int)MessagePlatform.HackerNews).ShouldBe(9);
        ((int)SourceConnectionTestKind.HackerNewsUserNotFound).ShouldBe(22);
    }

    private static SourceAccount HackerNews() => new() { Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile };
}
