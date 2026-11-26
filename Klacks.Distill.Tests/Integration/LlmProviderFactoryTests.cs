// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class LlmProviderFactoryTests
{
    private const string CompletionJson =
        """{"choices":[{"index":0,"message":{"role":"assistant","content":"hello"},"finish_reason":"stop"}],"usage":{"prompt_tokens":3,"completion_tokens":1,"total_tokens":4}}""";

    private const string TestProviderId = "local-test";
    private const string ApiKey = "test-key";
    private const string ApiModelId = "test-model";

    private DistillDbContext _context = null!;
    private DataProtectionSecretProtector _protector = null!;
    private StubHttpMessageHandler _handler = null!;
    private ServiceProvider _services = null!;
    private LlmProviderFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _handler = new StubHttpMessageHandler(CompletionJson);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddHttpClient(LlmProviderFactory.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _handler);
        _services = services.BuildServiceProvider();

        _factory = new LlmProviderFactory(
            _services,
            _services.GetRequiredService<IHttpClientFactory>(),
            new LlmSettingsRepository(_context),
            _protector);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _services.DisposeAsync();
        _handler.Dispose();
    }

    [Test]
    public async Task A_usable_default_model_sends_one_request_and_returns_the_model_text()
    {
        await AddProviderAsync(isEnabled: true, apiKey: ApiKey);
        await AddDefaultModelAsync();

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);
        var response = await llm!.Provider.ProcessAsync(new LLMProviderRequest { Message = "hi", ModelId = llm.ApiModelId });

        llm.ApiModelId.ShouldBe(ApiModelId);
        response.Success.ShouldBeTrue();
        response.Content.ShouldBe("hello");
        _handler.Requests.Count.ShouldBe(1);
        _handler.Requests[0].Headers.Authorization!.Parameter.ShouldBe(ApiKey);
    }

    [Test]
    public async Task Without_a_default_model_nothing_is_resolved()
    {
        await AddProviderAsync(isEnabled: true, apiKey: ApiKey);

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_provider_that_requires_a_key_but_has_none_is_not_resolved()
    {
        await AddProviderAsync(isEnabled: true, apiKey: null);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_disabled_provider_is_not_resolved()
    {
        await AddProviderAsync(isEnabled: false, apiKey: ApiKey);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
    }

    private async Task AddProviderAsync(bool isEnabled, string? apiKey)
    {
        _context.LlmProviderSettings.Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = TestProviderId, ProviderName = "Test", BaseUrl = "http://llm.test/v1/",
            ProtectedApiKey = apiKey is null ? null : _protector.Protect(apiKey), RequiresApiKey = true, IsEnabled = isEnabled,
        });
        await _context.SaveChangesAsync();
    }

    private async Task AddDefaultModelAsync()
    {
        _context.LlmModelSettings.Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "test", ModelName = "Test model", ApiModelId = ApiModelId,
            ProviderId = TestProviderId, IsEnabled = true, IsDefault = true,
        });
        await _context.SaveChangesAsync();
    }
}
