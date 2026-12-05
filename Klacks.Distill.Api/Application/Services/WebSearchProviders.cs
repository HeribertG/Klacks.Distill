// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Which stored providers can search the web: only the preset ids of DeepSeek and Anthropic, where the provider's own search tool
/// is called on the endpoint Distill already uses. Every other provider has no adapter (OpenAI, Mistral and Perplexity need another
/// API; Gemini is left out on purpose: its terms demand that grounded results are shown with Google's search suggestions and forbid
/// storing them). DeepSeek searches with its one search model, whatever the default model is; Anthropic with the default model.
/// </summary>
internal static class WebSearchProviders
{
    internal static WebSearchAdapter? AdapterOf(string providerId)
    {
        if (string.Equals(providerId, LlmProviderIds.DeepSeek, StringComparison.OrdinalIgnoreCase))
        {
            return WebSearchAdapter.DeepSeek;
        }

        return string.Equals(providerId, LlmProviderIds.Anthropic, StringComparison.OrdinalIgnoreCase) ? WebSearchAdapter.Anthropic : null;
    }

    internal static string SearchModelOf(WebSearchAdapter adapter, string defaultApiModelId) =>
        adapter == WebSearchAdapter.DeepSeek ? WebSearchLimits.DeepSeekSearchModel : defaultApiModelId;
}
