// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class LlmProviderEndpointRuleTests
{
    [TestCase("https://api.deepseek.com/v1/", true, true)]
    [TestCase("https://api.deepseek.com/v1/", true, false)]
    [TestCase("HTTPS://API.DEEPSEEK.COM/v1/", true, true)]
    [TestCase("https://llm.example.org:8443/v1/", false, true)]
    public void An_https_url_is_allowed_for_any_key_situation(string baseUrl, bool requiresApiKey, bool hasApiKey)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey, hasApiKey).ShouldBeTrue();
    }

    [TestCase("http://localhost:11434/v1/")]
    [TestCase("http://127.0.0.1:11434/v1/")]
    [TestCase("http://[::1]:11434/v1/")]
    [TestCase("HTTP://LOCALHOST:11434/v1/")]
    public void An_http_url_to_this_machine_is_allowed_even_with_a_key(string baseUrl)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: true, hasApiKey: true).ShouldBeTrue();
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: false, hasApiKey: true).ShouldBeTrue();
    }

    [TestCase(true, true)]
    [TestCase(true, false)]
    public void An_http_url_to_another_host_is_invalid_when_the_provider_requires_a_key(bool requiresApiKey, bool hasApiKey)
    {
        LlmProviderEndpointRule.IsAllowed("http://192.168.1.20:11434/v1/", requiresApiKey, hasApiKey).ShouldBeFalse();
    }

    [Test]
    public void An_http_url_to_another_host_is_allowed_when_no_key_is_required_and_none_is_present()
    {
        LlmProviderEndpointRule.IsAllowed("http://192.168.1.20:11434/v1/", requiresApiKey: false, hasApiKey: false).ShouldBeTrue();
    }

    [Test]
    public void An_http_url_to_another_host_is_invalid_when_a_key_is_present_even_if_none_is_required()
    {
        LlmProviderEndpointRule.IsAllowed("http://192.168.1.20:11434/v1/", requiresApiKey: false, hasApiKey: true).ShouldBeFalse();
    }

    [TestCase("http://localhost.evil.example/v1/")]
    [TestCase("http://127.0.0.1.evil.example/v1/")]
    [TestCase("http://0.0.0.0:11434/v1/")]
    public void A_host_that_only_looks_like_loopback_is_remote(string baseUrl)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: true, hasApiKey: true).ShouldBeFalse();
    }

    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("file:///c:/models/")]
    [TestCase("ws://localhost:11434/v1/")]
    public void Any_other_scheme_is_invalid(string baseUrl)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: false, hasApiKey: false).ShouldBeFalse();
    }

    [TestCase("/v1/")]
    [TestCase("v1/chat")]
    [TestCase("localhost:11434/v1/")]
    public void A_relative_url_is_invalid(string baseUrl)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: false, hasApiKey: false).ShouldBeFalse();
    }

    [TestCase("https://user:pass@api.deepseek.com/v1/")]
    [TestCase("https://user@api.deepseek.com/v1/")]
    [TestCase("http://user:pass@localhost:11434/v1/")]
    [TestCase("http://localhost@evil.example/v1/")]
    public void A_url_with_user_info_is_invalid(string baseUrl)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: false, hasApiKey: false).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void An_empty_url_is_invalid(string? baseUrl)
    {
        LlmProviderEndpointRule.IsAllowed(baseUrl, requiresApiKey: false, hasApiKey: false).ShouldBeFalse();
    }
}
