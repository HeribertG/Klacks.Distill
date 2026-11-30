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
    private const string ModelField = "model";
    private const string MessagesField = "messages";
    private const string ToolsField = "tools";
    private const string TypeField = "type";
    private const string ThinkingField = "thinking";
    private const string MaxTokensField = "max_tokens";
    private const string StreamField = "stream";
    private const string RoleField = "role";
    private const string ContentField = "content";
    private const string NameField = "name";
    private const string MaxUsesField = "max_uses";
    private const string AllowedCallersField = "allowed_callers";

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
        [ModelField] = apiModelId,
        [MessagesField] = Messages(),
        [ToolsField] = new JsonArray(new JsonObject { [TypeField] = DeepSeekToolType }),
        [ThinkingField] = new JsonObject { [TypeField] = ThinkingDisabled },
        [MaxTokensField] = WebSearchLimits.MaxOutputTokens,
        [StreamField] = false,
    };

    private static JsonObject AnthropicBody(string apiModelId) => new()
    {
        [ModelField] = apiModelId,
        [MaxTokensField] = WebSearchLimits.MaxOutputTokens,
        [MessagesField] = Messages(),
        [ToolsField] = new JsonArray(new JsonObject
        {
            [TypeField] = AnthropicToolType,
            [NameField] = AnthropicToolName,
            [MaxUsesField] = WebSearchLimits.MaxUsesPerCall,
            [AllowedCallersField] = new JsonArray(DirectCaller),
        }),
    };

    private static JsonArray Messages() => new(new JsonObject { [RoleField] = UserRole, [ContentField] = WebSearchLimits.Prompt });
}
