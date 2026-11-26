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

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Builds the provider of the default model from the stored LLM settings, as Klacks does. Ollama and every other
/// provider id use the OpenAI-compatible client against the stored base URL.
/// </summary>
/// <param name="serviceProvider">Supplies logger and configuration for the provider constructor</param>
/// <param name="httpClientFactory">Supplies the HTTP client the provider talks through</param>
/// <param name="settings">Stored providers and models</param>
/// <param name="protector">Decrypts the stored API key</param>
public sealed class LlmProviderFactory(
    IServiceProvider serviceProvider,
    IHttpClientFactory httpClientFactory,
    ILlmSettingsRepository settings,
    ISecretProtector protector) : ILlmProviderFactory
{
    public const string HttpClientName = "llm";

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
        if (model is null || !model.IsEnabled)
        {
            return null;
        }

        var stored = await settings.FindProviderAsync(model.ProviderId, cancellationToken);
        if (stored is null || !LlmProviderReadiness.IsUsable(stored))
        {
            return null;
        }

        var providerType = ProviderTypes.GetValueOrDefault(stored.ProviderId, typeof(GenericOpenAICompatibleProvider));
        var provider = (ILLMProvider)ActivatorUtilities.CreateInstance(
            serviceProvider, providerType, httpClientFactory.CreateClient(HttpClientName));

        provider.Configure(new LLMProvider
        {
            ProviderId = stored.ProviderId,
            ProviderName = stored.ProviderName,
            ApiKey = stored.ProtectedApiKey is null ? null : protector.Unprotect(stored.ProtectedApiKey),
            BaseUrl = stored.BaseUrl,
            ApiVersion = stored.ApiVersion,
            IsEnabled = true,
            RequiresApiKey = stored.RequiresApiKey,
        });

        return new ConfiguredLlm(provider, model.ApiModelId);
    }
}
