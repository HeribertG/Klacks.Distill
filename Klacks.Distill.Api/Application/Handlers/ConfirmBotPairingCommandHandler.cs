// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the chat the server itself read from the bot as the owner's recipient, the one place that writes the paired chat. The
/// command carries no value: the chat is the candidate held in the open pairing, and only while the pairing is still within its
/// window. Storing it sets the channel ready, clears the retry time and ends the pairing.
/// </summary>
/// <param name="pairings">Holds the pairing and its candidate</param>
/// <param name="settings">Stores the paired chat</param>
/// <param name="events">Clears the retry time</param>
/// <param name="clock">Names now for the window and the pairing time</param>
public sealed class ConfirmBotPairingCommandHandler(
    IPendingBotPairingStore pairings,
    IOwnerNotificationSettingsRepository settings,
    IOwnerNotificationEventRepository events,
    IDistillClock clock) : IRequestHandler<ConfirmBotPairingCommand, ConfirmBotPairingResult>
{
    public async Task<ConfirmBotPairingResult> Handle(ConfirmBotPairingCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        if (pairings.Find() is not { Candidate: { } candidate } pairing || now >= pairing.ExpiresUtc)
        {
            return ConfirmBotPairingResult.NothingReceived;
        }

        await settings.SavePairedChatAsync(candidate.ChatId, now, cancellationToken);
        await events.SaveNextAttemptAsync(null, cancellationToken);
        pairings.Clear();
        return ConfirmBotPairingResult.Confirmed;
    }
}
