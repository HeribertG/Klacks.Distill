// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Looks once for the owner's pairing message. The bot's messages are read only while a pairing is open and not yet received or
/// expired, at most one read at a time (a second look while one runs is "busy" and asks nothing), and the next read starts past
/// every message seen. A read that fails leaves the pairing waiting. Once a chat has sent the code, nothing more is read. The answer
/// shows the time of the message and the last digits of the chat, nothing else.
/// </summary>
/// <param name="pairings">Keeps the pairing in progress</param>
/// <param name="settings">Reads the stored bot token</param>
/// <param name="reader">Reads the bot's messages</param>
/// <param name="secretProtector">Decrypts the stored token</param>
/// <param name="clock">Names now for the window</param>
public sealed class CheckBotPairingCommandHandler(
    IPendingBotPairingStore pairings,
    IOwnerNotificationSettingsRepository settings,
    IBotPairingReader reader,
    ISecretProtector secretProtector,
    IDistillClock clock) : IRequestHandler<CheckBotPairingCommand, CheckBotPairingResult>
{
    public async Task<CheckBotPairingResult> Handle(CheckBotPairingCommand request, CancellationToken cancellationToken)
    {
        var pairing = pairings.Find();
        if (pairing is null)
        {
            return Answer(BotPairingState.None);
        }

        if (pairing.Candidate is { } received)
        {
            return Answer(received);
        }

        if (clock.UtcNow >= pairing.ExpiresUtc)
        {
            return Answer(BotPairingState.Expired);
        }

        using var lease = pairings.TryBeginRead();
        if (lease is null)
        {
            return new CheckBotPairingResult(true, new BotPairingStatus(BotPairingState.Waiting, null, null));
        }

        var botToken = await ReadTokenAsync(cancellationToken);
        if (botToken is null)
        {
            return Answer(BotPairingState.Waiting);
        }

        var read = await reader.ReadStartUpdatesAsync(
            botToken,
            pairing.Offset,
            pairing.Code,
            pairing.StartedUtc.AddSeconds(-OwnerNotificationRules.PairingClockSkewSeconds),
            cancellationToken);
        if (read.Outcome != OwnerNotificationDeliveryOutcome.Delivered)
        {
            return Answer(BotPairingState.Waiting);
        }

        pairings.RecordRead(pairing, read.NextOffset, read.Candidate);
        return read.Candidate is { } candidate ? Answer(candidate) : Answer(BotPairingState.Waiting);
    }

    private static CheckBotPairingResult Answer(BotPairingState state) => new(false, new BotPairingStatus(state, null, null));

    private static CheckBotPairingResult Answer(BotPairingCandidate candidate) =>
        new(false, new BotPairingStatus(BotPairingState.Received, candidate.ReceivedUtc, ChatIdEnding.Of(candidate.ChatId)));

    private async Task<string?> ReadTokenAsync(CancellationToken cancellationToken)
    {
        var setting = await settings.GetAsync(cancellationToken);
        if (setting.ProtectedBotToken is null)
        {
            return null;
        }

        try
        {
            return secretProtector.Unprotect(setting.ProtectedBotToken);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
