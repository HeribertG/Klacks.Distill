// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The Discourse notification types addressed to the owner and what each says about him: a mention and a quote of his post are a
/// mention, a reply is a reply, a private message is a direct message. Every other type (a like, a badge, an invitation, a group
/// mention, an edit, a chat notification, an unknown number) is noise (fail closed). <see cref="FilterValue"/> is the exact value of
/// the <c>filter_by_types</c> query key that asks the forum for these four types only.
/// </summary>
public static class DiscourseNotificationTypes
{
    public const int Mentioned = 1;
    public const int Replied = 2;
    public const int Quoted = 3;
    public const int PrivateMessage = 6;
    public const string FilterValue = "mentioned,replied,quoted,private_message";

    public static NetworkNotificationKind? KindOf(int type) => type switch
    {
        Mentioned or Quoted => NetworkNotificationKind.Mention,
        Replied => NetworkNotificationKind.Reply,
        PrivateMessage => NetworkNotificationKind.DirectMessage,
        _ => null,
    };
}
