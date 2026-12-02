// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class DiscourseKindTests
{
    [Test]
    public void The_pair_discourse_with_user_api_key_is_valid_and_no_other_pair_with_kind_8_is()
    {
        SourceAccountKinds.IsValidPair(SourceKind.Discourse, SourceAuthKind.DiscourseUserApiKey).ShouldBeTrue();

        foreach (var authKind in Enum.GetValues<SourceAuthKind>().Where(kind => kind != SourceAuthKind.DiscourseUserApiKey))
        {
            SourceAccountKinds.IsValidPair(SourceKind.Discourse, authKind).ShouldBeFalse(authKind.ToString());
        }

        foreach (var kind in Enum.GetValues<SourceKind>().Where(kind => kind != SourceKind.Discourse))
        {
            SourceAccountKinds.IsValidPair(kind, SourceAuthKind.DiscourseUserApiKey).ShouldBeFalse(kind.ToString());
        }
    }

    [Test]
    public void It_is_a_chat_account_holding_a_secret()
    {
        var account = Discourse();

        SourceAccountKinds.IsDiscourse(account).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeTrue();
        SourceAccountKinds.IsChatKind(SourceKind.Discourse).ShouldBeTrue();
        SourceAccountKinds.ChatKinds.ShouldContain(SourceKind.Discourse);
        SourceAccountKinds.HoldsNoSecret(account).ShouldBeFalse();
        SourceAccountKinds.IsMailbox(account).ShouldBeFalse();
        SourceAccountKinds.IsLinkedDevice(account).ShouldBeFalse();
        SourceAccountKinds.IsMastodon(account).ShouldBeFalse();
        SourceAccountKinds.IsHackerNews(account).ShouldBeFalse();
        SourceAccountKinds.NetworkOf(account).ShouldBeNull();
        SourceAccountKinds.IsDiscourse(new SourceAccount { Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.MastodonToken }).ShouldBeFalse();
    }

    [Test]
    public void It_may_carry_only_the_discourse_platform()
    {
        SourceAccountKinds.PlatformsOf(Discourse()).ShouldBe([MessagePlatform.Discourse]);

        foreach (var (kind, authKind) in SourceAccountKinds.ValidPairs.Where(pair => pair.Kind != SourceKind.Discourse))
        {
            SourceAccountKinds.PlatformsOf(new SourceAccount { Kind = kind, AuthKind = authKind })!
                .ShouldNotContain(MessagePlatform.Discourse, $"{kind}/{authKind}");
        }

        SourceAccountKinds.PlatformsOf(new SourceAccount { Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.Password }).ShouldBeNull();
    }

    [Test]
    public void The_new_enum_values_have_fixed_numbers()
    {
        ((int)SourceKind.Discourse).ShouldBe(8);
        ((int)SourceAuthKind.DiscourseUserApiKey).ShouldBe(7);
        ((int)MessagePlatform.Discourse).ShouldBe(10);
        ((int)SourceConnectionTestKind.DiscourseRateLimited).ShouldBe(23);
    }

    private static SourceAccount Discourse() => new() { Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey };
}
