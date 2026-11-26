// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// Adds the provider presets that are missing, disabled and without key. Existing providers are never changed.
/// No models are seeded: model ids go stale, so the user adds the model he wants.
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
        (LlmProviderIds.Ollama, "Ollama (local)", "http://localhost:11434/v1/", DefaultApiVersion, false),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var existing = (await repository.ListProvidersAsync(cancellationToken))
            .Select(provider => provider.ProviderId)
            .ToHashSet(StringComparer.Ordinal);

        var missing = Presets
            .Where(preset => !existing.Contains(preset.ProviderId))
            .Select(preset => new LlmProviderSetting
            {
                Id = Guid.NewGuid(),
                ProviderId = preset.ProviderId,
                ProviderName = preset.ProviderName,
                BaseUrl = preset.BaseUrl,
                ApiVersion = preset.ApiVersion,
                RequiresApiKey = preset.RequiresApiKey,
                IsEnabled = false,
            })
            .ToList();

        if (missing.Count > 0)
        {
            await repository.AddProvidersAsync(missing, cancellationToken);
        }
    }
}
