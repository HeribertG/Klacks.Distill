// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// A source Distill reads: a mailbox, a Slack account or a Telegram account. <see cref="ProtectedSecret"/> holds the encrypted password
/// of a <see cref="SourceAuthKind.Password"/> account, the encrypted refresh token of a <see cref="SourceAuthKind.MicrosoftOAuth"/>
/// account, or the encrypted user token of a <see cref="SourceAuthKind.SlackUserToken"/> account. <see cref="NeedsSignIn"/> is set when
/// the provider rejected the stored secret; the account is then not read until it is renewed. For Slack, <see cref="Host"/> is the
/// workspace domain for display only (never connected to), <see cref="UserName"/> the Slack user name, and the two external ids are
/// Slack's team id and the owner's own user id. For Telegram, <see cref="ProtectedSecret"/> holds the encrypted
/// <c>TelegramStoredSecret</c> (the api_hash and the session), <see cref="TelegramApiId"/> the user's own api_id (not secret),
/// <see cref="UserName"/> the first name with the last two digits of the phone number, and <see cref="ExternalUserId"/> the Telegram
/// user id; a Telegram account is created as <see cref="SourceProcessingMode.NotifyOnly"/> and the user may switch it to Distill (his own decision per account), and only then does its reader hand out text. The protected secret is at most
/// <see cref="FieldLimits.MaxProtectedSecretLength"/> characters (checked by the code that writes it). <see cref="ProcessingMode"/> is the stored choice; readers use
/// <see cref="Services.SourceProcessingRules.EffectiveMode"/>. <see cref="NotifyPreviewEnabled"/> decides, for a notify-only account,
/// whether its notes show a text preview (design Amendment A); it has no effect in <see cref="SourceProcessingMode.Distill"/>.
/// <see cref="IncludeBotMessages"/> decides, for a chat account, whether messages that bots and apps address to the owner are read
/// like messages from people (default true); a mail account ignores it. <see cref="IconKey"/> is the icon the owner chose (one of
/// <see cref="AccountIconKeys.All"/>), or null for the default of the kind, which the UI draws.
/// A chat account's backlog (the messages from before it was connected): <see cref="ChatBacklogBoundaryUtc"/> is its creation time
/// less a clock margin, written at its first pass attempt, set once and never moved (null: never attempted; always null for mail);
/// <see cref="ChatBacklogTaken"/> counts the stored references of messages from before that boundary; <see cref="ChatBacklogClosedUtc"/>
/// is set when every step of the reader has walked the backlog window once or seven days have passed since the boundary. The backlog
/// is closed when that time is set, those seven days have passed or the count has reached its budget.
/// A mailbox's poison-mail counter: <see cref="FailingMailExternalId"/> is the external id (UID validity and UID) of the mail whose
/// processing failed in the last pass, <see cref="FailingMailPasses"/> how many passes in a row failed on that same mail (0 and null when
/// none; always so for a chat account). <see cref="StepBackWhenRead"/> lets notes read in the source step back (default on; read by the note-state rule, written from Stage B on).
/// <see cref="StepBackWhenAnswered"/> lets notes whose mail the owner answered in the source step back (default on, owner decision of
/// 2026-12-10: answering counts as done). Both switches act on mail accounts and, since feature F37, on Telegram and Slack accounts
/// (their passes ask the source for read and answered too, <c>ChatReadStateKinds</c>); every other account has no read facts, so
/// they change nothing there.
/// <see cref="MailOpenLinkState"/> says, for a Microsoft mailbox, whether the open link in Outlook is set up (stage 1h); it never
/// stops the mailbox from being read and is ignored for every other account. <see cref="MailOpenLinksDeclined"/> is the owner's
/// "do not ask again" for that setup: while the open links are not enabled, the notes of the mailbox open Outlook on the web at the
/// inbox instead of offering the setup; it is cleared when the open links are set up.
/// For WhatsApp and Signal (<see cref="SourceAuthKind.LinkedDevice"/>), <see cref="ProtectedSecret"/> holds the encrypted
/// <c>LinkedDeviceStoredSecret</c> (store key and link id), <see cref="UserName"/> the own name with the last two digits of the number,
/// <see cref="ExternalUserId"/> the keyed id of the own account (26 characters); such an account is always NotifyOnly, has no host,
/// port, folder, cursors or backlog.
/// For Mastodon (<see cref="SourceAuthKind.MastodonToken"/>), <see cref="ProtectedSecret"/> holds the encrypted access token the owner
/// created in his own instance, <see cref="Host"/> the validated instance host (connected to, over TLS on port 443),
/// <see cref="UserName"/> the owner's <c>user@host</c>, and <see cref="ExternalUserId"/> the owner's numeric account id on that
/// instance; such an account may be Distill or NotifyOnly.
/// For Hacker News (<see cref="SourceAuthKind.PublicProfile"/>), there is no secret: <see cref="ProtectedSecret"/>, <see cref="Host"/>
/// and <see cref="Folder"/> are empty, <see cref="UserName"/> and <see cref="ExternalUserId"/> both hold the case-sensitive user name
/// (unique per installation); such an account never needs a sign-in and may be Distill or NotifyOnly.
/// For Discourse (<see cref="SourceAuthKind.DiscourseUserApiKey"/>), <see cref="ProtectedSecret"/> holds the encrypted user API key
/// (scope read) the forum issued through its device authorisation, <see cref="Host"/> the validated forum host (connected to, over
/// TLS on port 443), <see cref="UserName"/> the owner's user name on the forum, <see cref="ExternalUserId"/> his numeric user id there
/// and <see cref="ExternalTeamId"/> the client id of this Distill account (32 lowercase hex characters, reused when the key is
/// renewed); such an account may be Distill or NotifyOnly.
/// For Misskey (<see cref="SourceAuthKind.MisskeyToken"/>), <see cref="ProtectedSecret"/> holds the encrypted access token that the
/// server's MiAuth consent page issued with exactly the permissions <c>read:notifications</c> and <c>read:chat</c>,
/// <see cref="Host"/> the validated server host (connected to, over TLS on port 443), <see cref="UserName"/> the owner's user name on
/// the server and <see cref="ExternalUserId"/> his user id there; <see cref="ExternalTeamId"/> is empty. Such an account may be
/// Distill or NotifyOnly.
/// </summary>
public class SourceAccount
{
    public Guid Id { get; set; }

    public SourceKind Kind { get; set; }

    public SourceAuthKind AuthKind { get; set; }

    [MaxLength(FieldLimits.NameLength)]
    public string DisplayName { get; set; } = string.Empty;

    [MaxLength(FieldLimits.HostLength)]
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; }

    public bool UseSsl { get; set; }

    [MaxLength(FieldLimits.NameLength)]
    public string UserName { get; set; } = string.Empty;

    public string ProtectedSecret { get; set; } = string.Empty;

    [MaxLength(FieldLimits.NameLength)]
    public string Folder { get; set; } = string.Empty;

    public long? UidValidity { get; set; }

    public long? LastSeenUid { get; set; }

    public bool IsEnabled { get; set; }

    public bool NeedsSignIn { get; set; }

    [MaxLength(FieldLimits.ErrorLength)]
    public string? LastError { get; set; }

    public DateTime? LastSyncUtc { get; set; }

    public DateTime CreatedUtc { get; set; }

    public SourceProcessingMode ProcessingMode { get; set; }

    public bool NotifyPreviewEnabled { get; set; } = true;

    public bool IncludeBotMessages { get; set; } = true;

    public bool StepBackWhenRead { get; set; } = true;

    public bool StepBackWhenAnswered { get; set; } = true;

    public int? TelegramApiId { get; set; }

    [MaxLength(FieldLimits.ChatIdLength)]
    public string? ExternalTeamId { get; set; }

    [MaxLength(FieldLimits.ChatIdLength)]
    public string? ExternalUserId { get; set; }

    [MaxLength(FieldLimits.UrlLength)]
    public string? SlackWorkspaceUrl { get; set; }

    [MaxLength(FieldLimits.IconKeyLength)]
    public string? IconKey { get; set; }

    public DateTime? ChatBacklogBoundaryUtc { get; set; }

    public int ChatBacklogTaken { get; set; }

    public DateTime? ChatBacklogClosedUtc { get; set; }

    [MaxLength(FieldLimits.ExternalIdLength)]
    public string? FailingMailExternalId { get; set; }

    public int FailingMailPasses { get; set; }

    public MailOpenLinkState MailOpenLinkState { get; set; }

    public bool MailOpenLinksDeclined { get; set; }
}