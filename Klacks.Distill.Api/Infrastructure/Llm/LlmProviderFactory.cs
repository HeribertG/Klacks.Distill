// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Anthropic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.DeepSeek;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Gemini;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Generic;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.Mistral;
using Klacks.Distill.Api.Infrastructure.Services.Assistant.Providers.OpenAI;
using System.Security.Cryptography;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Builds the provider of the default model from the stored LLM settings, as Klacks does. Ollama and every other
/// provider id use the OpenAI-compatible client against the stored base URL.
/// </summary>
/// <param name="serviceProvider">Supplies logger and configuration for the provider constructor</param>
/// <param name="httpClientFactory">Supplies the HTTP client the provider talks through</param>
/// <param name="settings">Stored providers and models</param>
/// <param name="protector">Decrypts the stored API key</param>
/// <param name="logger">Receives the error when a stored key cannot be decrypted</param>
public sealed class LlmProviderFactory(
    IServiceProvider serviceProvider,
    IHttpClientFactory httpClientFactory,
    ILlmSettingsRepository settings,
    ISecretProtector protector,
    ILogger<LlmProviderFactory> logger) : ILlmProviderFactory
{
    public const string HttpClientName = "llm";
    public const int HttpTimeoutMinutes = 5;

    private static readonly Dictionary<string, Type> ProviderTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [LlmProviderIds.OpenAi] = typeof(OpenAIProvider),
        [LlmProviderIds.Anthropic] = typeof(AnthropicProvider),
        [LlmProviderIds.Google] = typeof(GeminiProvider),
        [LlmProviderIds.Mistral] = typeof(MistralProvider),
        [LlmProviderIds.DeepSeek] = typeof(DeepSeekProvider),
    };

    public async Task<ConfiguredLlm?> ResolveDefaultAsync(CancellationToken cancellationToken)
    {
        var model = await settings.FindDefaultModelAsync(cancellationToken);
        if (model is null)
        {
            return null;
        }

        var stored = await settings.FindProviderAsync(model.ProviderId, cancellationToken);
        if (stored is null || !LlmProviderReadiness.IsUsable(model, stored))
        {
            return null;
        }

        var provider = CreateProvider(stored, httpClientFactory.CreateClient(HttpClientName));
        return provider is null
            ? null
            : new ConfiguredLlm(provider, model.ApiModelId, provider is GenericOpenAICompatibleProvider ? stored.BaseUrl : null);
    }

    /// <summary>
    /// Builds the client of a stored provider on the given HTTP client and configures it with its decrypted key and endpoint; the HTTP
    /// client then carries the provider's base address and key headers. Returns null when the stored key cannot be decrypted.
    /// </summary>
    /// <param name="stored">The stored provider</param>
    /// <param name="httpClient">The HTTP client the provider talks through</param>
    public ILLMProvider? CreateProvider(LlmProviderSetting stored, HttpClient httpClient)
    {
        if (!TryUnprotectApiKey(stored, out var apiKey))
        {
            return null;
        }

        var providerType = ProviderTypes.GetValueOrDefault(stored.ProviderId, typeof(GenericOpenAICompatibleProvider));
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(serviceProvider, providerType, httpClient);
        provider.Configure(new LLMProvider
        {
            ProviderId = stored.ProviderId,
            ProviderName = stored.ProviderName,
            ApiKey = apiKey,
            BaseUrl = stored.BaseUrl,
            ApiVersion = stored.ApiVersion,
            IsEnabled = true,
            RequiresApiKey = stored.RequiresApiKey,
        });
        return provider;
    }

    private bool TryUnprotectApiKey(LlmProviderSetting stored, out string? apiKey)
    {
        apiKey = null;
        if (string.IsNullOrEmpty(stored.ProtectedApiKey))
        {
            return true;
        }

        try
        {
            apiKey = protector.Unprotect(stored.ProtectedApiKey);
            return true;
        }
        catch (CryptographicException exception)
        {
            logger.LogError(
                "The stored API key of provider {ProviderId} cannot be decrypted ({ExceptionType}); enter the key again",
                stored.ProviderId, exception.GetType().Name);
            return false;
        }
    }
}
