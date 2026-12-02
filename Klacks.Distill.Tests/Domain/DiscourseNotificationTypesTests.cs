// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class DiscourseNotificationTypesTests
{
    [TestCase(1, NetworkNotificationKind.Mention)]
    [TestCase(2, NetworkNotificationKind.Reply)]
    [TestCase(3, NetworkNotificationKind.Mention)]
    [TestCase(6, NetworkNotificationKind.DirectMessage)]
    public void Only_mention_reply_quote_and_private_message_are_addressed(int type, NetworkNotificationKind kind)
    {
        DiscourseNotificationTypes.KindOf(type).ShouldBe(kind);
        DiscourseNotificationTypes.FilterValue.ShouldBe("mentioned,replied,quoted,private_message");
    }

    [TestCase(4)]
    [TestCase(5)]
    [TestCase(7)]
    [TestCase(9)]
    [TestCase(11)]
    [TestCase(15)]
    [TestCase(25)]
    [TestCase(29)]
    [TestCase(30)]
    [TestCase(800)]
    [TestCase(-1)]
    [TestCase(0)]
    public void Invitation_group_mention_chat_like_and_unknown_are_noise(int type) =>
        DiscourseNotificationTypes.KindOf(type).ShouldBeNull();
}
