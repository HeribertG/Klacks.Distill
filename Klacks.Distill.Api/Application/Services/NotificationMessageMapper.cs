// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Turns an addressed notification of a network source into the <see cref="SourceMessage"/> that the message processor takes. The
/// text is handed on as given (cleaning is the provider adapter's job): in <see cref="NotificationReadMode.Text"/> unchanged, in
/// <see cref="NotificationReadMode.Preview"/> as the preview, in <see cref="NotificationReadMode.None"/> not at all. A message
/// without text in a text or preview mode carries a content label. It has no context lines, no thread and UID 0.
/// </summary>
internal static class NotificationMessageMapper
{
    private const long ChatUid = 0;

    /// <summary>
    /// Builds the message of one notification.
    /// </summary>
    /// <param name="notification">The addressed notification with its plain text</param>
    /// <param name="platform">The platform the message carries</param>
    /// <param name="externalId">The external id the adapter built for it</param>
    /// <param name="subject">The conversation label the adapter built for it</param>
    /// <param name="readMode">How much of the text may be handed on</param>
    /// <param name="backlogBoundaryUtc">The account's backlog boundary; an earlier message counts as backlog</param>
    internal static SourceMessage ToMessage(
        AddressedNotification notification, MessagePlatform platform, string externalId, string subject,
        NotificationReadMode readMode, DateTime backlogBoundaryUtc) =>
        new(
            ChatUid,
            externalId,
            notification.SenderName,
            notification.SenderAddress,
            subject,
            notification.CreatedUtc,
            BodyFor(notification.Text, readMode),
            false,
            platform,
            ContextOf(notification.Kind),
            ContentLabel: LabelFor(notification, readMode),
            IsChatBacklog: notification.CreatedUtc < backlogBoundaryUtc,
            IsFromBot: notification.IsFromBot);

    internal static ChatContext ContextOf(NetworkNotificationKind kind) => kind switch
    {
        NetworkNotificationKind.Mention => ChatContext.Mention,
        NetworkNotificationKind.Reply => ChatContext.Reply,
        NetworkNotificationKind.DirectMessage => ChatContext.DirectMessage,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown notification kind."),
    };

    private static string BodyFor(string text, NotificationReadMode readMode) => readMode switch
    {
        NotificationReadMode.Text => text,
        NotificationReadMode.Preview => NotifyPreview.Build(text),
        _ => string.Empty,
    };

    private static string? LabelFor(AddressedNotification notification, NotificationReadMode readMode) =>
        readMode != NotificationReadMode.None && NotifyPreview.Build(notification.Text).Length == 0
            ? notification.ContentLabel ?? NotifyPreviewLabels.Other
            : null;
}
