// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Assistant.Skills;

/// <summary>
/// Reports today's token use, the daily budget (shared by the mail processing and the assistant), what is left and today's web
/// searches. Read-only: it reads the usage through <see cref="ILlmUsageReader"/> only.
/// </summary>
/// <param name="usage">Reads the stored usage of the day</param>
/// <param name="settings">The effective daily budget</param>
/// <param name="clock">Names today</param>
public sealed class GetTokenBudgetSkill(ILlmUsageReader usage, IDistillSettingsProvider settings, IDistillClock clock) : IAssistantSkill
{
    private const string Text =
        "Get today's token use and the daily token budget (shared by the mail processing and this assistant), what is left, whether the budget is used up, and today's web searches.";

    public string Name => AssistantSkillNames.GetTokenBudget;

    public string Description => Text;

    public IReadOnlyList<SkillParameter> Parameters => [];

    public bool IsReadOnly => true;

    public McpExposure McpExposure => McpExposure.Read;

    public async Task<SkillResult> ExecuteAsync(IReadOnlyDictionary<string, object?> parameters, CancellationToken cancellationToken)
    {
        var day = clock.Today;
        var used = await usage.GetTotalTokensAsync(day, cancellationToken);
        var searches = await usage.GetWebSearchCountAsync(day, cancellationToken);
        var budget = (await settings.GetAsync(cancellationToken)).DailyTokenBudget;
        return SkillResult.Ok(new AssistantTokenBudgetResult(
            day, used, budget, Math.Max(budget - used, 0), DailyTokenBudgetRule.IsUsedUp(used, 0, budget), searches));
    }
}
