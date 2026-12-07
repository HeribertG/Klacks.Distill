// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mail;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class PlatformDetectorTests
{
    [TestCase("messages-noreply@linkedin.com", MessagePlatform.LinkedIn)]
    [TestCase("notifications-noreply@e.linkedin.com", MessagePlatform.LinkedIn)]
    [TestCase("noreply@redditmail.com", MessagePlatform.Reddit)]
    [TestCase("notifications@discord.com", MessagePlatform.Discord)]
    [TestCase("noreply@discordapp.com", MessagePlatform.Discord)]
    [TestCase("no-reply@account.tiktok.com", MessagePlatform.TikTok)]
    [TestCase("no_reply@snapchat.com", MessagePlatform.Snapchat)]
    [TestCase("digest-noreply@quora.com", MessagePlatform.Quora)]
    [TestCase("recommendations@inspire.pinterest.com", MessagePlatform.Pinterest)]
    [TestCase("no-reply@tumblr.com", MessagePlatform.Tumblr)]
    [TestCase("no-reply@teams.mail.microsoft", MessagePlatform.Teams)]
    [TestCase("security@facebookmail.com", MessagePlatform.Facebook)]
    [TestCase("notification@facebook.com", MessagePlatform.Facebook)]
    [TestCase("no-reply@mail.instagram.com", MessagePlatform.Instagram)]
    [TestCase("someone@meta.com", MessagePlatform.Mail)]
    [TestCase("no-reply@mail.microsoft", MessagePlatform.Mail)]
    [TestCase("someone@discord.gg", MessagePlatform.Mail)]
    [TestCase("noreply@Discord.COM.", MessagePlatform.Discord)]
    [TestCase("x@a_b.discord.com", MessagePlatform.Mail)]
    [TestCase("x@a..discord.com", MessagePlatform.Mail)]
    [TestCase("x@-a.discord.com", MessagePlatform.Mail)]
    [TestCase("someone@example.org", MessagePlatform.Mail)]
    [TestCase("someone@notlinkedin.com", MessagePlatform.Mail)]
    [TestCase("", MessagePlatform.Mail)]
    public void The_sender_domain_decides_the_platform(string address, MessagePlatform expected)
    {
        PlatformDetector.Detect(address).ShouldBe(expected);
    }

    [Test]
    public void Only_a_single_from_address_gives_a_platform()
    {
        PlatformDetector.Detect(["noreply@discord.com"]).ShouldBe(MessagePlatform.Discord);
        PlatformDetector.Detect(["a@discord.com", "b@evil.example"]).ShouldBe(MessagePlatform.Mail);
        PlatformDetector.Detect(["b@evil.example", "a@discord.com"]).ShouldBe(MessagePlatform.Mail);
        PlatformDetector.Detect(["a@discord.com", "b@discord.com"]).ShouldBe(MessagePlatform.Mail);
        PlatformDetector.Detect([]).ShouldBe(MessagePlatform.Mail);
    }
}
