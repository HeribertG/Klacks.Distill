// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// Values a pass writes to <c>LastError</c> of an account that was not read because its credential could not be produced. The
/// owner scripts show a hint for each. <c>MicrosoftSignInAppRejected</c>: Microsoft rejected the application id when the stored
/// sign-in of a Microsoft mailbox was renewed; the sign-in is kept. An unreadable stored password keeps the earlier value, the type name
/// <c>CryptographicException</c>. For Slack accounts a pass also writes <c>SlackRateLimited</c> and <c>SlackSearchUnavailable</c>
/// (warnings: the next pass tries again), <c>SlackMissingScope</c> and <c>SlackUnavailable</c>. For Telegram accounts a pass also
/// writes <c>TelegramFloodWait</c> and <c>TelegramTimeLimit</c> (warnings: the next pass tries again), <c>TelegramUnreachable</c>, and
/// <c>TelegramMethodRefused</c> (a request the read-only allow-list refused: a defect, never expected), and
/// <c>TelegramListIncomplete</c> (a warning: the chat list could not be followed to its end in this pass, because a page named no dated
/// chat to continue after or the list stopped without saying it ended; the pass still delivered what it read, and an account that keeps
/// showing it never has its chat list walked to the end). For Mastodon accounts a pass writes <c>MastodonRateLimited</c> and
/// <c>MastodonTimeLimit</c> (warnings: the next pass tries again), <c>MastodonItemTooLarge</c> (an error: the page after the stored
/// position was too large or nested too deep even when asked for one notification, so the position cannot pass it; a poisoned
/// notification, not an outage) and <c>MastodonUnavailable</c> (any other failure of the instance,
/// a refused scope included: the scopes of a token cannot change after it passed the check, so "missing scope" is only the result of
/// the token check and of the connection test). For Hacker News accounts a pass writes <c>HackerNewsTimeLimit</c> (a warning: the
/// next pass tries again), <c>HackerNewsUserGone</c> (the API answers no user for the stored name: renamed, deleted or without public
/// activity) and <c>HackerNewsUnavailable</c> (any other failure); none of them leaves the source usable. For Discourse accounts a
/// pass writes <c>DiscourseRateLimited</c> and <c>DiscourseTimeLimit</c> (warnings: the next pass tries again) and
/// <c>DiscourseUnavailable</c> (any other failure of the forum, a 403 that does not name a refused key included); none of them leaves
/// the source usable, and a refused key marks the account as needing sign-in instead. For Misskey accounts a pass writes
/// <c>MisskeyRateLimited</c> and <c>MisskeyTimeLimit</c> (warnings: the next pass tries again) and <c>MisskeyUnavailable</c> (any other
/// failure of the server, a 403 on the notification list included); none of them leaves the source usable, a refused token marks the
/// account as needing sign-in, and a failure of the chat part alone writes nothing. An account whose pair of source kind
/// and sign-in kind no pass reads gets <c>UnsupportedSourceKind</c> and is neither resolved nor read. A mailbox gets
/// <c>MailSkippedAfterFailedPasses</c> in the pass that gave up one mail because that many passes in a row failed while it was processed
/// (<c>PipelineDefaults.MaxFailedPassesPerMail</c>): the mail is listed under the failed messages without its text and the mailbox moved
/// past it; the next clean pass clears the value. It is never written for a chat account. For WhatsApp and Signal accounts the
/// supervisor writes <c>HelperMissing</c>, <c>HelperRejected</c>, <c>HelperCrashing</c>, <c>HelperOutdated</c>,
/// <c>NetworkTemporaryBan</c>, <c>DeviceKeysInUse</c> (errors), <c>SignInRequired</c> (unlinked on the phone, or the store does not
/// belong to the stored secret), and <c>PrimaryDeviceIdle</c>, <c>NetworkUnreachable</c> (warnings); a pass never writes to these
/// accounts.
/// </summary>
public static class SourceAccountErrors
{
    public const string SignInRequired = "SignInRequired";
    public const string SignInNotConfigured = "MicrosoftSignInNotConfigured";
    public const string SignInServiceUnreachable = "MicrosoftSignInUnreachable";
    public const string SignInAppRejected = "MicrosoftSignInAppRejected";
    public const string SlackRateLimited = "SlackRateLimited";
    public const string SlackMissingScope = "SlackMissingScope";
    public const string SlackSearchUnavailable = "SlackSearchUnavailable";
    public const string SlackUnavailable = "SlackUnavailable";
    public const string TelegramFloodWait = "TelegramFloodWait";
    public const string TelegramUnreachable = "TelegramUnreachable";
    public const string TelegramTimeLimit = "TelegramTimeLimit";
    public const string TelegramMethodRefused = "TelegramMethodRefused";
    public const string TelegramListIncomplete = "TelegramListIncomplete";
    public const string MastodonRateLimited = "MastodonRateLimited";
    public const string MastodonUnavailable = "MastodonUnavailable";
    public const string MastodonTimeLimit = "MastodonTimeLimit";
    public const string MastodonItemTooLarge = "MastodonItemTooLarge";
    public const string HackerNewsUnavailable = "HackerNewsUnavailable";
    public const string HackerNewsTimeLimit = "HackerNewsTimeLimit";
    public const string HackerNewsUserGone = "HackerNewsUserGone";
    public const string DiscourseUnavailable = "DiscourseUnavailable";
    public const string DiscourseRateLimited = "DiscourseRateLimited";
    public const string DiscourseTimeLimit = "DiscourseTimeLimit";
    public const string MisskeyUnavailable = "MisskeyUnavailable";
    public const string MisskeyRateLimited = "MisskeyRateLimited";
    public const string MisskeyTimeLimit = "MisskeyTimeLimit";
    public const string UnsupportedSourceKind = "UnsupportedSourceKind";
    public const string MailSkippedAfterFailedPasses = "MailSkippedAfterFailedPasses";
    public const string HelperMissing = "HelperMissing";
    public const string HelperRejected = "HelperRejected";
    public const string HelperCrashing = "HelperCrashing";
    public const string HelperOutdated = "HelperOutdated";
    public const string NetworkTemporaryBan = "NetworkTemporaryBan";
    public const string DeviceKeysInUse = "DeviceKeysInUse";
    public const string PrimaryDeviceIdle = "PrimaryDeviceIdle";
    public const string NetworkUnreachable = "NetworkUnreachable";
}
