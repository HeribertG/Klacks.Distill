// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeyNotificationTypesTests
{
    private static readonly string[] PublicVisibilities = ["public", "home", "followers", null!, string.Empty];

    [TestCase("mention", NetworkNotificationKind.Mention)]
    [TestCase("reply", NetworkNotificationKind.Reply)]
    [TestCase("quote", NetworkNotificationKind.Mention)]
    public void Mention_reply_and_quote_map(string type, NetworkNotificationKind kind)
    {
        foreach (var visibility in PublicVisibilities)
        {
            MisskeyNotificationTypes.KindOf(type, visibility).ShouldBe(kind, visibility);
        }
    }

    [TestCase("mention")]
    [TestCase("reply")]
    [TestCase("quote")]
    public void A_specified_note_is_a_direct_message_for_each_of_them(string type)
    {
        MisskeyNotificationTypes.KindOf(type, "specified").ShouldBe(NetworkNotificationKind.DirectMessage);
        MisskeyNotificationTypes.KindOf(type, MisskeyNotificationTypes.SpecifiedVisibility).ShouldBe(NetworkNotificationKind.DirectMessage);
        MisskeyNotificationTypes.KindOf(type, "Specified").ShouldNotBe(NetworkNotificationKind.DirectMessage);
        MisskeyNotificationTypes.KindOf(type, "specified ").ShouldNotBe(NetworkNotificationKind.DirectMessage);
    }

    [TestCase("note")]
    [TestCase("follow")]
    [TestCase("renote")]
    [TestCase("reaction")]
    [TestCase("pollEnded")]
    [TestCase("scheduledNotePosted")]
    [TestCase("scheduledNotePostFailed")]
    [TestCase("receiveFollowRequest")]
    [TestCase("followRequestAccepted")]
    [TestCase("roleAssigned")]
    [TestCase("chatRoomInvitationReceived")]
    [TestCase("achievementEarned")]
    [TestCase("exportCompleted")]
    [TestCase("login")]
    [TestCase("createToken")]
    [TestCase("app")]
    [TestCase("test")]
    [TestCase("pollVote")]
    [TestCase("groupInvited")]
    [TestCase("somethingNew")]
    [TestCase("")]
    [TestCase("Mention")]
    [TestCase("MENTION")]
    [TestCase("mention ")]
    [TestCase(null)]
    public void Every_other_type_is_noise(string? type)
    {
        foreach (var visibility in new[] { "public", "specified", null })
        {
            MisskeyNotificationTypes.KindOf(type, visibility).ShouldBeNull($"{type}/{visibility}");
        }
    }

    [Test]
    public void The_addressed_types_are_exactly_mention_reply_and_quote()
    {
        MisskeyNotificationTypes.Addressed.ShouldBe(["mention", "reply", "quote"]);
        MisskeyNotificationTypes.Mention.ShouldBe("mention");
        MisskeyNotificationTypes.Reply.ShouldBe("reply");
        MisskeyNotificationTypes.Quote.ShouldBe("quote");
        MisskeyNotificationTypes.SpecifiedVisibility.ShouldBe("specified");
    }
}
