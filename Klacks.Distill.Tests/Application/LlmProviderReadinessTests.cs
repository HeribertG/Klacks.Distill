// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class LlmProviderReadinessTests
{
    private const string BaseUrl = "https://llm.test/v1/";
    private const string StoredKey = "protected-value";

    [Test]
    public void An_enabled_model_of_a_ready_provider_is_usable()
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: true), Provider()).ShouldBeTrue();
    }

    [Test]
    public void A_disabled_model_is_not_usable_even_when_the_provider_is_ready()
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: false), Provider()).ShouldBeFalse();
    }

    [Test]
    public void An_enabled_model_of_a_disabled_provider_is_not_usable()
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: true), Provider(isEnabled: false)).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void An_enabled_model_of_a_provider_without_a_base_url_is_not_usable(string? baseUrl)
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: true), Provider(baseUrl: baseUrl)).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    public void An_enabled_model_of_a_provider_that_requires_a_key_but_has_none_is_not_usable(string? storedKey)
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: true), Provider(storedKey: storedKey)).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    public void An_enabled_model_of_a_key_free_provider_is_usable_without_a_key(string? storedKey)
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: true), Provider(requiresApiKey: false, storedKey: storedKey)).ShouldBeTrue();
    }


    [TestCase("ftp://llm.test/v1/")]
    [TestCase("http://llm.test/v1/")]
    [TestCase("https://user:pass@llm.test/v1/")]
    [TestCase("/v1/")]
    public void An_enabled_model_of_a_provider_with_an_endpoint_the_rule_refuses_is_not_usable(string baseUrl)
    {
        LlmProviderReadiness.IsUsable(Model(isEnabled: true), Provider(baseUrl: baseUrl)).ShouldBeFalse();
        LlmProviderReadiness.IsUsable(Provider(baseUrl: baseUrl)).ShouldBeFalse();
    }

    [Test]
    public void Plain_http_to_another_machine_is_usable_only_without_a_key_requirement_and_without_a_key()
    {
        const string homeNetworkUrl = "http://192.168.1.20:11434/v1/";

        LlmProviderReadiness.IsUsable(Provider(baseUrl: homeNetworkUrl, requiresApiKey: false, storedKey: null)).ShouldBeTrue();
        LlmProviderReadiness.IsUsable(Provider(baseUrl: homeNetworkUrl, requiresApiKey: false, storedKey: StoredKey)).ShouldBeFalse();
    }
    [Test]
    public void The_provider_only_overload_ignores_the_model()
    {
        LlmProviderReadiness.IsUsable(Provider()).ShouldBeTrue();
        LlmProviderReadiness.IsUsable(Provider(isEnabled: false)).ShouldBeFalse();
    }

    private static LlmModelSetting Model(bool isEnabled) => new() { ModelId = "m", ApiModelId = "m", ProviderId = "p", IsEnabled = isEnabled };

    private static LlmProviderSetting Provider(
        bool isEnabled = true, string? baseUrl = BaseUrl, bool requiresApiKey = true, string? storedKey = StoredKey) => new()
    {
        ProviderId = "p", IsEnabled = isEnabled, BaseUrl = baseUrl, RequiresApiKey = requiresApiKey, ProtectedApiKey = storedKey,
    };
}
