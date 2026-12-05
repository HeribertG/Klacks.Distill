// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The event ledger and the settings row in memory, with the dispatch semantics of the database repositories: the reservation
/// claims the due, unreported rows of the kinds that follow the schedule while the cap allows it, the revert puts the previous
/// last-sent time back only while the reservation's time still stands, and the channel state is saved only for the token and chat the
/// delivery used. Every write refuses a cancelled token, so a test proves that a write after the reservation does not depend on the
/// tick's token. The settings are handed out as copies. The security alerts are claimed (reported and resolved) and released with the
/// conditions of the database repository.
/// </summary>
internal sealed class InMemoryOwnerNotificationDispatchStore
    : IOwnerNotificationEventRepository, IOwnerNotificationSettingsRepository, ISecurityAlertRepository
{
    public InMemoryOwnerNotificationDispatchStore(string protectedToken, long chatId)
    {
        Setting = new OwnerNotificationSetting
        {
            Id = 1,
            TelegramEnabled = true,
            ProtectedBotToken = protectedToken,
            ChatId = chatId,
            ChannelState = OwnerNotificationChannelState.Ready,
        };
    }

    public OwnerNotificationSetting Setting { get; }

    public List<OwnerNotificationEvent> Rows { get; } = [];

    public int ReserveCalls { get; private set; }

    public int RevertCalls { get; private set; }

    public List<OwnerNotificationChannelState> ChannelStateWrites { get; } = [];

    public Task<OwnerNotificationSetting> GetAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new OwnerNotificationSetting
        {
            Id = Setting.Id,
            TelegramEnabled = Setting.TelegramEnabled,
            ProtectedBotToken = Setting.ProtectedBotToken,
            BotUserName = Setting.BotUserName,
            ChatId = Setting.ChatId,
            PairedUtc = Setting.PairedUtc,
            Language = Setting.Language,
            LinkBaseUrl = Setting.LinkBaseUrl,
            ChannelState = Setting.ChannelState,
            LastSentUtc = Setting.LastSentUtc,
            NextAttemptUtc = Setting.NextAttemptUtc,
        });

    public Task<IReadOnlyList<OwnerNotificationEvent>> ListOpenAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OwnerNotificationEvent>>(Rows.Where(row => row.ResolvedUtc is null).ToList());

    public Task AddAsync(IReadOnlyList<OwnerNotificationEvent> rows, CancellationToken cancellationToken)
    {
        Rows.AddRange(rows);
        return Task.CompletedTask;
    }

    public Task ResolveAsync(IReadOnlyList<Guid> ids, DateTime resolvedUtc, CancellationToken cancellationToken)
    {
        foreach (var row in Rows.Where(row => ids.Contains(row.Id) && row.ResolvedUtc is null))
        {
            row.ResolvedUtc = resolvedUtc;
        }

        return Task.CompletedTask;
    }

    public Task<int> DeleteResolvedBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.RemoveAll(row => row.ResolvedUtc is not null && row.ResolvedUtc < cutoffUtc));

    public Task<OwnerNotificationReservation> ReserveDueAsync(DateTime nowUtc, int minHoursBetweenMessages, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReserveCalls++;
        var due = Rows
            .Where(row => row.ResolvedUtc is null && row.ReportedUtc is null && row.DueUtc <= nowUtc && OwnerNotificationKindRules.FollowsSchedule(row.Kind))
            .ToList();
        if (due.Count == 0 || !OwnerNotificationSchedule.CapAllows(nowUtc, Setting.LastSentUtc, minHoursBetweenMessages))
        {
            return Task.FromResult(OwnerNotificationReservation.Empty);
        }

        foreach (var row in due)
        {
            row.ReportedUtc = nowUtc;
        }

        var previous = Setting.LastSentUtc;
        Setting.LastSentUtc = nowUtc;
        return Task.FromResult(new OwnerNotificationReservation(due, previous, nowUtc));
    }

    public Task RevertReservationAsync(OwnerNotificationReservation reservation, DateTime? nextAttemptUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RevertCalls++;
        if (reservation.Rows.Count == 0)
        {
            return Task.CompletedTask;
        }

        var ids = reservation.Rows.Select(row => row.Id).ToList();
        foreach (var row in Rows.Where(row => ids.Contains(row.Id) && row.ResolvedUtc is null))
        {
            row.ReportedUtc = null;
        }

        if (Setting.LastSentUtc == reservation.ReservedUtc)
        {
            Setting.LastSentUtc = reservation.PreviousLastSentUtc;
        }

        Setting.NextAttemptUtc = nextAttemptUtc;
        return Task.CompletedTask;
    }

    public Task SaveNextAttemptAsync(DateTime? nextAttemptUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Setting.NextAttemptUtc = nextAttemptUtc;
        return Task.CompletedTask;
    }

    public Task<bool> SaveChannelStateAsync(
        OwnerNotificationChannelState state, string usedProtectedBotToken, long usedChatId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(Setting.ProtectedBotToken, usedProtectedBotToken, StringComparison.Ordinal) || Setting.ChatId != usedChatId)
        {
            return Task.FromResult(false);
        }

        Setting.ChannelState = state;
        ChannelStateWrites.Add(state);
        return Task.FromResult(true);
    }

    public Task<IReadOnlySet<string>> ListKeysSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(Rows
            .Where(row => row.Kind == OwnerNotificationKind.Security && row.ConditionSinceUtc >= sinceUtc)
            .Select(row => row.SubjectKey)
            .ToHashSet(StringComparer.Ordinal));

    public Task<int> CountReportedSinceAsync(string keyPrefix, DateTime sinceUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Rows.Where(row => row.Kind == OwnerNotificationKind.Security
                && row.ReportedUtc >= sinceUtc
                && row.SubjectKey.StartsWith(keyPrefix, StringComparison.Ordinal))
            .Select(row => row.ReportedUtc)
            .Distinct()
            .Count());

    public Task<int> ClaimAsync(IReadOnlyList<Guid> ids, DateTime nowUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var claimed = Rows
            .Where(row => ids.Contains(row.Id) && row.Kind == OwnerNotificationKind.Security && row.ReportedUtc is null && row.ResolvedUtc is null)
            .ToList();
        foreach (var row in claimed)
        {
            row.ReportedUtc = nowUtc;
            row.ResolvedUtc = nowUtc;
        }

        return Task.FromResult(claimed.Count);
    }

    public Task ReleaseAsync(IReadOnlyList<Guid> ids, DateTime dueUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var row in Rows.Where(row => ids.Contains(row.Id) && row.Kind == OwnerNotificationKind.Security && row.ReportedUtc is not null))
        {
            row.ReportedUtc = null;
            row.ResolvedUtc = null;
            row.DueUtc = dueUtc;
        }

        return Task.CompletedTask;
    }

    public Task SaveOwnerChoicesAsync(bool telegramEnabled, string language, string? linkBaseUrl, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task SaveLanguageAsync(string language, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task SaveBotAsync(string protectedBotToken, string botUserName, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task RemoveBotAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task SavePairedChatAsync(long chatId, DateTime pairedUtc, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task RemovePairedChatAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}
