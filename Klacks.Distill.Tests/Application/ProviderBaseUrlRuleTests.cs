// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class ProviderBaseUrlRuleTests
{
    [TestCase("https://api.groq.com/openai/v1/", "https://api.groq.com/openai/v1/")]
    [TestCase("https://api.groq.com/openai/v1", "https://api.groq.com/openai/v1/")]
    [TestCase("  https://llm.example.org  ", "https://llm.example.org/")]
    [TestCase("http://localhost:11434/v1", "http://localhost:11434/v1/")]
    [TestCase("http://127.0.0.1:11434/v1/", "http://127.0.0.1:11434/v1/")]
    [TestCase("http://[::1]:11434/v1/", "http://[::1]:11434/v1/")]
    public void An_allowed_url_is_returned_with_a_trailing_slash_also_with_a_key(string baseUrl, string expected)
    {
        ProviderBaseUrlRule.Normalize(baseUrl, requiresApiKey: true, hasApiKey: true).ShouldBe(expected);
    }

    [Test]
    public void Plain_http_to_another_machine_is_allowed_only_for_a_provider_that_needs_no_key_and_holds_none()
    {
        const string homeNetwork = "http://192.168.1.20:11434/v1";

        ProviderBaseUrlRule.Normalize(homeNetwork, requiresApiKey: false, hasApiKey: false).ShouldBe(homeNetwork + "/");
        ProviderBaseUrlRule.Normalize(homeNetwork, requiresApiKey: false, hasApiKey: true).ShouldBeNull();
        ProviderBaseUrlRule.Normalize(homeNetwork, requiresApiKey: true, hasApiKey: false).ShouldBeNull();
    }

    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("https://user:pass@llm.example.org/v1/")]
    [TestCase("https://llm.example.org/v1/#part")]
    [TestCase("https://llm.example.org/v1/?key=abc")]
    [TestCase("/relative/v1/")]
    [TestCase("")]
    [TestCase("   ")]
    public void A_refused_url_gives_null(string baseUrl)
    {
        ProviderBaseUrlRule.Normalize(baseUrl, requiresApiKey: false, hasApiKey: false).ShouldBeNull();
    }

    [Test]
    public void A_url_longer_than_the_column_after_the_slash_is_added_gives_null()
    {
        const string prefix = "https://llm.example.org/";
        var exactlyFitting = prefix + new string('a', FieldLimits.UrlLength - prefix.Length - 1);
        var tooLongOnceSlashed = prefix + new string('a', FieldLimits.UrlLength - prefix.Length);

        ProviderBaseUrlRule.Normalize(exactlyFitting, true, true).ShouldBe(exactlyFitting + "/");
        ProviderBaseUrlRule.Normalize(tooLongOnceSlashed, true, true).ShouldBeNull();
    }

    [TestCase("http://distill-stt:8000", "http://distill-stt:8000/")]
    [TestCase(" http://distill-stt:8000/base ", "http://distill-stt:8000/base/")]
    public void An_internal_http_address_of_the_internal_host_is_normalised(string url, string expected) =>
        ProviderBaseUrlRule.NormalizeInternalHttp(url, host => host == "distill-stt").ShouldBe(expected);

    [TestCase("http://other:8000")]
    [TestCase("https://distill-stt:8000")]
    [TestCase("http://user:pw@distill-stt:8000")]
    [TestCase("http://distill-stt:8000/?a=1")]
    [TestCase("http://distill-stt:8000/#x")]
    [TestCase("")]
    [TestCase(null)]
    public void An_internal_http_address_that_breaks_the_rule_is_refused(string? url) =>
        ProviderBaseUrlRule.NormalizeInternalHttp(url, host => host == "distill-stt").ShouldBeNull();

    [Test]
    public void An_internal_http_address_longer_than_the_column_is_refused() =>
        ProviderBaseUrlRule.NormalizeInternalHttp("http://distill-stt:8000/" + new string('a', FieldLimits.UrlLength), _ => true)
            .ShouldBeNull();
}
