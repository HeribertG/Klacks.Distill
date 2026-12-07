// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule on which pairs of source kind and sign-in kind exist: a mailbox with a password, a mailbox with a Microsoft sign-in,
/// Slack with a user token, Telegram with a session, Mastodon with an access token, Hacker News with a public profile (no credential),
/// Discourse with a read-only user API key, Misskey with a read-only access token, and WhatsApp or Signal as a linked device. Every route that reads, tests or renews
/// an account asks this rule first; any other pair, and any value no enum member has, is routed nowhere (fail closed).
/// <see cref="ValidPairs"/> is also the source of the database check constraint, so adding a pair here is a pending model change that
/// the next migration carries. <see cref="ChatKinds"/> (Slack, Telegram, WhatsApp, Signal, Mastodon, Hacker News, Discourse, Misskey) is the one list of chat kinds that the
/// retention floor and the purge decide by (<see cref="IsChatKind"/>, by kind alone): a chat message received at or before the floor is
/// never taken, and a chat reference is removed once its message is older than the floor. A chat account (<see cref="IsChat"/>) is read
/// by the chat pass: a valid pair whose kind is one of <see cref="ChatKinds"/> and that is not a linked device (Slack, Telegram, Mastodon, Hacker News, Discourse or Misskey). A
/// linked-device account (<see cref="IsLinkedDevice"/>: WhatsApp or Signal) is never read by a pass: a helper process delivers its
/// messages to the intake, which applies the same floor. <see cref="PlatformsOf"/> is the set of platforms a message of an account may
/// carry: exactly Slack for a Slack account, exactly Telegram for a Telegram account, exactly Mastodon for a Mastodon account, exactly Hacker News for a Hacker News account, exactly Discourse for a Discourse account, exactly Misskey for a Misskey account, exactly WhatsApp or exactly Signal for a linked
/// device, and for a mailbox Mail plus every platform recognised from a mail's sender (<see cref="MailSenderDomains"/>: the notification
/// mails of platforms without a read API, shown with that platform); none for any other pair. The mail sender recognition and this rule
/// read the same table, so a platform added to it is allowed for a mailbox at once and never for a chat account.
/// <see cref="NetworkOf"/> is the only network a linked-device account's helper may name. <see cref="HoldsNoSecret"/> is true only for
/// a valid Hacker News pair: such an account stores no secret at all and is read without any credential.
/// </summary>
public static class SourceAccountKinds
{
    public static IReadOnlyList<(string Domain, MessagePlatform Platform)> MailSenderDomains { get; } =
    [
        ("linkedin.com", MessagePlatform.LinkedIn),
        ("redditmail.com", MessagePlatform.Reddit),
        ("reddit.com", MessagePlatform.Reddit),
        (KnownServices.DiscordDomain, MessagePlatform.Discord),
        (KnownServices.DiscordAppDomain, MessagePlatform.Discord),
        (KnownServices.TikTokDomain, MessagePlatform.TikTok),
        (KnownServices.SnapchatDomain, MessagePlatform.Snapchat),
        (KnownServices.QuoraDomain, MessagePlatform.Quora),
        (KnownServices.PinterestDomain, MessagePlatform.Pinterest),
        (KnownServices.TumblrDomain, MessagePlatform.Tumblr),
        (KnownServices.TeamsDomain, MessagePlatform.Teams),
        (KnownServices.FacebookMailDomain, MessagePlatform.Facebook),
        (KnownServices.FacebookDomain, MessagePlatform.Facebook),
        (KnownServices.InstagramDomain, MessagePlatform.Instagram),
    ];

    private static readonly IReadOnlySet<MessagePlatform> MailboxPlatforms =
        MailSenderDomains.Select(entry => entry.Platform).Append(MessagePlatform.Mail).ToHashSet();

    private static readonly IReadOnlySet<MessagePlatform> SlackPlatforms = new HashSet<MessagePlatform> { MessagePlatform.Slack };

    private static readonly IReadOnlySet<MessagePlatform> TelegramPlatforms = new HashSet<MessagePlatform> { MessagePlatform.Telegram };

    private static readonly IReadOnlySet<MessagePlatform> MastodonPlatforms = new HashSet<MessagePlatform> { MessagePlatform.Mastodon };

    private static readonly IReadOnlySet<MessagePlatform> HackerNewsPlatforms = new HashSet<MessagePlatform> { MessagePlatform.HackerNews };

    private static readonly IReadOnlySet<MessagePlatform> DiscoursePlatforms = new HashSet<MessagePlatform> { MessagePlatform.Discourse };

    private static readonly IReadOnlySet<MessagePlatform> MisskeyPlatforms = new HashSet<MessagePlatform> { MessagePlatform.Misskey };

    private static readonly IReadOnlySet<MessagePlatform> WhatsAppPlatforms = new HashSet<MessagePlatform> { MessagePlatform.WhatsApp };

    private static readonly IReadOnlySet<MessagePlatform> SignalPlatforms = new HashSet<MessagePlatform> { MessagePlatform.Signal };

    public static IReadOnlyList<(SourceKind Kind, SourceAuthKind AuthKind)> ValidPairs { get; } =
    [
        (SourceKind.Imap, SourceAuthKind.Password),
        (SourceKind.Imap, SourceAuthKind.MicrosoftOAuth),
        (SourceKind.Slack, SourceAuthKind.SlackUserToken),
        (SourceKind.Telegram, SourceAuthKind.TelegramSession),
        (SourceKind.WhatsApp, SourceAuthKind.LinkedDevice),
        (SourceKind.Signal, SourceAuthKind.LinkedDevice),
        (SourceKind.Mastodon, SourceAuthKind.MastodonToken),
        (SourceKind.HackerNews, SourceAuthKind.PublicProfile),
        (SourceKind.Discourse, SourceAuthKind.DiscourseUserApiKey),
        (SourceKind.Misskey, SourceAuthKind.MisskeyToken),
    ];

    public static bool IsValidPair(SourceKind kind, SourceAuthKind authKind) => ValidPairs.Contains((kind, authKind));

    public static bool IsMailbox(SourceAccount account) =>
        account.Kind == SourceKind.Imap && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsPasswordMailbox(SourceAccount account) =>
        IsMailbox(account) && account.AuthKind == SourceAuthKind.Password;

    public static bool IsMicrosoftMailbox(SourceAccount account) =>
        IsMailbox(account) && account.AuthKind == SourceAuthKind.MicrosoftOAuth;

    public static bool IsSlack(SourceAccount account) =>
        account.Kind == SourceKind.Slack && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsTelegram(SourceAccount account) =>
        account.Kind == SourceKind.Telegram && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsMastodon(SourceAccount account) =>
        account.Kind == SourceKind.Mastodon && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsHackerNews(SourceAccount account) =>
        account.Kind == SourceKind.HackerNews && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsDiscourse(SourceAccount account) =>
        account.Kind == SourceKind.Discourse && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsMisskey(SourceAccount account) =>
        account.Kind == SourceKind.Misskey && IsValidPair(account.Kind, account.AuthKind);

    public static bool HoldsNoSecret(SourceAccount account) => IsHackerNews(account);

    public static bool IsWhatsApp(SourceAccount account) =>
        account.Kind == SourceKind.WhatsApp && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsSignal(SourceAccount account) =>
        account.Kind == SourceKind.Signal && IsValidPair(account.Kind, account.AuthKind);

    public static bool IsLinkedDevice(SourceAccount account) => IsWhatsApp(account) || IsSignal(account);

    public static bool IsLinkedDeviceKind(SourceKind kind) => kind is SourceKind.WhatsApp or SourceKind.Signal;

    public static IReadOnlyList<SourceKind> ChatKinds { get; } =
        [SourceKind.Slack, SourceKind.Telegram, SourceKind.WhatsApp, SourceKind.Signal, SourceKind.Mastodon, SourceKind.HackerNews, SourceKind.Discourse, SourceKind.Misskey];

    public static bool IsChatKind(SourceKind kind) => ChatKinds.Contains(kind);

    public static bool IsChat(SourceAccount account) =>
        IsChatKind(account.Kind) && IsValidPair(account.Kind, account.AuthKind) && !IsLinkedDevice(account);

    public static HelperNetwork? NetworkOf(SourceAccount account) =>
        IsWhatsApp(account) ? HelperNetwork.WhatsApp
        : IsSignal(account) ? HelperNetwork.Signal
        : null;

    public static IReadOnlySet<MessagePlatform>? PlatformsOf(SourceAccount account) =>
        IsMailbox(account) ? MailboxPlatforms
        : IsSlack(account) ? SlackPlatforms
        : IsTelegram(account) ? TelegramPlatforms
        : IsMastodon(account) ? MastodonPlatforms
        : IsHackerNews(account) ? HackerNewsPlatforms
        : IsDiscourse(account) ? DiscoursePlatforms
        : IsMisskey(account) ? MisskeyPlatforms
        : IsWhatsApp(account) ? WhatsAppPlatforms
        : IsSignal(account) ? SignalPlatforms
        : null;
}
