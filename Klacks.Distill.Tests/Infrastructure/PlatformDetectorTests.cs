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
    [TestCase("someone@example.org", MessagePlatform.Mail)]
    [TestCase("someone@notlinkedin.com", MessagePlatform.Mail)]
    [TestCase("", MessagePlatform.Mail)]
    public void The_sender_domain_decides_the_platform(string address, MessagePlatform expected)
    {
        PlatformDetector.Detect(address).ShouldBe(expected);
    }
}
