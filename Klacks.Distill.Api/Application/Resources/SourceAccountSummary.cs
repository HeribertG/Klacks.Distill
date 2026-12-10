// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// One source account for the UI, never with its secret.
/// </summary>
/// <param name="Host">Mail server; for Slack the workspace domain (display only); for Mastodon the instance host; for Discourse the forum host; for Misskey the server host; empty for Hacker News</param>
/// <param name="UserName">Login name; for Slack the Slack user name; for Mastodon the owner's account on the instance; for Hacker News
/// the case-sensitive user name</param>
/// <param name="Folder">Mail folder; empty for Slack, Mastodon, Hacker News, Discourse and Misskey</param>
/// <param name="Kind">Mail, Slack, Telegram, WhatsApp, Signal, Mastodon, HackerNews, Discourse or Misskey</param>
/// <param name="ProcessingMode">The effective mode (<see cref="Domain.Services.SourceProcessingRules.EffectiveMode"/>), not the stored one</param>
/// <param name="AiAllowed">Whether this kind may ever use AI</param>
/// <param name="NotifyPreviewEnabled">Whether notify-only notes of this account show a text preview (only meaningful in NotifyOnly)</param>
/// <param name="IncludeBotMessages">Whether messages that bots and apps address to the owner are read (only meaningful for a chat account)</param>
/// <param name="IconKey">The chosen icon, or null for the default of the kind (drawn by the UI); a stored key that is no longer allowed is null</param>
/// <param name="MailOpenLinkState">Whether the open links in Outlook are set up (Microsoft mailboxes; NotSetUp for every other account)</param>
/// <param name="MailOpenLinksDeclined">The owner's "do not ask again" for the open links in Outlook (Microsoft mailboxes; false for every other account)</param>
/// <param name="Port">The stored connection port (meaningful for a mail account; the dialog to change the connection starts from it)</param>
/// <param name="UseSsl">Whether the mail server connection is encrypted from the start</param>
/// <param name="StepBackWhenRead">Whether the notes of this account step back once the message was read in its source (read for mail, Telegram and Slack accounts)</param>
/// <param name="StepBackWhenAnswered">Whether the notes of this account step back once the owner answered the message in its source (mail, Telegram and Slack accounts)</param>
public sealed record SourceAccountSummary(
    Guid Id,
    string DisplayName,
    string Host,
    string UserName,
    string Folder,
    bool IsEnabled,
    DateTime? LastSyncUtc,
    string? LastError,
    SourceAuthKind AuthKind,
    bool NeedsSignIn,
    SourceKind Kind,
    SourceProcessingMode ProcessingMode,
    bool AiAllowed,
    bool NotifyPreviewEnabled,
    bool IncludeBotMessages,
    string? IconKey,
    MailOpenLinkState MailOpenLinkState = MailOpenLinkState.NotSetUp,
    bool StepBackWhenRead = true,
    bool MailOpenLinksDeclined = false,
    int Port = 0,
    bool UseSsl = false,
    bool StepBackWhenAnswered = true);
