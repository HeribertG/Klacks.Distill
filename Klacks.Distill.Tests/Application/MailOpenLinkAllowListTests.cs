// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// An address leaves the API only as https on one of the exact hosts of the allow-list: no other scheme, no look-alike or sub-domain
/// host, no user info, no other port.
/// </summary>
[TestFixture]
public class MailOpenLinkAllowListTests
{
    [TestCase("https://mail.google.com/mail/u/?authuser=me%40gmail.com")]
    [TestCase("https://MAIL.GOOGLE.COM/mail/u/")]
    [TestCase("https://www.gmx.net/mail/")]
    [TestCase("https://www.gmx.ch/mail/")]
    [TestCase("https://web.de/email/")]
    [TestCase("https://www.icloud.com/mail")]
    [TestCase("https://outlook.live.com/mail/0/")]
    [TestCase("https://outlook.office.com/mail/")]
    public void An_https_address_on_an_exact_allowed_host_is_allowed(string url)
    {
        MailOpenLinkAllowList.IsAllowed(url).ShouldBeTrue();
    }

    [TestCase("http://mail.google.com/mail/u/")]
    [TestCase("https://mail.google.com.evil.example/")]
    [TestCase("https://evilmail.google.com/")]
    [TestCase("https://sub.mail.google.com/")]
    [TestCase("https://google.com/")]
    [TestCase("https://evil.example/mail.google.com")]
    [TestCase("https://mail.google.com@evil.example/")]
    [TestCase("https://user@mail.google.com/")]
    [TestCase("https://user:pass@mail.google.com/")]
    [TestCase("https://mail.google.com:8443/")]
    [TestCase("https://mail.google.com./")]
    [TestCase("//mail.google.com/")]
    [TestCase("/mail/u/")]
    [TestCase("javascript:alert(1)")]
    [TestCase("ftp://mail.google.com/")]
    [TestCase("https://web.de.evil.example/email/")]
    [TestCase("https://evilweb.de/email/")]
    [TestCase("https://www.gmx.net.evil.example/mail/")]
    [TestCase("https://gmx.net/")]
    [TestCase("https://www.gmx.de/")]
    [TestCase("https://icloud.com/mail")]
    [TestCase("https://outlook.live.com.evil.example/mail/")]
    [TestCase("https://outlook.office365.com/mail/")]
    [TestCase("")]
    [TestCase(" ")]
    [TestCase(null)]
    public void Anything_else_is_refused(string? url)
    {
        MailOpenLinkAllowList.IsAllowed(url).ShouldBeFalse();
    }
}
