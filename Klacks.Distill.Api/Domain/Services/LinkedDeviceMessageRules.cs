// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The rules Distill applies again to a line the helper already filtered (design D13, D17): never the owner's own message; a direct
/// chat only as <see cref="ChatContext.DirectMessage"/>, a group only as <see cref="ChatContext.Mention"/> or
/// <see cref="ChatContext.Reply"/>; keys of the keyed shape; an external id of the network's shape whose key part is the chat key
/// (WhatsApp) or the sender key (Signal); at most <see cref="PreviewMaxCodePoints"/> code points of preview; names and labels within
/// <see cref="FieldLimits.NameLength"/>. A disappearing, view-once or restricted message keeps neither text nor label
/// (<see cref="WithoutForbiddenPreview"/>) and carries its <see cref="NoteNotice"/>.
/// </summary>
public static class LinkedDeviceMessageRules
{
    public const int PreviewMaxCodePoints = 600;
    public const int FutureClampDays = 1;

    public static string? Check(HelperNetwork network, LinkedDeviceMessage message)
    {
        if (message.FromMe)
        {
            return HelperFaultCodes.FromMe;
        }

        var contextFits = message.ChatIsGroup
            ? message.Context is ChatContext.Mention or ChatContext.Reply
            : message.Context == ChatContext.DirectMessage;
        if (!contextFits)
        {
            return HelperFaultCodes.BadContext;
        }

        if (!LinkedDeviceMessageId.IsKey(message.ChatKey) || !LinkedDeviceMessageId.IsKey(message.SenderKey))
        {
            return HelperFaultCodes.BadKey;
        }

        var anchor = network == HelperNetwork.WhatsApp ? message.ChatKey : message.SenderKey;
        if (!LinkedDeviceMessageId.IsValid(network, message.ExternalId)
            || !string.Equals(LinkedDeviceMessageId.KeyPartOf(message.ExternalId), anchor, StringComparison.Ordinal))
        {
            return HelperFaultCodes.BadExternalId;
        }

        if (message.PreviewText is { } preview && preview.EnumerateRunes().Count() > PreviewMaxCodePoints)
        {
            return HelperFaultCodes.PreviewTooLong;
        }

        if (message.SenderName.Length > FieldLimits.NameLength || message.ChatLabel.Length > FieldLimits.NameLength)
        {
            return HelperFaultCodes.NameTooLong;
        }

        return null;
    }

    public static LinkedDeviceMessage WithoutForbiddenPreview(LinkedDeviceMessage message, out bool stripped)
    {
        stripped = false;
        if (NoticeOf(message) == NoteNotice.None)
        {
            return message;
        }

        stripped = message.PreviewText is not null || message.ContentLabel is not null;
        return message with { PreviewText = null, ContentLabel = null };
    }

    public static NoteNotice NoticeOf(LinkedDeviceMessage message) =>
        message.Disappearing || message.ViewOnce ? NoteNotice.DisappearingOrViewOnce
        : message.Restricted ? NoteNotice.PreviewRestrictedBySender
        : NoteNotice.None;

    public static DateTime ReceivedUtcOf(DateTime sentUtc, DateTime serverUtc) =>
        sentUtc > serverUtc.AddDays(FutureClampDays) ? serverUtc : sentUtc;
}
