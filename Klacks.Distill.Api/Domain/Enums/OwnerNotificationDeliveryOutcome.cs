// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// How one call to the owner's notification bot ended. <c>Delivered</c>: the call was accepted (for a read call: it succeeded).
/// <c>Ambiguous</c>: the request may have arrived, the answer did not (a time-out after the request was handed over). <c>NotSent</c>:
/// it certainly did not arrive and a later try may work (no connection, a server error, too many requests). <c>TokenRejected</c>:
/// the bot token is not accepted. <c>RecipientUnreachable</c>: the chat refuses the bot. <c>Refused</c>: Distill did not send, or
/// the answer is not one it accepts.
/// </summary>
public enum OwnerNotificationDeliveryOutcome
{
    Delivered,
    Ambiguous,
    NotSent,
    TokenRejected,
    RecipientUnreachable,
    Refused,
}
