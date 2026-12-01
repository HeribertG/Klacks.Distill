// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Resources;

/// <summary>
/// The result of get_token_budget: the day, the tokens used so far, the daily budget, what is left, whether the budget is used up and
/// how many web searches ran today. The budget is shared by the mail processing and the assistant.
/// </summary>
/// <param name="Day">The installation's day</param>
/// <param name="TokensUsedToday">Input and output tokens used so far today</param>
/// <param name="DailyTokenBudget">The effective daily budget; 0 allows no model call</param>
/// <param name="TokensLeft">What is left of the budget, never below zero</param>
/// <param name="BudgetUsedUp">True when no further model call is made today</param>
/// <param name="WebSearchesToday">Web searches made today</param>
public sealed record AssistantTokenBudgetResult(
    DateOnly Day, int TokensUsedToday, int DailyTokenBudget, int TokensLeft, bool BudgetUsedUp, int WebSearchesToday);
