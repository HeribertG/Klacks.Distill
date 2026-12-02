// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The one table that turns an HTTP status of the bot service into an outcome. A 200 is accepted (its answer still has to say it
/// worked). 401 and 404 (the service's answer for an unknown token) mean the token is rejected. 403 and 400 on the send call mean the
/// chat refuses the bot; on a read call they are refused. 429 and every 5xx are a failure that a later try may fix. Everything else,
/// a redirect included, is refused.
/// </summary>
internal static class TelegramBotOutcomeMapper
{
    /// <param name="status">The HTTP status of the answer</param>
    /// <param name="isSend">True for the send call, false for a read call</param>
    internal static OwnerNotificationDeliveryOutcome Map(HttpStatusCode status, bool isSend) => status switch
    {
        HttpStatusCode.OK => OwnerNotificationDeliveryOutcome.Delivered,
        HttpStatusCode.Unauthorized or HttpStatusCode.NotFound => OwnerNotificationDeliveryOutcome.TokenRejected,
        HttpStatusCode.Forbidden or HttpStatusCode.BadRequest when isSend => OwnerNotificationDeliveryOutcome.RecipientUnreachable,
        HttpStatusCode.TooManyRequests => OwnerNotificationDeliveryOutcome.NotSent,
        >= HttpStatusCode.InternalServerError => OwnerNotificationDeliveryOutcome.NotSent,
        _ => OwnerNotificationDeliveryOutcome.Refused,
    };
}
