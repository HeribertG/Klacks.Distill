// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeyKindTests
{
    [Test]
    public void The_pair_misskey_with_token_is_valid_and_no_other_pair_with_kind_6_is()
    {
        SourceAccountKinds.IsValidPair(SourceKind.Misskey, SourceAuthKind.MisskeyToken).ShouldBeTrue();

        foreach (var authKind in Enum.GetValues<SourceAuthKind>().Where(kind => kind != SourceAuthKind.MisskeyToken))
        {
            SourceAccountKinds.IsValidPair(SourceKind.Misskey, authKind).ShouldBeFalse(authKind.ToString());
        }

        foreach (var kind in Enum.GetValues<SourceKind>().Where(kind => kind != SourceKind.Misskey))
        {
            SourceAccountKinds.IsValidPair(kind, SourceAuthKind.MisskeyToken).ShouldBeFalse(kind.ToString());
        }

        SourceAccountKinds.ValidPairs.Where(pair => pair.Kind == SourceKind.Misskey || pair.AuthKind == SourceAuthKind.MisskeyToken)
            .ShouldBe([(SourceKind.Misskey, SourceAuthKind.MisskeyToken)]);
    }

    [Test]
    public void The_pair_is_appended_after_every_existing_pair()
    {
        SourceAccountKinds.ValidPairs[^1].ShouldBe((SourceKind.Misskey, SourceAuthKind.MisskeyToken));
        SourceAccountKinds.ValidPairs.ShouldBeUnique();
    }

    [Test]
    public void It_is_a_chat_account_holding_a_secret()
    {
        var account = Misskey();

        SourceAccountKinds.IsMisskey(account).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeTrue();
        SourceAccountKinds.IsChatKind(SourceKind.Misskey).ShouldBeTrue();
        SourceAccountKinds.ChatKinds.ShouldContain(SourceKind.Misskey);
        SourceAccountKinds.HoldsNoSecret(account).ShouldBeFalse();
        SourceAccountKinds.IsMailbox(account).ShouldBeFalse();
        SourceAccountKinds.IsLinkedDevice(account).ShouldBeFalse();
        SourceAccountKinds.IsMastodon(account).ShouldBeFalse();
        SourceAccountKinds.IsHackerNews(account).ShouldBeFalse();
        SourceAccountKinds.IsDiscourse(account).ShouldBeFalse();
        SourceAccountKinds.NetworkOf(account).ShouldBeNull();
        SourceAccountKinds.IsMisskey(new SourceAccount { Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MastodonToken }).ShouldBeFalse();
        SourceAccountKinds.IsMisskey(new SourceAccount { Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MisskeyToken }).ShouldBeFalse();
    }

    [Test]
    public void It_may_carry_only_the_misskey_platform()
    {
        SourceAccountKinds.PlatformsOf(Misskey()).ShouldBe([MessagePlatform.Misskey]);

        foreach (var (kind, authKind) in SourceAccountKinds.ValidPairs.Where(pair => pair.Kind != SourceKind.Misskey))
        {
            SourceAccountKinds.PlatformsOf(new SourceAccount { Kind = kind, AuthKind = authKind })!
                .ShouldNotContain(MessagePlatform.Misskey, $"{kind}/{authKind}");
        }

        SourceAccountKinds.PlatformsOf(new SourceAccount { Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.Password }).ShouldBeNull();
    }

    [Test]
    public void The_new_enum_values_have_fixed_numbers()
    {
        ((int)SourceKind.Misskey).ShouldBe(6);
        ((int)SourceAuthKind.MisskeyToken).ShouldBe(6);
        ((int)MessagePlatform.Misskey).ShouldBe(8);
        ((int)SourceConnectionTestKind.MisskeyRateLimited).ShouldBe(24);
        ((int)SourceConnectionTestKind.MisskeyChatUnavailable).ShouldBe(25);
    }

    [Test]
    public void The_authorisation_enums_have_the_members_of_the_contract()
    {
        Enum.GetNames<MisskeyProbeKind>().ShouldBe(["Ok", "NotMisskey", "TooOld", "RateLimited", "Unavailable"]);
        Enum.GetNames<MisskeyAuthorisationState>().ShouldBe(
            ["Pending", "Created", "Renewed", "Expired", "AlreadyExists", "WrongAccount", "MissingPermission", "RateLimited", "Failed"]);
        Enum.GetNames<StartMisskeyAuthorisationResult>().ShouldBe(
            ["Started", "InvalidServer", "InvalidName", "NotMisskey", "TooOld", "TooManyPending", "RateLimited", "ServerUnavailable", "UnknownAccount", "NotMisskeyAccount"]);
        Enum.GetNames<MisskeyTokenProbeResult>().ShouldBe(["Ok", "Refused", "MissingPermission", "RateLimited", "Unavailable"]);
        Enum.GetNames<MisskeyItemKind>().ShouldBe(["Note", "Chat"]);
    }

    [Test]
    public void The_identity_shows_neither_id_nor_name_in_its_string_form()
    {
        new MisskeyIdentity("9abcdefghi", "anna").ToString().ShouldNotContain("anna");
        new MisskeyIdentity("9abcdefghi", "anna").ToString().ShouldNotContain("9abcdefghi");
    }

    private static SourceAccount Misskey() => new() { Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken };
}
