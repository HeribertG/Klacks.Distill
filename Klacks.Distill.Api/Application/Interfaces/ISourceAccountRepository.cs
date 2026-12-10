// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing: every write is saved immediately, because the main caller is the background
/// pipeline, which has no request to commit at.
/// </summary>
public interface ISourceAccountRepository
{
    Task AddAsync(SourceAccount account, CancellationToken cancellationToken);

    Task<SourceAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Reads kind, processing mode, preview switch and enabled flag of one account by key, fresh from the database (a projection, never
    /// a tracked entity).
    /// </summary>
    /// <returns>Null when no account has this id</returns>
    Task<AccountProcessingState?> FindProcessingStateAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the account; the database removes its message references and their notes with it.
    /// </summary>
    /// <returns>False when no account has this id</returns>
    Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken);

    Task<List<SourceAccount>> ListAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Counts the accounts per kind and names the newest creation time per kind, as one projection: no account row, name, host or
    /// secret is loaded.
    /// </summary>
    Task<IReadOnlyList<SourceKindStat>> ListKindStatsAsync(CancellationToken cancellationToken);

    Task<List<SourceAccount>> ListEnabledAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads the WhatsApp and Signal accounts with the linked-device sign-in only (enabled or not); no other account and so no other
    /// account's secret is loaded.
    /// </summary>
    Task<List<SourceAccount>> ListLinkedDevicesAsync(CancellationToken cancellationToken);

    Task SaveSyncStateAsync(
        Guid accountId, long? uidValidity, long? lastSeenUid, string? error, DateTime syncUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the poison-mail counter of a mailbox: the external id of the mail that failed and how many passes in a row failed on it
    /// (null and 0 reset it). Writes nothing else.
    /// </summary>
    Task SaveFailingMailAsync(Guid accountId, string? externalId, int passes, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the refresh token of a new Microsoft sign-in for an existing Microsoft account, clears the "needs new sign-in" flag and the
    /// last error, pins the mail server to the fixed Microsoft host with TLS (an access token goes only there), and keeps everything else (mailbox position, message references, notes).
    /// A renewal the mail server could not verify sets enabled open links to <see cref="Domain.Enums.MailOpenLinkState.NeedsRenewal"/> in
    /// the same write (another Microsoft account may have signed in, and the links would search its mailbox); any other open-link state,
    /// and every state after a verified renewal, stays.
    /// </summary>
    /// <param name="accountId">The renewed account</param>
    /// <param name="protectedSecret">The encrypted new refresh token</param>
    /// <param name="mailboxVerified">Whether the mail server accepted the new sign-in for this mailbox</param>
    /// <param name="cancellationToken">Cancels the write</param>
    /// <returns>False when no Microsoft account has this id</returns>
    Task<bool> SaveRenewedSignInAsync(Guid accountId, string protectedSecret, bool mailboxVerified, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the stored secret of a password account (its encrypted password). Flag, last error and mailbox position stay as
    /// they are, and a Microsoft account is never touched.
    /// </summary>
    /// <returns>False when no password account has this id; nothing is written then</returns>
    Task<bool> SavePasswordSecretAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces server, port, encryption and user name of a password account and, when a new one is given, its encrypted password;
    /// clears the last error and the "needs new sign-in" flag, and the mailbox position when <see cref="MailboxConnectionUpdate.ResetPosition"/>
    /// is set. With <see cref="MailboxConnectionUpdate.TestedProtectedSecret"/> the write happens only while that is still the stored
    /// password. A Microsoft account and any other kind are never touched.
    /// </summary>
    /// <returns>False when nothing was written: no password account has this id, or its password changed since the test</returns>
    Task<bool> SaveMailboxConnectionAsync(MailboxConnectionUpdate update, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the stored secret, for a refresh token that Microsoft rotated, and only while the stored secret is still the one
    /// the refresh was made with. Flag and last error stay as they are.
    /// </summary>
    /// <param name="usedProtectedSecret">The stored secret the refresh token came from</param>
    /// <returns>False when the account is gone or a new sign-in replaced the secret meanwhile; nothing is written then</returns>
    Task<bool> SaveRotatedSecretAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the account as needing a new sign-in, and only while the stored secret is still the one Microsoft rejected; nothing
    /// else changes.
    /// </summary>
    /// <param name="usedProtectedSecret">The stored secret the rejected refresh token came from</param>
    /// <returns>False when the account is gone or a new sign-in replaced the secret meanwhile; nothing is written then</returns>
    Task<bool> MarkNeedsSignInAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the refresh token of a proven open-link sign-in of a Microsoft mailbox and enables its open links, and only while the
    /// stored secret is still the one read before. The owner's "do not ask again" for the open links is cleared in the same write.
    /// Flag, last error and mailbox position stay as they are.
    /// </summary>
    /// <param name="usedProtectedSecret">The stored secret read inside the account's refresh lock</param>
    /// <returns>False when the account is gone, is not a Microsoft mailbox, or its secret changed; nothing is written then</returns>
    Task<bool> SaveOpenLinkSignInAsync(Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the open links of a Microsoft mailbox as needing a new setup, only while they are enabled and the stored secret is the one
    /// Microsoft refused for Graph. Never touches "needs sign-in": the mailbox is still read.
    /// </summary>
    /// <returns>False when nothing matched; nothing is written then</returns>
    Task<bool> MarkOpenLinksNeedRenewalAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a Slack account unless a Slack account for the same workspace (team id) and Slack user exists. The unique index on
    /// kind, team id and user id decides a race: the loser gets false and nothing is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddSlackAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a renewed Slack user token, and only for the Slack account with this id whose stored team id and user id are the given
    /// ones; clears the "needs sign-in" flag and the last error. Cursors, references and notes stay.
    /// </summary>
    /// <returns>False when no such Slack account exists; nothing is written then</returns>
    Task<bool> SaveRenewedSlackTokenAsync(
        Guid accountId, string teamId, string userId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a Telegram account unless one for the same Telegram user exists. The filtered unique index on kind and user id decides
    /// a race: the loser gets false and nothing is written. A protected secret over <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/>
    /// characters is refused with an <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddTelegramAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a renewed Telegram session (the protected stored secret), and only for the Telegram account with this id whose stored
    /// Telegram user id is the given one and whose stored secret is still <paramref name="usedProtectedSecret"/>; clears the "needs
    /// sign-in" flag and the last error. Cursors, references and notes stay. A protected secret over
    /// <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters is refused with an <see cref="ArgumentException"/>
    /// before anything is written.
    /// </summary>
    /// <param name="usedProtectedSecret">The stored secret the caller read and decided on</param>
    /// <returns>False when no such Telegram account exists or its secret changed meanwhile; nothing is written then</returns>
    Task<bool> SaveRenewedTelegramSessionAsync(
        Guid accountId, string telegramUserId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a Mastodon account unless one for the same instance host and Mastodon account id exists. The filtered unique index decides
    /// a race: the loser gets false and nothing is written. An account of another pair, a host that
    /// <see cref="Domain.Services.NetworkHostRule"/> changes or refuses, an external user id that is not a
    /// <see cref="Domain.Services.MastodonId"/>, or a protected secret over <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/>
    /// characters is refused with an <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddMastodonAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a Hacker News account unless one with the same HN user id exists (case-sensitive). The filtered unique index decides a
    /// race: the loser gets false and nothing is written. An account of another pair, a non-empty protected secret, a non-empty host, an
    /// external user id that is not a <see cref="Domain.Services.HackerNewsUserName"/>, or a user name that differs from it is refused
    /// with an <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddHackerNewsAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a Discourse account unless one with the same forum host and forum user id exists. The filtered unique index decides a
    /// race: the loser gets false and nothing is written. An account of another pair, an empty protected secret or one over
    /// <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters, a host that
    /// <see cref="Domain.Services.NetworkHostRule"/> changes or refuses, a port other than 443, no TLS, a forum user id that is not a
    /// <see cref="Domain.Services.DiscourseId"/>, or a client id of the wrong shape is refused with an <see cref="ArgumentException"/>
    /// before anything is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddDiscourseAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the protected key of a Discourse account and clears the "needs sign-in" flag and the last error, only for the Discourse
    /// account with this id whose stored host, forum user id and client id equal the given ones. Cursors, references and notes stay. An
    /// empty protected secret or one over <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters is refused with
    /// an <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when no such Discourse account exists; nothing is written then</returns>
    Task<bool> SaveRenewedDiscourseKeyAsync(
        Guid accountId, string host, string externalUserId, string clientId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a Misskey account unless one with the same server host and Misskey user id exists. The filtered unique index decides a
    /// race: the loser gets false and nothing is written. An account of another pair, an empty protected secret or one over
    /// <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters, a host that
    /// <see cref="Domain.Services.NetworkHostRule"/> changes or refuses, a port other than 443, no TLS, or a user id that is not a
    /// <see cref="Domain.Services.MisskeyId"/> is refused with an <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddMisskeyAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the protected token of a Misskey account and clears the "needs sign-in" flag and the last error, only for the Misskey
    /// account with this id whose stored host and user id equal the given ones. Cursors, references and notes stay. An empty protected
    /// secret or one over <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters is refused with an
    /// <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when no such Misskey account exists; nothing is written then</returns>
    Task<bool> SaveRenewedMisskeyTokenAsync(
        Guid accountId, string host, string externalUserId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a renewed Mastodon token, and only for the Mastodon account with this id whose stored host and external user id equal the
    /// given ones; clears the "needs sign-in" flag and the last error. Cursors, references and notes stay. A protected secret over
    /// <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters is refused with an <see cref="ArgumentException"/>
    /// before anything is written.
    /// </summary>
    /// <returns>False when no such Mastodon account exists; nothing is written then</returns>
    Task<bool> SaveRenewedMastodonTokenAsync(
        Guid accountId, string host, string externalUserId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the processing mode of an account, whether its notify-only notes show a text preview (design Amendment A) and whether
    /// messages from bots and apps are read. Existing references keep their AI flag.
    /// </summary>
    /// <returns>False when no account has this id</returns>
    Task<bool> SaveProcessingModeAsync(
        Guid accountId, SourceProcessingMode mode, bool notifyPreviewEnabled, bool includeBotMessages, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the display name of an account of any kind; every other column stays as it is, also when it changed since the
    /// caller read the account. The caller passes the cleaned name.
    /// </summary>
    /// <returns>False when no account has this id; nothing is written then</returns>
    Task<bool> SaveDisplayNameAsync(Guid accountId, string displayName, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the icon key of an account of any kind (null clears it); every other column stays as it is, also when it changed
    /// since the caller read the account. The caller passes an allowed key or null.
    /// </summary>
    /// <returns>False when no account has this id; nothing is written then</returns>
    Task<bool> SaveIconKeyAsync(Guid accountId, string? iconKey, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the step-back switch of an account of any kind; every other column stays as it is.
    /// </summary>
    /// <returns>False when no account has this id; nothing is written then</returns>
    Task<bool> SaveStepBackWhenReadAsync(Guid accountId, bool enabled, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the answered switch of an account; every other column stays as it is.
    /// </summary>
    /// <returns>False when no account has this id; nothing is written then</returns>
    Task<bool> SaveStepBackWhenAnsweredAsync(Guid accountId, bool enabled, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the owner's "do not ask again" for the open links of a Microsoft mailbox; every other column stays as it is.
    /// </summary>
    /// <returns>False when no Microsoft mailbox has this id; nothing is written then</returns>
    Task<bool> SaveOpenLinksDeclinedAsync(Guid accountId, bool declined, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the backlog boundary of a chat account, and only while it has none: a boundary once written is never moved.
    /// </summary>
    Task SaveChatBacklogBoundaryAsync(Guid accountId, DateTime boundaryUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Closes the backlog of a chat account for good, and only while it is not closed yet.
    /// </summary>
    Task CloseChatBacklogAsync(Guid accountId, DateTime closedUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts a WhatsApp or Signal account unless one of the same kind with the same own key exists. The filtered unique index on kind
    /// and own key decides a race: the loser gets false and nothing is written. An account of another pair, without a keyed own id, or
    /// with a protected secret over <see cref="Domain.Constants.FieldLimits.MaxProtectedSecretLength"/> characters is refused with an
    /// <see cref="ArgumentException"/> before anything is written.
    /// </summary>
    /// <returns>False when such an account exists already</returns>
    Task<bool> AddLinkedDeviceAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the secret of a new link of an existing linked-device account (a re-link), and only while its own key is
    /// <paramref name="selfKey"/> and its stored secret is still <paramref name="usedProtectedSecret"/>; sets the user name, clears
    /// "needs sign-in" and the last error. References and notes stay.
    /// </summary>
    /// <returns>False when no such account exists or its secret changed meanwhile; nothing is written then</returns>
    Task<bool> SaveRelinkedDeviceAsync(
        Guid accountId, string selfKey, string usedProtectedSecret, string protectedSecret, string userName, CancellationToken cancellationToken);

    /// <summary>
    /// Writes only the last error of a linked-device account (null clears it).
    /// </summary>
    /// <returns>False when no linked-device account has this id</returns>
    Task<bool> SaveLinkedDeviceErrorAsync(Guid accountId, string? error, CancellationToken cancellationToken);

    /// <summary>
    /// Writes only the last sync time of a linked-device account.
    /// </summary>
    /// <returns>False when no linked-device account has this id</returns>
    Task<bool> SaveLinkedDeviceSyncAsync(Guid accountId, DateTime syncUtc, CancellationToken cancellationToken);
}
