// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Whether a stored reference skips the bulk pre-check (design D14.3): it is Verified and its stored sender address is one of its
/// service's notification senders (case-insensitive). Such a mail carries list headers by design and would otherwise be filed as bulk;
/// the fixed rule wins over the AI pre-check. Read from the reference, never from a re-delivered message.
/// </summary>
public static class ServiceNotificationRule
{
    public static bool SkipsBulkCheck(MessageRef messageRef) =>
        messageRef.ServiceAuthenticity == ServiceAuthenticity.Verified
        && KnownServices.ByKey(messageRef.ServiceKey) is { } service
        && service.NotificationSenders.Contains(messageRef.SenderAddress, StringComparer.OrdinalIgnoreCase);
}
