// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Anthropic client's key check goes only to the stored endpoint, never to Anthropic's fixed address.
/// </summary>
[TestFixture]
public class AnthropicProviderEndpointTests
{
    private const string ApiKey = "anthropic-endpoint-key-93be";

    [Test]
    public async Task The_key_check_goes_only_to_the_stored_endpoint()
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(new ConfigurationBuilder().Build()).BuildServiceProvider();
        await using var _ = services;
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var factory = new LlmProviderFactory(
            services, Substitute.For<IHttpClientFactory>(), Substitute.For<ILlmSettingsRepository>(), protector,
            NullLogger<LlmProviderFactory>.Instance);
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var stored = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.Anthropic, ProviderName = "Anthropic",
            BaseUrl = "https://anthropic-proxy.test/api/v1/", ApiVersion = "2023-06-01", ProtectedApiKey = protector.Protect(ApiKey),
            RequiresApiKey = true, IsEnabled = true, Priority = 1,
        };
        var provider = factory.CreateProvider(stored, new HttpClient(handler, disposeHandler: false)).ShouldNotBeNull();

        (await provider.ValidateApiKeyAsync(ApiKey)).ShouldBeTrue();

        handler.Requests.Single().RequestUri.ShouldBe(new Uri("https://anthropic-proxy.test/api/v1/messages"));
    }
}
