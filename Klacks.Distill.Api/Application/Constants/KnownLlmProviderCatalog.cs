// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Curated catalog of well-known LLM providers with verified endpoints (taken over from the reference implementation), the only source
/// of the provider discovery. Endpoints carry a trailing slash so "models" resolves below them. The ids that are also presets use
/// the preset's endpoint and version, because Distill picks the client by id: Google is called through its native API, Anthropic needs
/// its version header. Every other id is called through the OpenAI-compatible client. The Chinese providers are listed with their
/// international endpoint only; their keys are bound to the region where they were created. These four were added on 2026-12-05
/// from the providers' official docs (not from the reference implementation); each answered 401 to a keyless models request. Qwen
/// keys are issued by Qwen Cloud since 2026-12-09: its entry is the pay-as-you-go endpoint in Singapore (also 401 without a key). The
/// Token Plan endpoint is never listed: Qwen Cloud allows Token Plan keys only in interactive coding and agent tools, not in an app
/// backend. Qwen Cloud is also a preset since 2026-12-10, with the same pay-as-you-go endpoint. A stored provider keeps its own stored
/// address.
/// </summary>
public static class KnownLlmProviderCatalog
{
    private const string PresetApiVersion = "v1";
    private const string AnthropicApiVersion = "2023-06-01";

    /// <summary>The pay-as-you-go endpoint of Qwen Cloud (Singapore), shared with the preset of the same id.</summary>
    public const string QwenCloudEndpoint = "https://ap-southeast-1.maas.qwencloudapi.com/compatible-mode/v1/";

    public static IReadOnlyList<KnownLlmProviderEntry> Entries { get; } =
    [
        new(LlmProviderIds.OpenAi, "OpenAI", "https://api.openai.com/v1/", true, "https://platform.openai.com/docs/api-reference", PresetApiVersion),
        new(LlmProviderIds.Anthropic, "Anthropic", "https://api.anthropic.com/v1/", true, "https://docs.anthropic.com/en/api", AnthropicApiVersion),
        new(LlmProviderIds.Google, "Google Gemini", "https://generativelanguage.googleapis.com/v1/", true, "https://ai.google.dev/gemini-api/docs", PresetApiVersion),
        new(LlmProviderIds.Mistral, "Mistral AI", "https://api.mistral.ai/v1/", true, "https://docs.mistral.ai/api/", PresetApiVersion),
        new(LlmProviderIds.DeepSeek, "DeepSeek", "https://api.deepseek.com/v1/", true, "https://api-docs.deepseek.com/", PresetApiVersion),
        new("groq", "Groq", "https://api.groq.com/openai/v1/", true, "https://console.groq.com/docs/openai"),
        new("openrouter", "OpenRouter", "https://openrouter.ai/api/v1/", true, "https://openrouter.ai/docs"),
        new("together", "Together AI", "https://api.together.xyz/v1/", true, "https://docs.together.ai/docs/openai-api-compatibility"),
        new("fireworks", "Fireworks AI", "https://api.fireworks.ai/inference/v1/", true, "https://docs.fireworks.ai/"),
        new("xai", "xAI (Grok)", "https://api.x.ai/v1/", true, "https://docs.x.ai/"),
        new("cerebras", "Cerebras", "https://api.cerebras.ai/v1/", true, "https://inference-docs.cerebras.ai/"),
        new("perplexity", "Perplexity", "https://api.perplexity.ai/", true, "https://docs.perplexity.ai/"),
        new(LlmProviderIds.Qwen, "Qwen Cloud", QwenCloudEndpoint, true, "https://docs.qwencloud.com/developer-guides/getting-started/introduction"),
        new("moonshot", "Moonshot AI (Kimi)", "https://api.moonshot.ai/v1/", true, "https://platform.moonshot.ai/docs"),
        new("minimax", "MiniMax", "https://api.minimax.io/v1/", true, "https://platform.minimax.io/docs"),
        new("zai", "Z.ai (GLM)", "https://api.z.ai/api/paas/v4/", true, "https://docs.z.ai/"),
    ];
}
