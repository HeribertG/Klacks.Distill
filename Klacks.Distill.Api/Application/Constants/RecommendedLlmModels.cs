// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The models the model update prefers, per provider id and in order of preference, when it picks a default model because none is set.
/// Only ids the codebase already relies on are listed (DeepSeek's <see cref="WebSearchLimits.DeepSeekSearchModel"/>, then its older chat
/// model); a listed id the provider no longer offers is simply never picked. Ids are compared without regard to case.
/// </summary>
public static class RecommendedLlmModels
{
    private const string DeepSeekLegacyChatModel = "deepseek-chat";

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ByProvider { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            [LlmProviderIds.DeepSeek] = [WebSearchLimits.DeepSeekSearchModel, DeepSeekLegacyChatModel],
        };
}
