// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The Misskey notification types addressed to the owner and what each says about him: a mention and a quote of his note are a
/// mention, a reply is a reply, and any of the three whose note has the visibility <see cref="SpecifiedVisibility"/> (a direct note) is
/// a direct message. Every other type (a reaction, a renote, a follow, a poll end, an achievement, a chat room invitation, an unknown
/// word, null) is noise (fail closed). <see cref="Addressed"/> is the exact list sent as <c>includeTypes</c>.
/// </summary>
public static class MisskeyNotificationTypes
{
    public const string Mention = "mention";
    public const string Reply = "reply";
    public const string Quote = "quote";
    public const string SpecifiedVisibility = "specified";

    public static IReadOnlyList<string> Addressed { get; } = [Mention, Reply, Quote];

    public static NetworkNotificationKind? KindOf(string? type, string? visibility) => type switch
    {
        Mention or Reply or Quote when string.Equals(visibility, SpecifiedVisibility, StringComparison.Ordinal)
            => NetworkNotificationKind.DirectMessage,
        Reply => NetworkNotificationKind.Reply,
        Mention or Quote => NetworkNotificationKind.Mention,
        _ => null,
    };
}
