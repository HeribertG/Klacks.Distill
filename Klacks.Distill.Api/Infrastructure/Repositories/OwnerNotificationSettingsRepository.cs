// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores the single owner-notification settings row. Every write creates the row first when it does not exist, so two first writes
/// that race both succeed. A new or removed bot, and a new or removed recipient, also clear the retry time. The dispatch columns
/// (last sent, next attempt) are written by <see cref="OwnerNotificationEventRepository"/> only.
/// </summary>
/// <param name="context">Database context of the current scope</param>
/// <param name="timeProvider">Names now for the update time</param>
public sealed class OwnerNotificationSettingsRepository(DistillDbContext context, TimeProvider timeProvider) : IOwnerNotificationSettingsRepository
{
    public async Task<OwnerNotificationSetting> GetAsync(CancellationToken cancellationToken) =>
        await context.OwnerNotificationSettings.AsNoTracking()
            .FirstOrDefaultAsync(setting => setting.Id == SingleRowIds.OwnerNotificationSetting, cancellationToken)
        ?? new OwnerNotificationSetting { Id = SingleRowIds.OwnerNotificationSetting };

    public async Task SaveOwnerChoicesAsync(bool telegramEnabled, string language, string? linkBaseUrl, CancellationToken cancellationToken)
    {
        var now = Now();
        await OwnerNotificationSettingRow.EnsureAsync(context, now, cancellationToken);
        await Row().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(setting => setting.TelegramEnabled, telegramEnabled)
                .SetProperty(setting => setting.Language, language)
                .SetProperty(setting => setting.LinkBaseUrl, linkBaseUrl)
                .SetProperty(setting => setting.UpdatedUtc, now),
            cancellationToken);
    }

    public async Task SaveBotAsync(string protectedBotToken, string botUserName, CancellationToken cancellationToken)
    {
        var now = Now();
        await OwnerNotificationSettingRow.EnsureAsync(context, now, cancellationToken);
        await Row().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(setting => setting.ProtectedBotToken, protectedBotToken)
                .SetProperty(setting => setting.BotUserName, botUserName)
                .SetProperty(setting => setting.ChatId, (long?)null)
                .SetProperty(setting => setting.PairedUtc, (DateTime?)null)
                .SetProperty(setting => setting.ChannelState, OwnerNotificationChannelState.NotConfigured)
                .SetProperty(setting => setting.NextAttemptUtc, (DateTime?)null)
                .SetProperty(setting => setting.UpdatedUtc, now),
            cancellationToken);
    }

    public async Task RemoveBotAsync(CancellationToken cancellationToken)
    {
        var now = Now();
        await OwnerNotificationSettingRow.EnsureAsync(context, now, cancellationToken);
        await Row().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(setting => setting.ProtectedBotToken, (string?)null)
                .SetProperty(setting => setting.BotUserName, (string?)null)
                .SetProperty(setting => setting.ChatId, (long?)null)
                .SetProperty(setting => setting.PairedUtc, (DateTime?)null)
                .SetProperty(setting => setting.ChannelState, OwnerNotificationChannelState.NotConfigured)
                .SetProperty(setting => setting.NextAttemptUtc, (DateTime?)null)
                .SetProperty(setting => setting.UpdatedUtc, now),
            cancellationToken);
    }

    public async Task SavePairedChatAsync(long chatId, DateTime pairedUtc, CancellationToken cancellationToken)
    {
        var now = Now();
        await OwnerNotificationSettingRow.EnsureAsync(context, now, cancellationToken);
        await Row().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(setting => setting.ChatId, (long?)chatId)
                .SetProperty(setting => setting.PairedUtc, (DateTime?)pairedUtc)
                .SetProperty(setting => setting.ChannelState, OwnerNotificationChannelState.Ready)
                .SetProperty(setting => setting.NextAttemptUtc, (DateTime?)null)
                .SetProperty(setting => setting.UpdatedUtc, now),
            cancellationToken);
    }

    public async Task RemovePairedChatAsync(CancellationToken cancellationToken)
    {
        var now = Now();
        await OwnerNotificationSettingRow.EnsureAsync(context, now, cancellationToken);
        await Row().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(setting => setting.ChatId, (long?)null)
                .SetProperty(setting => setting.PairedUtc, (DateTime?)null)
                .SetProperty(setting => setting.ChannelState, OwnerNotificationChannelState.NotConfigured)
                .SetProperty(setting => setting.NextAttemptUtc, (DateTime?)null)
                .SetProperty(setting => setting.UpdatedUtc, now),
            cancellationToken);
    }

    public async Task SaveChannelStateAsync(OwnerNotificationChannelState state, CancellationToken cancellationToken)
    {
        var now = Now();
        await OwnerNotificationSettingRow.EnsureAsync(context, now, cancellationToken);
        await Row().ExecuteUpdateAsync(
            setters => setters
                .SetProperty(setting => setting.ChannelState, state)
                .SetProperty(setting => setting.UpdatedUtc, now),
            cancellationToken);
    }

    private DateTime Now() => timeProvider.GetUtcNow().UtcDateTime;

    private IQueryable<OwnerNotificationSetting> Row() =>
        context.OwnerNotificationSettings.Where(setting => setting.Id == SingleRowIds.OwnerNotificationSetting);
}
