// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Limits and the fixed prompt of the provider web search. The prompt is compiled in and carries nothing of the owner's data. A search
/// fee is money, not tokens, so the daily token budget counts a fixed token equivalent per possible search
/// (<see cref="AnthropicTokenEquivalent"/>; DeepSeek charges no fee: <see cref="DeepSeekTokenEquivalent"/>). Search results are input
/// tokens, estimated by <see cref="ResultTokenAllowance"/> per possible search. At most <see cref="MaxPerDay"/> searches a day.
/// DeepSeek offers its search tool only on <see cref="DeepSeekSearchModel"/> (any other model is refused with 400), so a DeepSeek
/// search always uses that model.
/// </summary>
public static class WebSearchLimits
{
    public const string Prompt =
        "List up to 10 public LLM inference API providers that offer an OpenAI-compatible HTTPS API or their own HTTPS API for developers. "
        + "Use web search to check which providers exist today. Answer with JSON only, no other text, exactly of this shape: "
        + "{\"candidates\":[{\"name\":\"<provider name, at most 60 characters>\",\"baseUrl\":\"<HTTPS base URL of the API, at most 200 characters>\","
        + "\"docsUrl\":\"<HTTPS documentation URL on the same website, or an empty string>\",\"requiresApiKey\":<true or false>}]}";

    public const int MaxPerDay = 3;
    public const int MaxUsesPerCall = 3;
    public const int ResultTokenAllowance = 8000;
    public const int MaxOutputTokens = 2000;
    public const int TimeoutSeconds = 60;
    public const int AnthropicTokenEquivalent = 20000;
    public const int DeepSeekTokenEquivalent = 0;
    public const string DeepSeekSearchModel = "deepseek-flash";
    public const int MaxCandidates = 10;
    public const int NameMaxLength = 60;
    public const int UrlMaxLength = 200;
}
