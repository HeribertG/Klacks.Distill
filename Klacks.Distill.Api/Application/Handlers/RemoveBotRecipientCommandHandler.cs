// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes the paired chat and keeps the bot token. The channel is not configured then, the retry time is cleared and a pairing in
/// progress is dropped.
/// </summary>
/// <param name="settings">Removes the paired chat</param>
/// <param name="events">Clears the retry time</param>
/// <param name="pairings">Holds the pairing in progress</param>
public sealed class RemoveBotRecipientCommandHandler(
    IOwnerNotificationSettingsRepository settings, IOwnerNotificationEventRepository events, IPendingBotPairingStore pairings)
    : IRequestHandler<RemoveBotRecipientCommand, Unit>
{
    public async Task<Unit> Handle(RemoveBotRecipientCommand request, CancellationToken cancellationToken)
    {
        await settings.RemovePairedChatAsync(cancellationToken);
        await events.SaveNextAttemptAsync(null, cancellationToken);
        pairings.Clear();
        return Unit.Value;
    }
}
