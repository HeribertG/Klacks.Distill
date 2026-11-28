// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// A webLink from Graph is handed to the browser only on the three Outlook on the web hosts, over https, on the path "/owa/" with a
/// query, without user info, port or fragment (decision D7).
/// </summary>
[TestFixture]
public class OutlookWebLinkRuleTests
{
    [TestCase("https://outlook.live.com/owa/?ItemID=AQMk%3D&exvsurl=1&viewmodel=ReadMessageItem")]
    [TestCase("https://outlook.office.com/owa/?ItemID=AAMk&exvsurl=1&viewmodel=ReadMessageItem")]
    [TestCase("https://OUTLOOK.OFFICE365.COM/owa/?ItemID=AAMk&exvsurl=1&viewmodel=ReadMessageItem")]
    public void A_weblink_of_outlook_on_the_web_is_accepted(string url)
    {
        InternetUri(OutlookWebLinkRule.Normalize(url)).Host.ShouldBe(new Uri(url).Host.ToLowerInvariant());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("http://outlook.live.com/owa/?ItemID=x")]
    [TestCase("https://outlook.live.com.evil.example/owa/?ItemID=x")]
    [TestCase("https://evil.example/owa/?ItemID=x")]
    [TestCase("https://user@outlook.live.com/owa/?ItemID=x")]
    [TestCase("https://outlook.live.com:8443/owa/?ItemID=x")]
    [TestCase("https://outlook.live.com/owa/?ItemID=x#fragment")]
    [TestCase("https://outlook.live.com/owa/")]
    [TestCase("https://outlook.live.com/mail/?ItemID=x")]
    [TestCase("https://outlook.live.com//evil.example/owa/?ItemID=x")]
    [TestCase("javascript:alert(1)")]
    [TestCase("/owa/?ItemID=x")]
    [TestCase("https://outlook.office365.us/owa/?ItemID=x")]
    public void Anything_else_is_refused(string? url)
    {
        OutlookWebLinkRule.Normalize(url).ShouldBeNull();
    }

    [Test]
    public void A_weblink_longer_than_the_cap_is_refused()
    {
        var item = new string('A', 4000);

        OutlookWebLinkRule.Normalize($"https://outlook.live.com/owa/?ItemID={item}").ShouldBeNull();
    }

    private static Uri InternetUri(string? value) => new(value.ShouldNotBeNull());
}
