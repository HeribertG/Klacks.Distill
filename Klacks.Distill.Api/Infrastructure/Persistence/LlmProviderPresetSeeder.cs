// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// Adds the provider presets, disabled and without key, only while no provider is stored at all (the first start), so a preset the
/// owner deleted does not come back at the next start. Existing providers are never changed. No models are seeded: model ids go stale,
/// so the user adds the model he wants or runs the model update. Qwen Cloud is seeded with its pay-as-you-go endpoint, never the
/// Token Plan endpoint: Qwen Cloud allows Token Plan keys only in interactive coding and agent tools, not in an app backend.
/// </summary>
/// <param name="repository">Reads and adds the stored providers</param>
public sealed class LlmProviderPresetSeeder(ILlmSettingsRepository repository)
{
    private const string DefaultApiVersion = "v1";
    private const string AnthropicApiVersion = "2023-06-01";

    private static readonly (string ProviderId, string ProviderName, string BaseUrl, string ApiVersion, bool RequiresApiKey)[] Presets =
    [
        (LlmProviderIds.OpenAi, "OpenAI", "https://api.openai.com/v1/", DefaultApiVersion, true),
        (LlmProviderIds.Anthropic, "Anthropic", "https://api.anthropic.com/v1/", AnthropicApiVersion, true),
        (LlmProviderIds.Google, "Google Gemini", "https://generativelanguage.googleapis.com/v1/", DefaultApiVersion, true),
        (LlmProviderIds.Mistral, "Mistral AI", "https://api.mistral.ai/v1/", DefaultApiVersion, true),
        (LlmProviderIds.DeepSeek, "DeepSeek", "https://api.deepseek.com/v1/", DefaultApiVersion, true),
        (LlmProviderIds.Qwen, "Qwen Cloud", KnownLlmProviderCatalog.QwenCloudEndpoint, DefaultApiVersion, true),
        (LlmProviderIds.Ollama, "Ollama (local)", "http://localhost:11434/v1/", DefaultApiVersion, false),
    ];

    /// <summary>The address a preset is seeded with; null when the id names no preset.</summary>
    /// <param name="providerId">The id of a provider</param>
    public static string? PresetBaseUrl(string providerId) =>
        Presets.Where(preset => string.Equals(preset.ProviderId, providerId, StringComparison.Ordinal))
            .Select(preset => preset.BaseUrl)
            .FirstOrDefault();

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if ((await repository.ListProvidersAsync(cancellationToken)).Count > 0)
        {
            return;
        }

        var presets = Presets
            .Select(preset => new LlmProviderSetting
            {
                Id = Guid.NewGuid(),
                ProviderId = preset.ProviderId,
                ProviderName = preset.ProviderName,
                BaseUrl = preset.BaseUrl,
                ApiVersion = preset.ApiVersion,
                RequiresApiKey = preset.RequiresApiKey,
                IsEnabled = false,
                Priority = LlmProviderRules.DefaultPriority,
            })
            .ToList();

        await repository.AddProvidersAsync(presets, cancellationToken);
    }
}
