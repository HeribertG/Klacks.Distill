// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule on which pairs of source kind and sign-in kind exist: a mailbox with a password, a mailbox with a Microsoft sign-in,
/// Slack with a user token, and Telegram with a session. Every route that reads, tests or renews an account asks this rule first; any
/// other pair, and any value no enum member has, is routed nowhere (fail closed). <see cref="ValidPairs"/> is also the source of the
/// database check constraint, so adding a pair here is a pending model change that the next migration carries. A chat account
/// (<see cref="IsChat"/>) is read by the chat pass: Slack or Telegram. <see cref="PlatformOf"/> is the only platform a message of an
/// account may carry (mail, Slack or Telegram; none for any other pair).
/// </summary>
public static class SourceAccountKinds
{
    public static IReadOnlyList<(SourceKind Kind, SourceAuthKind AuthKind)> ValidPairs { get; } =
    [
        (SourceKind.Imap, SourceAuthKind.Password),
        (SourceKind.Imap, SourceAuthKind.MicrosoftOAuth),
        (SourceKind.Slack, SourceAuthKind.SlackUserToken),
        (SourceKind.Telegram, SourceAuthKind.TelegramSession),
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

    public static bool IsChat(SourceAccount account) => IsSlack(account) || IsTelegram(account);

    public static MessagePlatform? PlatformOf(SourceAccount account) =>
        IsMailbox(account) ? MessagePlatform.Mail
        : IsSlack(account) ? MessagePlatform.Slack
        : IsTelegram(account) ? MessagePlatform.Telegram
        : null;
}
