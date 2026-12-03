// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Infrastructure.OwnerNotifications;

/// <summary>
/// The one table that turns an HTTP status of the bot service into an outcome. A 200 is accepted (its answer still has to say it
/// worked); on the send call any other 2xx is ambiguous (something answered as if it had accepted the message). 401 and 404 (the
/// service's answer for an unknown token) mean the token is rejected. 403 and 400 on the send call mean the chat refuses the bot; on
/// a read call they are refused. On the send call 502 and 504 are ambiguous (a gateway in front of the service may have passed the
/// message on before it failed); 429, 500, 503 and every other 5xx, and on a read call every 5xx, are a failure that a later try may
/// fix. Everything else, a redirect included, is refused.
/// </summary>
internal static class TelegramBotOutcomeMapper
{
    /// <param name="status">The HTTP status of the answer</param>
    /// <param name="isSend">True for the send call, false for a read call</param>
    internal static OwnerNotificationDeliveryOutcome Map(HttpStatusCode status, bool isSend) => status switch
    {
        HttpStatusCode.OK => OwnerNotificationDeliveryOutcome.Delivered,
        >= HttpStatusCode.Created and < HttpStatusCode.MultipleChoices when isSend => OwnerNotificationDeliveryOutcome.Ambiguous,
        HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout when isSend => OwnerNotificationDeliveryOutcome.Ambiguous,
        HttpStatusCode.Unauthorized or HttpStatusCode.NotFound => OwnerNotificationDeliveryOutcome.TokenRejected,
        HttpStatusCode.Forbidden or HttpStatusCode.BadRequest when isSend => OwnerNotificationDeliveryOutcome.RecipientUnreachable,
        HttpStatusCode.TooManyRequests => OwnerNotificationDeliveryOutcome.NotSent,
        >= HttpStatusCode.InternalServerError => OwnerNotificationDeliveryOutcome.NotSent,
        _ => OwnerNotificationDeliveryOutcome.Refused,
    };
}
