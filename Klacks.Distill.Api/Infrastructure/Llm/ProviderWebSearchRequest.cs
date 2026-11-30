// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Mime;
using System.Text;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// The request of one web search, built for the provider's own search tool. It carries only <see cref="WebSearchLimits.Prompt"/> and the
/// model, never anything of the owner's data. DeepSeek: chat completions with the tool <c>deepseek_web_search</c>, thinking off, no
/// streaming. Anthropic: messages with the basic tool <c>web_search_20250305</c>, at most <see cref="WebSearchLimits.MaxUsesPerCall"/>
/// uses, called directly (no code execution), no domain filter and no location.
/// </summary>
internal static class ProviderWebSearchRequest
{
    private const string DeepSeekPath = "chat/completions";
    private const string AnthropicPath = "messages";
    private const string UserRole = "user";
    private const string DeepSeekToolType = "deepseek_web_search";
    private const string ThinkingDisabled = "disabled";
    private const string AnthropicToolType = "web_search_20250305";
    private const string AnthropicToolName = "web_search";
    private const string DirectCaller = "direct";

    /// <param name="adapter">Which provider's search tool is used</param>
    /// <param name="apiModelId">The model that searches</param>
    /// <param name="baseAddress">The stored endpoint of the provider, with a trailing slash</param>
    internal static HttpRequestMessage Create(WebSearchAdapter adapter, string apiModelId, Uri baseAddress)
    {
        var (path, body) = adapter == WebSearchAdapter.DeepSeek ? (DeepSeekPath, DeepSeekBody(apiModelId)) : (AnthropicPath, AnthropicBody(apiModelId));
        return new HttpRequestMessage(HttpMethod.Post, new Uri(baseAddress, path))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, MediaTypeNames.Application.Json),
        };
    }

    private static JsonObject DeepSeekBody(string apiModelId) => new()
    {
        ["model"] = apiModelId,
        ["messages"] = Messages(),
        ["tools"] = new JsonArray(new JsonObject { ["type"] = DeepSeekToolType }),
        ["thinking"] = new JsonObject { ["type"] = ThinkingDisabled },
        ["max_tokens"] = WebSearchLimits.MaxOutputTokens,
        ["stream"] = false,
    };

    private static JsonObject AnthropicBody(string apiModelId) => new()
    {
        ["model"] = apiModelId,
        ["max_tokens"] = WebSearchLimits.MaxOutputTokens,
        ["messages"] = Messages(),
        ["tools"] = new JsonArray(new JsonObject
        {
            ["type"] = AnthropicToolType,
            ["name"] = AnthropicToolName,
            ["max_uses"] = WebSearchLimits.MaxUsesPerCall,
            ["allowed_callers"] = new JsonArray(DirectCaller),
        }),
    };

    private static JsonArray Messages() => new(new JsonObject { ["role"] = UserRole, ["content"] = WebSearchLimits.Prompt });
}
