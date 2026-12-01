// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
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
    private const string DefaultBaseUrl = "https://llm.test/v1/";
    private const string GarbageStoredKey = "not-a-protected-payload";

    private DistillDbContext _context = null!;
    private DataProtectionSecretProtector _protector = null!;
    private StubHttpMessageHandler _handler = null!;
    private ServiceProvider _services = null!;
    private LlmProviderFactory _factory = null!;
    private LogCapture _log = null!;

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

        _log = new LogCapture();
        _factory = new LlmProviderFactory(
            _services,
            _services.GetRequiredService<IHttpClientFactory>(),
            new LlmSettingsRepository(_context),
            _protector,
            new CapturingLogger<LlmProviderFactory>(_log));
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

    [Test]
    public async Task A_stored_key_from_another_key_ring_resolves_to_null_and_logs_one_error()
    {
        var foreignProtector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var foreignValue = foreignProtector.Protect(ApiKey);
        await AddProviderWithStoredKeyAsync(foreignValue, requiresApiKey: true);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();

        AssertOneErrorWithoutSecrets(foreignValue);
    }

    [Test]
    public async Task A_stored_value_that_is_not_a_protected_payload_resolves_to_null_and_logs_one_error()
    {
        await AddProviderWithStoredKeyAsync(GarbageStoredKey, requiresApiKey: true);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();

        AssertOneErrorWithoutSecrets(GarbageStoredKey);
    }

    [Test]
    public async Task A_provider_without_key_requirement_and_without_key_resolves()
    {
        await AddProviderWithStoredKeyAsync(null, requiresApiKey: false);
        await AddDefaultModelAsync();

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);

        llm.ShouldNotBeNull();
        _log.ErrorCount.ShouldBe(0);
    }

    [Test]
    public async Task A_stored_empty_key_counts_as_no_key()
    {
        await AddProviderWithStoredKeyAsync(string.Empty, requiresApiKey: false);
        await AddDefaultModelAsync();

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);

        llm.ShouldNotBeNull();
        _log.ErrorCount.ShouldBe(0);
    }

    [Test]
    public async Task A_stored_empty_key_does_not_satisfy_a_provider_that_requires_one()
    {
        await AddProviderWithStoredKeyAsync(string.Empty, requiresApiKey: true);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_disabled_default_model_is_not_resolved()
    {
        await AddProviderAsync(isEnabled: true, apiKey: ApiKey);
        await AddDefaultModelAsync(isEnabled: false);

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public async Task A_default_model_whose_provider_row_is_missing_is_not_resolved()
    {
        var repository = Substitute.For<ILlmSettingsRepository>();
        repository.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "test", ModelName = "Test model", ApiModelId = ApiModelId,
            ProviderId = TestProviderId, IsEnabled = true, IsDefault = true,
        });
        var factory = new LlmProviderFactory(
            _services, _services.GetRequiredService<IHttpClientFactory>(), repository, _protector, new CapturingLogger<LlmProviderFactory>(_log));

        (await factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
        _handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_database_refuses_a_model_whose_provider_row_is_missing()
    {
        await Should.ThrowAsync<DbUpdateException>(() => AddDefaultModelAsync());
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task A_provider_without_a_base_url_is_not_resolved(string? baseUrl)
    {
        await AddProviderWithStoredKeyAsync(_protector.Protect(ApiKey), requiresApiKey: true, baseUrl: baseUrl);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
    }

    [TestCase("ftp://llm.test/v1/")]
    [TestCase("http://llm.test/v1/")]
    [TestCase("https://user:pass@llm.test/v1/")]
    public async Task A_stored_base_url_the_rule_refuses_resolves_to_null_and_no_request_is_sent(string baseUrl)
    {
        await AddProviderWithStoredKeyAsync(_protector.Protect(ApiKey), requiresApiKey: true, baseUrl: baseUrl);
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();

        _handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task Plain_http_to_this_machine_still_resolves_with_a_key()
    {
        await AddProviderWithStoredKeyAsync(_protector.Protect(ApiKey), requiresApiKey: true, baseUrl: "http://localhost:11434/v1/");
        await AddDefaultModelAsync();

        (await _factory.ResolveDefaultAsync(CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task A_generic_provider_hands_its_base_url_on_as_the_candidate_for_the_local_rule()
    {
        await AddProviderWithStoredKeyAsync(null, requiresApiKey: false, baseUrl: "http://ollama:11434/v1/");
        await AddDefaultModelAsync();

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);

        llm!.LocalCandidateBaseUrl.ShouldBe("http://ollama:11434/v1/");
    }

    [TestCase("openai")]
    [TestCase("anthropic")]
    [TestCase("google")]
    [TestCase("mistral")]
    [TestCase("deepseek")]
    public async Task A_named_provider_never_hands_a_base_url_on_even_when_it_looks_local(string providerId)
    {
        await AddProviderWithStoredKeyAsync(null, requiresApiKey: false, baseUrl: "http://localhost:11434/v1/", providerId: providerId);
        await AddDefaultModelAsync(providerId: providerId);

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);

        llm.ShouldNotBeNull();
        llm.LocalCandidateBaseUrl.ShouldBeNull();
    }

    private void AssertOneErrorWithoutSecrets(string protectedValue)
    {
        _log.ErrorCount.ShouldBe(1);
        _log.AllText.Where(text => text.Contains(ApiKey, StringComparison.Ordinal)
            || text.Contains(protectedValue, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    private Task AddProviderAsync(bool isEnabled, string? apiKey) =>
        AddProviderWithStoredKeyAsync(apiKey is null ? null : _protector.Protect(apiKey), requiresApiKey: true, isEnabled: isEnabled);

    private async Task AddProviderWithStoredKeyAsync(
        string? storedKey, bool requiresApiKey, bool isEnabled = true, string? baseUrl = DefaultBaseUrl, string providerId = TestProviderId)
    {
        _context.LlmProviderSettings.Add(new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = "Test", BaseUrl = baseUrl,
            ProtectedApiKey = storedKey, RequiresApiKey = requiresApiKey, IsEnabled = isEnabled,
        });
        await _context.SaveChangesAsync();
    }

    private async Task AddDefaultModelAsync(bool isEnabled = true, string providerId = TestProviderId)
    {
        _context.LlmModelSettings.Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "test", ModelName = "Test model", ApiModelId = ApiModelId,
            ProviderId = providerId, IsEnabled = isEnabled, IsDefault = true,
        });
        await _context.SaveChangesAsync();
    }
}
