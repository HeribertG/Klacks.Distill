// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface IOwnerNotificationSettingsRepository
{
    Task<OwnerNotificationSetting> GetAsync(CancellationToken cancellationToken);

    Task SaveOwnerChoicesAsync(bool telegramEnabled, string language, string? linkBaseUrl, CancellationToken cancellationToken);

    Task SaveBotAsync(string protectedBotToken, string botUserName, CancellationToken cancellationToken);

    Task RemoveBotAsync(CancellationToken cancellationToken);

    Task SavePairedChatAsync(long chatId, DateTime pairedUtc, CancellationToken cancellationToken);

    Task RemovePairedChatAsync(CancellationToken cancellationToken);

/// <summary>
    /// Saves the channel state only while the stored bot token is still <paramref name="usedProtectedBotToken"/>, the one the delivery
    /// that found the state was made with, so a token the owner replaced meanwhile keeps its fresh state. Returns whether it was saved.
    /// </summary>
    /// <param name="state">The state the delivery found</param>
    /// <param name="usedProtectedBotToken">The protected bot token the delivery used</param>
    Task<bool> SaveChannelStateAsync(
        OwnerNotificationChannelState state, string usedProtectedBotToken, CancellationToken cancellationToken);
}
