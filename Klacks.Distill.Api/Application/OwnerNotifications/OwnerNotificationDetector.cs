// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// Reads the four urgent situations as they are right now: a note deadline today or tomorrow, an account that needs a new sign-in,
/// the daily token budget used up, and an account or the whole pass that fails to fetch. It returns ids, dates and counts in keys and
/// nothing else; the time since which a situation lasts is the ledger's business, not the detector's. A read that fails throws, so
/// the ledger never mistakes a failed read for "everything is fine". The AI budget 0 is no event (the owner switched the AI off
/// himself). Fetch failures of pass-read accounts count only while polling is on and only when the account was read within
/// <see cref="OwnerNotificationRules.FetchEvidenceMaxAgeMinutes"/> minutes (an old error after a sleeping laptop is no evidence);
/// linked devices, which a helper process feeds regardless, need neither. A stored credential failure counts as a lost sign-in.
/// </summary>
/// <param name="source">The database reads of notes and accounts</param>
/// <param name="clock">The installation's day and the current instant</param>
/// <param name="options">Whether polling is on</param>
/// <param name="usage">The tokens stored for a day</param>
/// <param name="settings">The effective daily token budget</param>
/// <param name="breaker">The tokens of the day whose usage could not be stored</param>
/// <param name="status">The last pass of this process</param>
public sealed class OwnerNotificationDetector(
    IOwnerNotificationConditionSource source,
    IDistillClock clock,
    IOptions<DistillOptions> options,
    ILlmUsageReader usage,
    IDistillSettingsProvider settings,
    UsageRecordingBreaker breaker,
    IPipelineStatusStore status)
{
    private static readonly TimeSpan FetchFailureDelay = TimeSpan.FromHours(OwnerNotificationRules.FetchFailureHours);
    private static readonly TimeSpan FetchEvidenceMaxAge = TimeSpan.FromMinutes(OwnerNotificationRules.FetchEvidenceMaxAgeMinutes);

    public async Task<IReadOnlyList<OwnerNotificationCondition>> DetectAsync(CancellationToken cancellationToken)
    {
        var conditions = new List<OwnerNotificationCondition>();
        conditions.AddRange(await DeadlinesAsync(cancellationToken));
        conditions.AddRange(await AccountsAsync(cancellationToken));
        if (await BudgetAsync(cancellationToken) is { } budget)
        {
            conditions.Add(budget);
        }

        if (FailedPass() is { } pass)
        {
            conditions.Add(pass);
        }

        return conditions;
    }

    private bool PollingEnabled() => options.Value.PollingEnabled;

    private async Task<IEnumerable<OwnerNotificationCondition>> DeadlinesAsync(CancellationToken cancellationToken)
    {
        var today = clock.Today;
        var notes = await source.ListOpenDeadlinesAsync(
            today, today.AddDays(OwnerNotificationRules.DeadlineLookaheadDays), clock.UtcNow, cancellationToken);
        return notes.Select(note => new OwnerNotificationCondition(
            OwnerNotificationKind.DeadlineSoon,
            Key(OwnerNotificationRules.KeyDeadline, note.NoteId.ToString(OwnerNotificationRules.KeyGuidFormat), DateKey(note.Deadline)),
            TimeSpan.Zero));
    }

    private async Task<IEnumerable<OwnerNotificationCondition>> AccountsAsync(CancellationToken cancellationToken)
    {
        var conditions = new List<OwnerNotificationCondition>();
        var polling = PollingEnabled();
        var nowUtc = clock.UtcNow;
        foreach (var account in await source.ListEnabledAccountStatesAsync(cancellationToken))
        {
            var subject = account.AccountId.ToString(OwnerNotificationRules.KeyGuidFormat);
            if (account.NeedsSignIn || IsSignInLost(account.LastError))
            {
                conditions.Add(new OwnerNotificationCondition(
                    OwnerNotificationKind.SignInLost, Key(OwnerNotificationRules.KeySignIn, subject), TimeSpan.Zero));
            }
            else if (IsFetchFailure(account.LastError) && IsCurrent(account.Kind, account.LastSyncUtc, polling, nowUtc))
            {
                conditions.Add(new OwnerNotificationCondition(
                    OwnerNotificationKind.FetchFailing, Key(OwnerNotificationRules.KeyFetch, subject), FetchFailureDelay));
            }
        }

        return conditions;
    }

    private async Task<OwnerNotificationCondition?> BudgetAsync(CancellationToken cancellationToken)
    {
        var budget = (await settings.GetAsync(cancellationToken)).DailyTokenBudget;
        if (budget <= 0)
        {
            return null;
        }

        var today = clock.Today;
        var stored = await usage.GetTotalTokensAsync(today, cancellationToken);
        return DailyTokenBudgetRule.IsUsedUp(stored, breaker.UnwrittenTokens(today), budget)
            ? new OwnerNotificationCondition(OwnerNotificationKind.BudgetUsedUp, Key(OwnerNotificationRules.KeyBudget, DateKey(today)), TimeSpan.Zero)
            : null;
    }

    private OwnerNotificationCondition? FailedPass() =>
        PollingEnabled() && status.Snapshot().LastPass?.Outcome == PipelinePassOutcome.Failed
            ? new OwnerNotificationCondition(
                OwnerNotificationKind.FetchFailing, Key(OwnerNotificationRules.KeyFetch, OwnerNotificationRules.PassSubject), FetchFailureDelay)
            : null;

    private static bool IsSignInLost(string? lastError) =>
        lastError == SourceAccountErrors.SignInRequired
        || (lastError is not null && OwnerNotificationRules.SignInLostErrorTypeNames.Contains(lastError));

    private static bool IsCurrent(SourceKind kind, DateTime? lastSyncUtc, bool polling, DateTime nowUtc) =>
        SourceAccountKinds.IsLinkedDeviceKind(kind)
        || (polling && lastSyncUtc is { } lastSync && nowUtc - lastSync <= FetchEvidenceMaxAge);

    private static bool IsFetchFailure(string? lastError) =>
        !string.IsNullOrEmpty(lastError) && !OwnerNotificationRules.FetchFailureIgnoredErrors.Contains(lastError);

    private static string DateKey(DateOnly date) => date.ToString(OwnerNotificationRules.KeyDateFormat, CultureInfo.InvariantCulture);

    private static string Key(params string[] parts) => string.Join(OwnerNotificationRules.KeySeparator, parts);
}
