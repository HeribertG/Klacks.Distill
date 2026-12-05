// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes the paired chat and keeps the bot token. The channel is not configured then, the retry time is cleared and a pairing in
/// progress is dropped. The recipient still stored is warned first (see <see cref="IRecipientChangeWarning"/>).
/// </summary>
/// <param name="settings">Removes the paired chat</param>
/// <param name="events">Clears the retry time</param>
/// <param name="pairings">Holds the pairing in progress</param>
/// <param name="warning">Warns the recipient before it is removed</param>
public sealed class RemoveBotRecipientCommandHandler(
    IOwnerNotificationSettingsRepository settings,
    IOwnerNotificationEventRepository events,
    IPendingBotPairingStore pairings,
    IRecipientChangeWarning warning)
    : IRequestHandler<RemoveBotRecipientCommand, Unit>
{
    public async Task<Unit> Handle(RemoveBotRecipientCommand request, CancellationToken cancellationToken)
    {
        await warning.WarnAsync(SignInEventKind.NotificationRecipientRemoved, request.Device, cancellationToken);
        await settings.RemovePairedChatAsync(cancellationToken);
        await events.SaveNextAttemptAsync(null, cancellationToken);
        pairings.Clear();
        return Unit.Value;
    }
}
