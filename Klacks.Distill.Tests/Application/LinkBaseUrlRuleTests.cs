// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The rule for the link base the owner sets: an absolute http or https address with a host and an optional port, nothing else (no
/// user information, no query, no fragment, no path, no white space), at most 200 characters; blank means "no link".
/// </summary>
[TestFixture]
public class LinkBaseUrlRuleTests
{
    [TestCase("http://127.0.0.1:5080", "http://127.0.0.1:5080")]
    [TestCase("https://distill.example.test/", "https://distill.example.test")]
    [TestCase("https://distill.example.test", "https://distill.example.test")]
    [TestCase("  https://distill.example.test/  ", "https://distill.example.test")]
    [TestCase("HTTPS://Distill.Example.Test:8443/", "https://distill.example.test:8443")]
    [TestCase("http://localhost:5080/", "http://localhost:5080")]
    public void A_plain_http_or_https_address_is_accepted_and_normalized(string raw, string expected)
    {
        LinkBaseUrlRule.TryNormalize(raw, out var normalized).ShouldBeTrue();
        normalized.ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Blank_means_no_link_and_is_accepted(string? raw)
    {
        LinkBaseUrlRule.TryNormalize(raw, out var normalized).ShouldBeTrue();
        normalized.ShouldBeNull();
    }

    [TestCase("ftp://x")]
    [TestCase("https://u:p@x")]
    [TestCase("https://u@x")]
    [TestCase("https://x/?a=1")]
    [TestCase("https://x/?")]
    [TestCase("https://x/#f")]
    [TestCase("https://x/#")]
    [TestCase("https://x/sub")]
    [TestCase("https://x/sub/")]
    [TestCase("javascript:alert(1)")]
    [TestCase("distill.example.test")]
    [TestCase("//distill.example.test")]
    [TestCase("https://")]
    [TestCase("https://x y")]
    [TestCase("https://x/\u0001")]
    [TestCase("https://x\\sub")]
    [TestCase("file:///etc/passwd")]
    [TestCase("https://@x")]
    [TestCase("https://x@")]
    [TestCase("https://\uFF45xample.org")]
    [TestCase("https://exa\u200Bmple.org")]
    [TestCase("https://example.org\u200B")]
    [TestCase("\u200Bhttps://example.org")]
    [TestCase("https://b\u00FCcher.example")]
    [TestCase("https://exa\u0301mple.org")]
    [TestCase("https://x\u007F")]
    public void Anything_but_a_plain_address_is_refused(string raw)
    {
        LinkBaseUrlRule.TryNormalize(raw, out var normalized).ShouldBeFalse();
        normalized.ShouldBeNull();
    }

    [Test]
    public void More_than_two_hundred_characters_are_refused_and_exactly_two_hundred_are_accepted()
    {
        const string prefix = "https://";
        const string suffix = ".example.test";
        var accepted = prefix + new string('a', FieldLimits.LinkBaseUrlLength - prefix.Length - suffix.Length) + suffix;
        var refused = prefix + new string('a', FieldLimits.LinkBaseUrlLength + 1 - prefix.Length - suffix.Length) + suffix;

        accepted.Length.ShouldBe(FieldLimits.LinkBaseUrlLength);
        refused.Length.ShouldBe(FieldLimits.LinkBaseUrlLength + 1);
        LinkBaseUrlRule.TryNormalize(accepted, out _).ShouldBeTrue();
        LinkBaseUrlRule.TryNormalize(refused, out var normalized).ShouldBeFalse();
        normalized.ShouldBeNull();
    }

    [TestCase("https://distill.example.test", "https://distill.example.test/dashboard")]
    [TestCase("https://distill.example.test/", "https://distill.example.test/dashboard")]
    [TestCase("http://127.0.0.1:5080", "http://127.0.0.1:5080/dashboard")]
    public void The_dashboard_url_is_the_base_and_the_dashboard_path(string baseUrl, string expected) =>
        LinkBaseUrlRule.DashboardUrl(baseUrl).ShouldBe(expected);
}
