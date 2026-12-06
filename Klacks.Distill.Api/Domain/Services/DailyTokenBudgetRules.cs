// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Who may change the daily token budget (security re-review 2026-12-06): a session restricted to the recovery way (opened with a
/// recovery code, or with a passkey still in its wait) may keep or lower it, never raise it, because a higher budget spends the owner's
/// money and a cancel of the recovery way does not take it back. 0 switches the AI off, so switching it on again counts as a raise.
/// </summary>
public static class DailyTokenBudgetRules
{
    /// <param name="recoveryRestricted">Whether the session of the request is restricted to the recovery way</param>
    /// <param name="current">The effective budget now</param>
    /// <param name="wanted">The budget asked for</param>
    public static bool MayChange(bool recoveryRestricted, int current, int wanted) => !recoveryRestricted || wanted <= current;
}
