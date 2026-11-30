// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The stricter endpoint rule for an address a web search proposed, and the id Distill derives from its host.
/// </summary>
[TestFixture]
public class WebProviderUrlRuleTests
{
    private const int MaxUrlLength = 200;
    private const int MaxIdLength = 50;
    private const string Prefix = "https://api.example.com/";

    [TestCase("https://api.example.com/v1", "https://api.example.com/v1/")]
    [TestCase("  https://API.example.com/v1/  ", "https://api.example.com/v1/")]
    [TestCase("https://api.example.com", "https://api.example.com/")]
    public void A_clean_https_endpoint_is_normalised_with_a_trailing_slash(string raw, string expected) =>
        WebProviderUrlRule.NormalizeBaseUrl(raw).ShouldBe(expected);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("api.example.com/v1")]
    [TestCase("http://api.example.com/v1")]
    [TestCase("ftp://api.example.com/v1")]
    [TestCase("https://localhost/v1")]
    [TestCase("https://LOCALHOST/v1")]
    [TestCase("https://sub.localhost/v1")]
    [TestCase("https://127.0.0.1/v1")]
    [TestCase("https://[::1]/v1")]
    [TestCase("https://192.168.1.5/v1")]
    [TestCase("https://8.8.8.8/v1")]
    [TestCase("https://intranet/v1")]
    [TestCase("https://api.example.com:8443/v1")]
    [TestCase("https://user:secret@api.example.com/v1")]
    [TestCase("https://api.example.com/v1?key=1")]
    [TestCase("https://api.example.com/v1#top")]
    [TestCase("https://bücher.example/v1")]
    [TestCase("https://xn--bcher-kva.example/v1")]
    [TestCase("https://api.xn--bcher-kva.example.com/v1")]
    [TestCase("https://XN--bcher-kva.example/v1")]
    [TestCase("https://api.example.com/v1\u0007")]
    [TestCase("https://api.example.com/v1‮")]
    public void An_endpoint_that_breaks_the_web_rule_is_refused(string? raw) =>
        WebProviderUrlRule.NormalizeBaseUrl(raw).ShouldBeNull();

    [Test]
    public void An_endpoint_over_the_length_cap_is_refused_and_one_exactly_at_the_cap_is_kept()
    {
        var atCap = Prefix + new string('a', MaxUrlLength - Prefix.Length - 1);
        var overCap = Prefix + new string('a', MaxUrlLength - Prefix.Length + 1);

        WebProviderUrlRule.NormalizeBaseUrl(atCap).ShouldBe(atCap + "/");
        WebProviderUrlRule.NormalizeBaseUrl(overCap).ShouldBeNull();
    }

    [TestCase("https://docs.example.com/guide/api", "https://docs.example.com/guide/api")]
    [TestCase("https://api.example.com/docs", "https://api.example.com/docs")]
    [TestCase("https://example.com/docs", "https://example.com/docs")]
    public void A_docs_page_on_the_same_registrable_domain_is_kept_as_it_is(string docs, string expected) =>
        WebProviderUrlRule.NormalizeDocsUrl(docs, "https://api.example.com/v1/").ShouldBe(expected);

    [TestCase("https://docs.other.com/guide")]
    [TestCase("https://example.com.evil.org/guide")]
    [TestCase("https://notexample.com/guide")]
    [TestCase("http://docs.example.com/guide")]
    [TestCase("https://docs.example.com:8443/guide")]
    [TestCase("https://docs.example.com/guide?x=1")]
    [TestCase("https://docs.example.com/guide#top")]
    [TestCase("https://127.0.0.1/guide")]
    [TestCase("https://xn--docs-9ua.example.com/guide")]
    [TestCase("")]
    [TestCase(null)]
    public void A_docs_page_that_breaks_the_rule_or_lies_on_another_domain_becomes_null(string? docs) =>
        WebProviderUrlRule.NormalizeDocsUrl(docs, "https://api.example.com/v1/").ShouldBeNull();

    [Test]
    public void Under_a_two_part_public_suffix_the_registrable_domain_has_three_labels()
    {
        const string baseUrl = "https://api.example.co.uk/v1/";

        WebProviderUrlRule.NormalizeDocsUrl("https://docs.example.co.uk/x", baseUrl).ShouldBe("https://docs.example.co.uk/x");
        WebProviderUrlRule.NormalizeDocsUrl("https://other.co.uk/x", baseUrl).ShouldBeNull();
    }

    [Test]
    public void A_docs_page_over_the_length_cap_becomes_null()
    {
        var docs = "https://docs.example.com/" + new string('a', MaxUrlLength);

        WebProviderUrlRule.NormalizeDocsUrl(docs, "https://api.example.com/v1/").ShouldBeNull();
    }

    [TestCase("https://api.example.com/v1/", "web-api-example-com")]
    [TestCase("https://API.Example-AI.io/x/", "web-api-example-ai-io")]
    public void The_provider_id_is_web_plus_the_host_with_every_other_character_as_a_hyphen(string baseUrl, string expected) =>
        WebProviderUrlRule.ProviderIdOf(baseUrl).ShouldBe(expected);

    [Test]
    public void A_host_that_makes_the_id_longer_than_the_id_limit_gives_no_id()
    {
        var fits = new string('a', MaxIdLength - "web-".Length - ".io".Length) + ".io";
        var tooLong = "a" + fits;

        WebProviderUrlRule.ProviderIdOf($"https://{fits}/").ShouldNotBeNull().Length.ShouldBe(MaxIdLength);
        WebProviderUrlRule.ProviderIdOf($"https://{tooLong}/").ShouldBeNull();
    }
}
