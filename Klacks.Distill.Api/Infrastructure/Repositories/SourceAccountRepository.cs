// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Klacks.Distill.Api.Infrastructure.Repositories;

/// <summary>
/// Stores source accounts and their sync state. Every write commits immediately. A Slack account is added only once per workspace
/// and Slack user; the unique index decides a race; one without both ids or with another sign-in kind is refused before the database.
/// A processing mode other than Distill is never stored for a mail account (mail offers no choice,
/// <see cref="SourceProcessingRules.AllowsModeChoice"/>), and an undefined mode is never stored at all. A Telegram account is added
/// only once per Telegram user (filtered unique index); its protected secret (api_hash and session) is refused before the database
/// when it is longer than <see cref="FieldLimits.MaxProtectedSecretLength"/>. A WhatsApp or Signal account is added only once per kind
/// and keyed own id (filtered unique index), and the narrow writes of a linked device (re-link, last error, last sync) touch linked-device
/// rows only. A Mastodon account is added only once per instance host and Mastodon account id (filtered unique index), after the host and
/// the account id passed their rules. A Hacker News account is added only once per HN user id (case-sensitive, filtered unique
/// index), with no secret and no host.
/// </summary>
/// <param name="context">Database context of the current scope</param>
public sealed class SourceAccountRepository(DistillDbContext context) : ISourceAccountRepository
{
    private const string NotSlackMessage = "Only a Slack account with a Slack user token can be added as a Slack account.";
    private const string MissingSlackIdsMessage = "A Slack account needs both its team id and its user id.";
    private const string NotTelegramMessage = "The account is not a Telegram account.";
    private const string MissingTelegramIdsMessage = "A Telegram account needs its api_id and its Telegram user id.";
    private const string NotMastodonMessage = "The account is not a Mastodon account with a Mastodon token.";
    private const string InvalidMastodonIdentityMessage = "A Mastodon account needs a normalised instance host and a numeric account id.";
    private const string InvalidHackerNewsAccountMessage = "The account is not a valid Hacker News account.";
    private const string InvalidDiscourseAccountMessage = "The account is not a valid Discourse account.";
    private const string InvalidMisskeyAccountMessage = "The account is not a valid Misskey account.";
    private const string EmptyProtectedSecretMessage = "The protected secret is empty.";
    private const string ProtectedSecretTooLongMessage = "The protected secret is longer than the stored column allows.";
    private const string NotLinkedDeviceMessage = "Only a WhatsApp or Signal account can be added here.";
    private const string MissingOwnKeyMessage = "A linked-device account needs its keyed own id.";

    public async Task AddAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync(cancellationToken);
    }

    public Task<SourceAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.SourceAccounts.AsNoTracking().FirstOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public Task<AccountProcessingState?> FindProcessingStateAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.SourceAccounts
            .Where(account => account.Id == accountId)
            .Select(account => new AccountProcessingState(
                account.Kind, account.ProcessingMode, account.NotifyPreviewEnabled, account.IsEnabled, account.IncludeBotMessages))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var removed = await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteDeleteAsync(cancellationToken);
        return removed > 0;
    }

    public Task<List<SourceAccount>> ListAsync(CancellationToken cancellationToken) =>
        context.SourceAccounts.AsNoTracking().OrderBy(account => account.DisplayName).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<SourceKindStat>> ListKindStatsAsync(CancellationToken cancellationToken) =>
        await context.SourceAccounts.AsNoTracking()
            .GroupBy(account => account.Kind)
            .Select(group => new SourceKindStat(group.Key, group.Count(), group.Max(account => account.CreatedUtc)))
            .ToListAsync(cancellationToken);

    public Task<List<SourceAccount>> ListEnabledAsync(CancellationToken cancellationToken) =>
        context.SourceAccounts.AsNoTracking()
            .Where(account => account.IsEnabled)
            .OrderBy(account => account.DisplayName)
            .ToListAsync(cancellationToken);

    public Task<List<SourceAccount>> ListLinkedDevicesAsync(CancellationToken cancellationToken) =>
        LinkedDeviceRows().AsNoTracking().OrderBy(account => account.DisplayName).ToListAsync(cancellationToken);

    public async Task SaveSyncStateAsync(
        Guid accountId, long? uidValidity, long? lastSeenUid, string? error, DateTime syncUtc, CancellationToken cancellationToken)
    {
        await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.UidValidity, uidValidity)
                    .SetProperty(account => account.LastSeenUid, lastSeenUid)
                    .SetProperty(account => account.LastError, error)
                    .SetProperty(account => account.LastSyncUtc, syncUtc),
                cancellationToken);
    }

    public async Task SaveFailingMailAsync(Guid accountId, string? externalId, int passes, CancellationToken cancellationToken)
    {
        await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.FailingMailExternalId, externalId)
                    .SetProperty(account => account.FailingMailPasses, passes),
                cancellationToken);
    }

    public async Task<bool> SaveRenewedSignInAsync(
        Guid accountId, string protectedSecret, bool mailboxVerified, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.Kind == SourceKind.Imap && account.AuthKind == SourceAuthKind.MicrosoftOAuth)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.Host, MicrosoftMailboxDefaults.ImapHost)
                    .SetProperty(account => account.Port, MicrosoftMailboxDefaults.ImapPort)
                    .SetProperty(account => account.UseSsl, true)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null)
                    .SetProperty(
                        account => account.MailOpenLinkState,
                        account => !mailboxVerified && account.MailOpenLinkState == MailOpenLinkState.Enabled
                            ? MailOpenLinkState.NeedsRenewal
                            : account.MailOpenLinkState),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SavePasswordSecretAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.Kind == SourceKind.Imap && account.AuthKind == SourceAuthKind.Password)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ProtectedSecret, protectedSecret), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveMailboxConnectionAsync(MailboxConnectionUpdate update, CancellationToken cancellationToken)
    {
        var query = context.SourceAccounts.Where(account =>
            account.Id == update.AccountId && account.Kind == SourceKind.Imap && account.AuthKind == SourceAuthKind.Password);
        if (update.TestedProtectedSecret is { } testedSecret)
        {
            query = query.Where(account => account.ProtectedSecret == testedSecret);
        }

        var updated = await query.ExecuteUpdateAsync(
            setters =>
            {
                setters
                    .SetProperty(account => account.Host, update.Host)
                    .SetProperty(account => account.Port, update.Port)
                    .SetProperty(account => account.UseSsl, update.UseSsl)
                    .SetProperty(account => account.UserName, update.UserName)
                    .SetProperty(account => account.LastError, (string?)null)
                    .SetProperty(account => account.NeedsSignIn, false);
                if (update.NewProtectedSecret is { } newSecret)
                {
                    setters.SetProperty(account => account.ProtectedSecret, newSecret);
                }

                if (update.ResetPosition)
                {
                    setters
                        .SetProperty(account => account.UidValidity, (long?)null)
                        .SetProperty(account => account.LastSeenUid, (long?)null);
                }
            },
            cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveRotatedSecretAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ProtectedSecret, protectedSecret), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> MarkNeedsSignInAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.NeedsSignIn, true), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveOpenLinkSignInAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Imap
                && account.AuthKind == SourceAuthKind.MicrosoftOAuth
                && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.MailOpenLinkState, MailOpenLinkState.Enabled)
                    .SetProperty(account => account.MailOpenLinksDeclined, false),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> MarkOpenLinksNeedRenewalAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.AuthKind == SourceAuthKind.MicrosoftOAuth
                && account.MailOpenLinkState == MailOpenLinkState.Enabled
                && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(account => account.MailOpenLinkState, MailOpenLinkState.NeedsRenewal),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> AddSlackAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsSlack(account))
        {
            throw new ArgumentException(NotSlackMessage, nameof(account));
        }

        if (string.IsNullOrWhiteSpace(account.ExternalTeamId) || string.IsNullOrWhiteSpace(account.ExternalUserId))
        {
            throw new ArgumentException(MissingSlackIdsMessage, nameof(account));
        }

        return await TryInsertAsync(
            account,
            stored => stored.Kind == SourceKind.Slack
                && stored.ExternalTeamId == account.ExternalTeamId
                && stored.ExternalUserId == account.ExternalUserId,
            cancellationToken);
    }

    public async Task<bool> AddTelegramAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsTelegram(account))
        {
            throw new ArgumentException(NotTelegramMessage, nameof(account));
        }

        if (string.IsNullOrWhiteSpace(account.ExternalUserId) || account.TelegramApiId is not > 0)
        {
            throw new ArgumentException(MissingTelegramIdsMessage, nameof(account));
        }

        RefuseOverlongSecret(account.ProtectedSecret, nameof(account));
        return await TryInsertAsync(
            account, stored => stored.Kind == SourceKind.Telegram && stored.ExternalUserId == account.ExternalUserId, cancellationToken);
    }

    public async Task<bool> AddMastodonAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsMastodon(account))
        {
            throw new ArgumentException(NotMastodonMessage, nameof(account));
        }

        if (NetworkHostRule.Normalize(account.Host) != account.Host || !MastodonId.IsId(account.ExternalUserId))
        {
            throw new ArgumentException(InvalidMastodonIdentityMessage, nameof(account));
        }

        RefuseOverlongSecret(account.ProtectedSecret, nameof(account));
        return await TryInsertAsync(
            account,
            stored => stored.Kind == SourceKind.Mastodon && stored.Host == account.Host && stored.ExternalUserId == account.ExternalUserId,
            cancellationToken);
    }

    public Task<bool> AddHackerNewsAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsHackerNews(account)
            || account.ProtectedSecret.Length != 0
            || account.Host.Length != 0
            || !HackerNewsUserName.IsUserName(account.ExternalUserId)
            || !string.Equals(account.UserName, account.ExternalUserId, StringComparison.Ordinal))
        {
            throw new ArgumentException(InvalidHackerNewsAccountMessage, nameof(account));
        }

        return TryInsertAsync(
            account,
            stored => stored.Kind == SourceKind.HackerNews && stored.ExternalUserId == account.ExternalUserId,
            cancellationToken);
    }

    public async Task<bool> AddDiscourseAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsDiscourse(account)
            || account.ProtectedSecret.Length == 0
            || NetworkHostRule.Normalize(account.Host) != account.Host
            || account.Port != NetworkDefaults.HttpsPort
            || !account.UseSsl
            || !DiscourseId.IsId(account.ExternalUserId)
            || !DiscourseUserApiKeyRules.IsClientId(account.ExternalTeamId))
        {
            throw new ArgumentException(InvalidDiscourseAccountMessage, nameof(account));
        }

        RefuseOverlongSecret(account.ProtectedSecret, nameof(account));
        return await TryInsertAsync(
            account,
            stored => stored.Kind == SourceKind.Discourse && stored.Host == account.Host && stored.ExternalUserId == account.ExternalUserId,
            cancellationToken);
    }

    public async Task<bool> SaveRenewedDiscourseKeyAsync(
        Guid accountId, string host, string externalUserId, string clientId, string protectedSecret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            throw new ArgumentException(EmptyProtectedSecretMessage, nameof(protectedSecret));
        }

        RefuseOverlongSecret(protectedSecret, nameof(protectedSecret));
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Discourse
                && account.AuthKind == SourceAuthKind.DiscourseUserApiKey
                && account.Host == host
                && account.ExternalUserId == externalUserId
                && account.ExternalTeamId == clientId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> AddMisskeyAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsMisskey(account)
            || account.ProtectedSecret.Length == 0
            || NetworkHostRule.Normalize(account.Host) != account.Host
            || account.Port != NetworkDefaults.HttpsPort
            || !account.UseSsl
            || !MisskeyId.IsId(account.ExternalUserId))
        {
            throw new ArgumentException(InvalidMisskeyAccountMessage, nameof(account));
        }

        RefuseOverlongSecret(account.ProtectedSecret, nameof(account));
        return await TryInsertAsync(
            account,
            stored => stored.Kind == SourceKind.Misskey && stored.Host == account.Host && stored.ExternalUserId == account.ExternalUserId,
            cancellationToken);
    }

    public async Task<bool> SaveRenewedMisskeyTokenAsync(
        Guid accountId, string host, string externalUserId, string protectedSecret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            throw new ArgumentException(EmptyProtectedSecretMessage, nameof(protectedSecret));
        }

        RefuseOverlongSecret(protectedSecret, nameof(protectedSecret));
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Misskey
                && account.AuthKind == SourceAuthKind.MisskeyToken
                && account.Host == host
                && account.ExternalUserId == externalUserId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveRenewedMastodonTokenAsync(
        Guid accountId, string host, string externalUserId, string protectedSecret, CancellationToken cancellationToken)
    {
        RefuseOverlongSecret(protectedSecret, nameof(protectedSecret));
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Mastodon
                && account.AuthKind == SourceAuthKind.MastodonToken
                && account.Host == host
                && account.ExternalUserId == externalUserId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveRenewedTelegramSessionAsync(
        Guid accountId, string telegramUserId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        RefuseOverlongSecret(protectedSecret, nameof(protectedSecret));
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Telegram
                && account.AuthKind == SourceAuthKind.TelegramSession
                && account.ExternalUserId == telegramUserId
                && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveRenewedSlackTokenAsync(
        Guid accountId, string teamId, string userId, string protectedSecret, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Slack
                && account.ExternalTeamId == teamId
                && account.ExternalUserId == userId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveProcessingModeAsync(
        Guid accountId, SourceProcessingMode mode, bool notifyPreviewEnabled, bool includeBotMessages, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(mode))
        {
            return false;
        }

        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId && (mode == SourceProcessingMode.Distill || account.Kind != SourceKind.Imap))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProcessingMode, mode)
                    .SetProperty(account => account.NotifyPreviewEnabled, notifyPreviewEnabled)
                    .SetProperty(account => account.IncludeBotMessages, includeBotMessages),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveDisplayNameAsync(Guid accountId, string displayName, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.DisplayName, displayName), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveIconKeyAsync(Guid accountId, string? iconKey, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.IconKey, iconKey), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveStepBackWhenReadAsync(Guid accountId, bool enabled, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.StepBackWhenRead, enabled), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveStepBackWhenAnsweredAsync(Guid accountId, bool enabled, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.StepBackWhenAnswered, enabled), cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveOpenLinksDeclinedAsync(Guid accountId, bool declined, CancellationToken cancellationToken)
    {
        var updated = await context.SourceAccounts
            .Where(account => account.Id == accountId
                && account.Kind == SourceKind.Imap
                && account.AuthKind == SourceAuthKind.MicrosoftOAuth)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.MailOpenLinksDeclined, declined), cancellationToken);
        return updated > 0;
    }

    public async Task SaveChatBacklogBoundaryAsync(Guid accountId, DateTime boundaryUtc, CancellationToken cancellationToken)
    {
        await context.SourceAccounts
            .Where(account => account.Id == accountId && account.Kind != SourceKind.Imap && account.ChatBacklogBoundaryUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ChatBacklogBoundaryUtc, boundaryUtc), cancellationToken);
    }

    public async Task CloseChatBacklogAsync(Guid accountId, DateTime closedUtc, CancellationToken cancellationToken)
    {
        await context.SourceAccounts
            .Where(account => account.Id == accountId && account.ChatBacklogClosedUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ChatBacklogClosedUtc, closedUtc), cancellationToken);
    }

    public async Task<bool> AddLinkedDeviceAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsLinkedDevice(account))
        {
            throw new ArgumentException(NotLinkedDeviceMessage, nameof(account));
        }

        if (!LinkedDeviceMessageId.IsKey(account.ExternalUserId))
        {
            throw new ArgumentException(MissingOwnKeyMessage, nameof(account));
        }

        RefuseOverlongSecret(account.ProtectedSecret, nameof(account));
        return await TryInsertAsync(
            account, stored => stored.Kind == account.Kind && stored.ExternalUserId == account.ExternalUserId, cancellationToken);
    }

    public async Task<bool> SaveRelinkedDeviceAsync(
        Guid accountId, string selfKey, string usedProtectedSecret, string protectedSecret, string userName, CancellationToken cancellationToken)
    {
        RefuseOverlongSecret(protectedSecret, nameof(protectedSecret));
        var updated = await LinkedDeviceRow(accountId)
            .Where(account => account.ExternalUserId == selfKey && account.ProtectedSecret == usedProtectedSecret)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(account => account.ProtectedSecret, protectedSecret)
                    .SetProperty(account => account.UserName, userName)
                    .SetProperty(account => account.NeedsSignIn, false)
                    .SetProperty(account => account.LastError, (string?)null),
                cancellationToken);
        return updated > 0;
    }

    public async Task<bool> SaveLinkedDeviceErrorAsync(Guid accountId, string? error, CancellationToken cancellationToken) =>
        await LinkedDeviceRow(accountId).ExecuteUpdateAsync(
            setters => setters.SetProperty(account => account.LastError, error), cancellationToken) > 0;

    public async Task<bool> SaveLinkedDeviceSyncAsync(Guid accountId, DateTime syncUtc, CancellationToken cancellationToken) =>
        await LinkedDeviceRow(accountId).ExecuteUpdateAsync(
            setters => setters.SetProperty(account => account.LastSyncUtc, syncUtc), cancellationToken) > 0;

    private IQueryable<SourceAccount> LinkedDeviceRow(Guid accountId) => LinkedDeviceRows().Where(account => account.Id == accountId);

    private IQueryable<SourceAccount> LinkedDeviceRows() =>
        context.SourceAccounts.Where(account => (account.Kind == SourceKind.WhatsApp || account.Kind == SourceKind.Signal)
            && account.AuthKind == SourceAuthKind.LinkedDevice);

    private static void RefuseOverlongSecret(string? protectedSecret, string parameterName)
    {
        if (protectedSecret?.Length > FieldLimits.MaxProtectedSecretLength)
        {
            throw new ArgumentException(ProtectedSecretTooLongMessage, parameterName);
        }
    }

    private async Task<bool> TryInsertAsync(
        SourceAccount account, Expression<Func<SourceAccount, bool>> sameAccount, CancellationToken cancellationToken)
    {
        if (await context.SourceAccounts.AsNoTracking().AnyAsync(sameAccount, cancellationToken))
        {
            return false;
        }

        context.SourceAccounts.Add(account);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            context.Entry(account).State = EntityState.Detached;
            return false;
        }
    }
}
