// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One entry of the failed list: the header data as stored, the attempts, the stored external id (for a mail
/// <c>&lt;UIDVALIDITY&gt;:&lt;UID&gt;</c>, so the mail can be found on the server), why it failed and the stored service verdict
/// (null for an ordinary mail).
/// </summary>
public sealed record FailedMessageItem(
    Guid MessageRefId,
    Guid SourceAccountId,
    string SourceAccountName,
    MessagePlatform Platform,
    string SenderName,
    string SenderAddress,
    string Subject,
    DateTime ReceivedUtc,
    int Attempts,
    string ExternalId,
    MessageFailureReason FailureReason,
    ChatContext? ChatContext = null,
    string? ServiceKey = null,
    ServiceAuthenticity? ServiceAuthenticity = null);
