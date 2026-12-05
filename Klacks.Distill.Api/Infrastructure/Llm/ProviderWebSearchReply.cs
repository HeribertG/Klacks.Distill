// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Llm;

/// <summary>
/// Reads the answer of one web search. Only the final text and the usage are taken; citations, search results and every other field are
/// ignored. DeepSeek: <c>choices[0].message.content</c> and <c>usage.prompt_tokens</c> / <c>completion_tokens</c>. Anthropic: the text
/// blocks that follow the last block of another kind (the answer after the search, which citations may split into several blocks), and
/// <c>usage.input_tokens</c> plus both cache counts as input, <c>usage.output_tokens</c> as output. A usage count the answer does not
/// carry is null. Whether a search ran is read from <c>usage.server_tool_use</c>: <c>tool_search</c> (DeepSeek) or
/// <c>web_search_requests</c> (Anthropic) above 0; seen in a real DeepSeek answer on 2026-12-05. An answer that cannot be read as such gives null.
/// </summary>
internal static class ProviderWebSearchReply
{
    private const string ChoicesProperty = "choices";
    private const string MessageProperty = "message";
    private const string ContentProperty = "content";
    private const string UsageProperty = "usage";
    private const string PromptTokensProperty = "prompt_tokens";
    private const string CompletionTokensProperty = "completion_tokens";
    private const string InputTokensProperty = "input_tokens";
    private const string OutputTokensProperty = "output_tokens";
    private const string CacheCreationProperty = "cache_creation_input_tokens";
    private const string CacheReadProperty = "cache_read_input_tokens";
    private const string TypeProperty = "type";
    private const string TextProperty = "text";
    private const string TextBlockType = "text";
    private const string ServerToolUseProperty = "server_tool_use";
    private const string DeepSeekSearchCountProperty = "tool_search";
    private const string AnthropicSearchCountProperty = "web_search_requests";

    internal static WebSearchAnswer? Read(WebSearchAdapter adapter, byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind != JsonValueKind.Object
                ? null
                : adapter == WebSearchAdapter.DeepSeek ? ReadDeepSeek(document.RootElement) : ReadAnthropic(document.RootElement);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static WebSearchAnswer? ReadDeepSeek(JsonElement root)
    {
        if (!root.TryGetProperty(ChoicesProperty, out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0
            || choices[0].ValueKind != JsonValueKind.Object
            || !choices[0].TryGetProperty(MessageProperty, out var message)
            || message.ValueKind != JsonValueKind.Object
            || !message.TryGetProperty(ContentProperty, out var content)
            || content.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var usage = UsageOf(root);
        return new WebSearchAnswer(
            WebSearchCallOutcome.Answered,
            content.GetString(),
            Count(usage, PromptTokensProperty),
            Count(usage, CompletionTokensProperty),
            SearchRan(usage, DeepSeekSearchCountProperty));
    }

    private static WebSearchAnswer? ReadAnthropic(JsonElement root)
    {
        if (!root.TryGetProperty(ContentProperty, out var blocks) || blocks.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var text = new StringBuilder();
        foreach (var block in blocks.EnumerateArray())
        {
            if (block.ValueKind == JsonValueKind.Object
                && block.TryGetProperty(TypeProperty, out var type)
                && type.ValueKind == JsonValueKind.String
                && type.GetString() == TextBlockType)
            {
                text.Append(block.TryGetProperty(TextProperty, out var part) && part.ValueKind == JsonValueKind.String ? part.GetString() : string.Empty);
            }
            else
            {
                text.Clear();
            }
        }

        var usage = UsageOf(root);
        var input = Count(usage, InputTokensProperty) is { } plain
            ? TokenCount.Sum(plain, Count(usage, CacheCreationProperty) ?? 0, Count(usage, CacheReadProperty) ?? 0)
            : (int?)null;
        return new WebSearchAnswer(
            WebSearchCallOutcome.Answered, text.ToString(), input, Count(usage, OutputTokensProperty), SearchRan(usage, AnthropicSearchCountProperty));
    }

    private static bool SearchRan(JsonElement? usage, string countProperty) =>
        usage is { } element
        && element.TryGetProperty(ServerToolUseProperty, out var tools)
        && tools.ValueKind == JsonValueKind.Object
        && Count(tools, countProperty) is > 0;

    private static JsonElement? UsageOf(JsonElement root) =>
        root.TryGetProperty(UsageProperty, out var usage) && usage.ValueKind == JsonValueKind.Object ? usage : null;

    private static int? Count(JsonElement? usage, string property) =>
        usage is { } element && element.TryGetProperty(property, out var value) && value.TryGetInt32(out var count) ? count : null;
}
