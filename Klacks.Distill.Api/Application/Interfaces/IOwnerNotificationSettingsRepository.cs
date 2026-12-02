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

    Task SaveChannelStateAsync(OwnerNotificationChannelState state, CancellationToken cancellationToken);
}
