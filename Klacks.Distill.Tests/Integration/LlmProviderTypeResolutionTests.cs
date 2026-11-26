// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.DeepSeek;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Gemini;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Mistral;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.OpenAI;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class LlmProviderTypeResolutionTests
{
    private const string ApiKey = "test-key";
    private const string ApiModelId = "test-model";

    private DistillDbContext _context = null!;
    private DataProtectionSecretProtector _protector = null!;
    private ServiceProvider _services = null!;
    private LlmProviderFactory _factory = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddHttpClient(LlmProviderFactory.HttpClientName);
        _services = services.BuildServiceProvider();

        var repository = new LlmSettingsRepository(_context);
        await new LlmProviderPresetSeeder(repository).SeedAsync(CancellationToken.None);
        _factory = new LlmProviderFactory(
            _services,
            _services.GetRequiredService<IHttpClientFactory>(),
            repository,
            _protector,
            NullLogger<LlmProviderFactory>.Instance);
    }

    [TearDown]
    public async Task TearDown()
    {
        await _context.DisposeAsync();
        await _services.DisposeAsync();
    }

    [TestCase(LlmProviderIds.OpenAi, typeof(OpenAIProvider))]
    [TestCase(LlmProviderIds.Anthropic, typeof(AnthropicProvider))]
    [TestCase(LlmProviderIds.Google, typeof(GeminiProvider))]
    [TestCase(LlmProviderIds.Mistral, typeof(MistralProvider))]
    [TestCase(LlmProviderIds.DeepSeek, typeof(DeepSeekProvider))]
    [TestCase(LlmProviderIds.Ollama, typeof(GenericOpenAICompatibleProvider))]
    public async Task Every_seeded_provider_id_resolves_to_its_provider_type(string providerId, Type expectedType)
    {
        var provider = _context.LlmProviderSettings.Single(setting => setting.ProviderId == providerId);
        provider.IsEnabled = true;
        provider.ProtectedApiKey = provider.RequiresApiKey ? _protector.Protect(ApiKey) : null;
        _context.LlmModelSettings.Add(new LlmModelSetting
        {
            Id = Guid.NewGuid(), ModelId = "default", ModelName = "Default", ApiModelId = ApiModelId,
            ProviderId = providerId, IsEnabled = true, IsDefault = true,
        });
        await _context.SaveChangesAsync();

        var llm = await _factory.ResolveDefaultAsync(CancellationToken.None);

        llm.ShouldNotBeNull();
        llm.Provider.GetType().ShouldBe(expectedType);
        llm.Provider.ProviderId.ShouldBe(providerId);
    }
}
