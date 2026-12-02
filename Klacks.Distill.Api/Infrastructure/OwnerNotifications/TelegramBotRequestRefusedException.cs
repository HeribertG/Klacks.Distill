// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// Thrown by <see cref="TelegramBotRequestGuardHandler"/> before anything is sent, when a request is not one of the three allowed
/// calls of the owner's notification bot. The message is fixed text and never names the address, because the address holds the token.
/// </summary>
public sealed class TelegramBotRequestRefusedException() : InvalidOperationException(RefusedMessage)
{
    private const string RefusedMessage = "The request is not one of the allowed notification bot calls.";
}
