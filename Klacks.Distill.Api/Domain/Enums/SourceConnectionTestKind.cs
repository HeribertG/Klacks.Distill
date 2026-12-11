// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// Outcome of a source connection test. Carries only the kind of failure, never a server reply. <see cref="SignInRequired"/> means
/// the stored secret must be renewed: a new Microsoft sign-in, or a new Slack or Mastodon token. <see cref="SignInNotConfigured"/> and
/// <see cref="SignInServiceUnreachable"/> concern Microsoft accounts only: the Microsoft sign-in is not configured, or Microsoft's
/// sign-in service could not be reached. <see cref="SignInAppRejected"/> concerns them too: Microsoft rejected the application id
/// when the stored sign-in was renewed (an own id under "Erweitert" is usually wrong); no new sign-in is asked for.
/// <see cref="SignInHalted"/> concerns mailboxes with a password: the provider rejected the password three times, and Distill
/// answers this without contacting the provider until the owner releases one more try. The two Slack kinds: the token lacks a scope of the manifest, or Slack rate-limited the check.
/// The two Mastodon kinds: the token lacks a scope Distill needs (<c>profile</c> or <c>read:notifications</c>), or the instance
/// rate-limited the check. <see cref="DiscourseRateLimited"/>: the forum rate-limited the check. The two Misskey kinds:
/// <see cref="MisskeyRateLimited"/>: the server rate-limited the check; <see cref="MisskeyChatUnavailable"/>: the notification part
/// works but the chat part does not (the server is older than chat, the token lacks <c>read:chat</c>, or a role disables chat).
/// The two Telegram kinds: Telegram asked to wait, or could not be reached. The helper kinds concern WhatsApp and Signal: the helper
/// is not installed or not found, refused (checksum, permissions, network or contract version), crashing, refused by the network as
/// outdated; the network is unreachable, has banned the account for a time, or another client uses the device keys.
/// <see cref="HostNotAllowed"/> concerns mailboxes read over IMAP on a server installation (the internet mode): the mail server's
/// name leads to an address in a private or reserved network or to the server itself, and the owner did not approve that address.
/// </summary>
public enum SourceConnectionTestKind
{
    Connected = 0,
    AuthenticationFailed = 1,
    ServerUnreachable = 2,
    TlsFailed = 3,
    FolderNotFound = 4,
    Failed = 5,
    SignInRequired = 6,
    SignInNotConfigured = 7,
    SignInServiceUnreachable = 8,
    SlackMissingScope = 9,
    SlackRateLimited = 10,
    TelegramFloodWait = 11,
    TelegramUnreachable = 12,
    HelperMissing = 13,
    HelperRejected = 14,
    HelperOutdated = 15,
    HelperCrashing = 16,
    NetworkUnreachable = 17,
    NetworkTemporaryBan = 18,
    DeviceKeysInUse = 19,
    MastodonMissingScope = 20,
    MastodonRateLimited = 21,
    HackerNewsUserNotFound = 22,
    DiscourseRateLimited = 23,
    MisskeyRateLimited = 24,
    MisskeyChatUnavailable = 25,
    SignInHalted = 26,
    SignInAppRejected = 27,
    HostNotAllowed = 28,
}
