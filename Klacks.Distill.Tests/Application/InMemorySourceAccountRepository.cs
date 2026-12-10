// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A repository that keeps accounts in memory and records every write that changes a secret or the flag, in the order it happens.
/// It hands out copies, like the untracked reads of the real repository. With <c>conditionalWrites</c> off, rotation and flagging
/// ignore the secret they are given, which shows that a lock alone orders the writes correctly. The Telegram renewal write can be made
/// to throw before it writes (<see cref="FailBeforeTelegramRenewal"/>) or after it committed (<see cref="FailAfterTelegramRenewal"/>, a
/// lost answer of the database), and every later read can then be made to throw too (<see cref="FailReadsAfterRenewalFailure"/>).
/// </summary>
/// <param name="conditionalWrites">Whether rotation and flagging match the stored secret like the real repository</param>
internal sealed class InMemorySourceAccountRepository(bool conditionalWrites) : ISourceAccountRepository
{
    private readonly Dictionary<Guid, SourceAccount> _accounts = [];
    private bool _renewalWriteThrew;

    internal List<string> Calls { get; } = [];

    internal Exception? FailBeforeTelegramRenewal { get; set; }

    internal Exception? FailAfterTelegramRenewal { get; set; }

    internal Exception? FailReadsAfterRenewalFailure { get; set; }

    internal SourceAccount Read(Guid accountId) => Copy(_accounts[accountId]);

    internal void SetLastError(Guid accountId, string? error) => _accounts[accountId].LastError = error;

    public Task AddAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        _accounts[account.Id] = Copy(account);
        return Task.CompletedTask;
    }

    public Task<SourceAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (_renewalWriteThrew && FailReadsAfterRenewalFailure is { } failure)
        {
            throw failure;
        }

        return Task.FromResult(_accounts.TryGetValue(accountId, out var account) ? Copy(account) : null);
    }

    public Task<AccountProcessingState?> FindProcessingStateAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.TryGetValue(accountId, out var account)
            ? new AccountProcessingState(
                account.Kind, account.ProcessingMode, account.NotifyPreviewEnabled, account.IsEnabled, account.IncludeBotMessages)
            : null);

    public Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken) => Task.FromResult(_accounts.Remove(accountId));

    public Task<List<SourceAccount>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.Values.Select(Copy).ToList());

    public Task<IReadOnlyList<SourceKindStat>> ListKindStatsAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SourceKindStat>>(_accounts.Values
            .GroupBy(account => account.Kind)
            .Select(group => new SourceKindStat(group.Key, group.Count(), group.Max(account => account.CreatedUtc)))
            .ToList());

    public Task<List<SourceAccount>> ListEnabledAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.Values.Where(account => account.IsEnabled).Select(Copy).ToList());

    public Task<List<SourceAccount>> ListLinkedDevicesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.Values.Where(SourceAccountKinds.IsLinkedDevice).Select(Copy).ToList());

    public Task SaveSyncStateAsync(
        Guid accountId, long? uidValidity, long? lastSeenUid, string? error, DateTime syncUtc, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task SaveFailingMailAsync(Guid accountId, string? externalId, int passes, CancellationToken cancellationToken)
    {
        if (_accounts.TryGetValue(accountId, out var account))
        {
            account.FailingMailExternalId = externalId;
            account.FailingMailPasses = passes;
        }

        return Task.CompletedTask;
    }

    public Task<bool> SaveRenewedSignInAsync(Guid accountId, string protectedSecret, bool mailboxVerified, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account) && account.AuthKind == SourceAuthKind.MicrosoftOAuth;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.NeedsSignIn = false;
            account.LastError = null;
            if (!mailboxVerified && account.MailOpenLinkState == MailOpenLinkState.Enabled)
            {
                account.MailOpenLinkState = MailOpenLinkState.NeedsRenewal;
            }
        }

        Calls.Add($"SaveRenewedSignIn:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SavePasswordSecretAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account) && account.AuthKind == SourceAuthKind.Password;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
        }

        Calls.Add($"SavePasswordSecret:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveMailboxConnectionAsync(MailboxConnectionUpdate update, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(update.AccountId, out var account)
            && account.Kind == SourceKind.Imap
            && account.AuthKind == SourceAuthKind.Password
            && (update.TestedProtectedSecret is null || !conditionalWrites
                || string.Equals(account.ProtectedSecret, update.TestedProtectedSecret, StringComparison.Ordinal));
        if (found)
        {
            account!.Host = update.Host;
            account.Port = update.Port;
            account.UseSsl = update.UseSsl;
            account.UserName = update.UserName;
            account.LastError = null;
            account.NeedsSignIn = false;
            if (update.NewProtectedSecret is { } newSecret)
            {
                account.ProtectedSecret = newSecret;
            }

            if (update.ResetPosition)
            {
                account.UidValidity = null;
                account.LastSeenUid = null;
            }
        }

        Calls.Add($"SaveMailboxConnection:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveRotatedSecretAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        var matches = Matches(accountId, usedProtectedSecret, out var account);
        if (matches)
        {
            account!.ProtectedSecret = protectedSecret;
        }

        Calls.Add($"SaveRotatedSecret:{matches}");
        return Task.FromResult(matches);
    }

    public Task<bool> MarkNeedsSignInAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken)
    {
        var matches = Matches(accountId, usedProtectedSecret, out var account);
        if (matches)
        {
            account!.NeedsSignIn = true;
        }

        Calls.Add($"MarkNeedsSignIn:{matches}");
        return Task.FromResult(matches);
    }

    public Task<bool> SaveOpenLinkSignInAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        var matches = Matches(accountId, usedProtectedSecret, out var account) && account!.AuthKind == SourceAuthKind.MicrosoftOAuth;
        if (matches)
        {
            account!.ProtectedSecret = protectedSecret;
            account.MailOpenLinkState = MailOpenLinkState.Enabled;
            account.MailOpenLinksDeclined = false;
        }

        Calls.Add($"SaveOpenLinkSignIn:{matches}");
        return Task.FromResult(matches);
    }

    public Task<bool> MarkOpenLinksNeedRenewalAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken)
    {
        var matches = Matches(accountId, usedProtectedSecret, out var account) && account!.MailOpenLinkState == MailOpenLinkState.Enabled;
        if (matches)
        {
            account!.MailOpenLinkState = MailOpenLinkState.NeedsRenewal;
        }

        Calls.Add($"MarkOpenLinksNeedRenewal:{matches}");
        return Task.FromResult(matches);
    }

    public Task<bool> AddSlackAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var exists = _accounts.Values.Any(stored => stored.Kind == SourceKind.Slack
            && stored.ExternalTeamId == account.ExternalTeamId
            && stored.ExternalUserId == account.ExternalUserId);
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddSlack:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> SaveRenewedSlackTokenAsync(
        Guid accountId, string teamId, string userId, string protectedSecret, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account)
            && account.Kind == SourceKind.Slack
            && account.ExternalTeamId == teamId
            && account.ExternalUserId == userId;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.NeedsSignIn = false;
            account.LastError = null;
        }

        Calls.Add($"SaveRenewedSlackToken:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> AddTelegramAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var exists = _accounts.Values.Any(stored => stored.Kind == SourceKind.Telegram && stored.ExternalUserId == account.ExternalUserId);
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddTelegram:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> AddMastodonAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsMastodon(account) || NetworkHostRule.Normalize(account.Host) != account.Host || !MastodonId.IsId(account.ExternalUserId))
        {
            throw new ArgumentException("Not a Mastodon account with a normalised host and a numeric account id.", nameof(account));
        }

        var exists = _accounts.Values.Any(stored => stored.Kind == SourceKind.Mastodon
            && stored.Host == account.Host
            && stored.ExternalUserId == account.ExternalUserId);
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddMastodon:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> AddHackerNewsAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsHackerNews(account)
            || account.ProtectedSecret.Length != 0
            || account.Host.Length != 0
            || !HackerNewsUserName.IsUserName(account.ExternalUserId)
            || !string.Equals(account.UserName, account.ExternalUserId, StringComparison.Ordinal))
        {
            throw new ArgumentException("Not a valid Hacker News account.", nameof(account));
        }

        var exists = _accounts.Values.Any(stored => stored.Kind == SourceKind.HackerNews
            && string.Equals(stored.ExternalUserId, account.ExternalUserId, StringComparison.Ordinal));
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddHackerNews:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> AddDiscourseAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsDiscourse(account)
            || account.ProtectedSecret.Length == 0
            || NetworkHostRule.Normalize(account.Host) != account.Host
            || account.Port != NetworkDefaults.HttpsPort
            || !account.UseSsl
            || !DiscourseId.IsId(account.ExternalUserId)
            || !DiscourseUserApiKeyRules.IsClientId(account.ExternalTeamId))
        {
            throw new ArgumentException("Not a valid Discourse account.", nameof(account));
        }

        var exists = _accounts.Values.Any(stored => stored.Kind == SourceKind.Discourse
            && stored.Host == account.Host
            && stored.ExternalUserId == account.ExternalUserId);
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddDiscourse:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> SaveRenewedDiscourseKeyAsync(
        Guid accountId, string host, string externalUserId, string clientId, string protectedSecret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            throw new ArgumentException("The protected secret is empty.", nameof(protectedSecret));
        }

        var found = _accounts.TryGetValue(accountId, out var account)
            && account.Kind == SourceKind.Discourse
            && account.Host == host
            && account.ExternalUserId == externalUserId
            && account.ExternalTeamId == clientId;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.NeedsSignIn = false;
            account.LastError = null;
        }

        Calls.Add($"RenewDiscourse:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> AddMisskeyAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsMisskey(account)
            || account.ProtectedSecret.Length == 0
            || NetworkHostRule.Normalize(account.Host) != account.Host
            || account.Port != NetworkDefaults.HttpsPort
            || !account.UseSsl
            || !MisskeyId.IsId(account.ExternalUserId))
        {
            throw new ArgumentException("Not a valid Misskey account.", nameof(account));
        }

        var exists = _accounts.Values.Any(stored => stored.Kind == SourceKind.Misskey
            && stored.Host == account.Host
            && stored.ExternalUserId == account.ExternalUserId);
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddMisskey:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> SaveRenewedMisskeyTokenAsync(
        Guid accountId, string host, string externalUserId, string protectedSecret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            throw new ArgumentException("The protected secret is empty.", nameof(protectedSecret));
        }

        var found = _accounts.TryGetValue(accountId, out var account)
            && account.Kind == SourceKind.Misskey
            && account.Host == host
            && account.ExternalUserId == externalUserId;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.NeedsSignIn = false;
            account.LastError = null;
        }

        Calls.Add($"RenewMisskey:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveRenewedMastodonTokenAsync(
        Guid accountId, string host, string externalUserId, string protectedSecret, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account)
            && account.Kind == SourceKind.Mastodon
            && account.Host == host
            && account.ExternalUserId == externalUserId;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.NeedsSignIn = false;
            account.LastError = null;
        }

        Calls.Add($"RenewMastodon:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveRenewedTelegramSessionAsync(
        Guid accountId, string telegramUserId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken)
    {
        if (FailBeforeTelegramRenewal is { } before)
        {
            _renewalWriteThrew = true;
            throw before;
        }

        var found = Matches(accountId, usedProtectedSecret, out var account)
            && account!.Kind == SourceKind.Telegram
            && account.ExternalUserId == telegramUserId;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.NeedsSignIn = false;
            account.LastError = null;
        }

        Calls.Add($"RenewTelegram:{found}");
        if (FailAfterTelegramRenewal is { } after)
        {
            _renewalWriteThrew = true;
            throw after;
        }

        return Task.FromResult(found);
    }

    public Task<bool> SaveProcessingModeAsync(
        Guid accountId, SourceProcessingMode mode, bool notifyPreviewEnabled, bool includeBotMessages, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account);
        if (found)
        {
            account!.ProcessingMode = mode;
            account.NotifyPreviewEnabled = notifyPreviewEnabled;
            account.IncludeBotMessages = includeBotMessages;
        }

        Calls.Add($"SaveProcessingMode:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveDisplayNameAsync(Guid accountId, string displayName, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account);
        if (found)
        {
            account!.DisplayName = displayName;
        }

        Calls.Add($"SaveDisplayName:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveIconKeyAsync(Guid accountId, string? iconKey, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account);
        if (found)
        {
            account!.IconKey = iconKey;
        }

        Calls.Add($"SaveIconKey:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveStepBackWhenReadAsync(Guid accountId, bool enabled, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account);
        if (found)
        {
            account!.StepBackWhenRead = enabled;
        }

        Calls.Add($"SaveStepBackWhenRead:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveStepBackWhenAnsweredAsync(Guid accountId, bool enabled, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account);
        if (found)
        {
            account!.StepBackWhenAnswered = enabled;
        }

        Calls.Add($"SaveStepBackWhenAnswered:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveOpenLinksDeclinedAsync(Guid accountId, bool declined, CancellationToken cancellationToken)
    {
        var found = _accounts.TryGetValue(accountId, out var account)
            && account!.Kind == SourceKind.Imap
            && account.AuthKind == SourceAuthKind.MicrosoftOAuth;
        if (found)
        {
            account!.MailOpenLinksDeclined = declined;
        }

        Calls.Add($"SaveOpenLinksDeclined:{found}");
        return Task.FromResult(found);
    }

    public Task SaveChatBacklogBoundaryAsync(Guid accountId, DateTime boundaryUtc, CancellationToken cancellationToken)
    {
        if (_accounts.TryGetValue(accountId, out var account))
        {
            account.ChatBacklogBoundaryUtc ??= boundaryUtc;
        }

        return Task.CompletedTask;
    }

    public Task CloseChatBacklogAsync(Guid accountId, DateTime closedUtc, CancellationToken cancellationToken)
    {
        if (_accounts.TryGetValue(accountId, out var account))
        {
            account.ChatBacklogClosedUtc ??= closedUtc;
        }

        return Task.CompletedTask;
    }

    private bool Matches(Guid accountId, string usedProtectedSecret, out SourceAccount? account) =>
        _accounts.TryGetValue(accountId, out account)
        && (!conditionalWrites || string.Equals(account.ProtectedSecret, usedProtectedSecret, StringComparison.Ordinal));

    public Task<bool> AddLinkedDeviceAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!SourceAccountKinds.IsLinkedDevice(account) || !LinkedDeviceMessageId.IsKey(account.ExternalUserId))
        {
            throw new ArgumentException("Not a linked-device account with a keyed own id.", nameof(account));
        }

        var exists = _accounts.Values.Any(stored => stored.Kind == account.Kind && stored.ExternalUserId == account.ExternalUserId);
        if (!exists)
        {
            _accounts[account.Id] = Copy(account);
        }

        Calls.Add($"AddLinkedDevice:{!exists}");
        return Task.FromResult(!exists);
    }

    public Task<bool> SaveRelinkedDeviceAsync(
        Guid accountId, string selfKey, string usedProtectedSecret, string protectedSecret, string userName, CancellationToken cancellationToken)
    {
        var found = Matches(accountId, usedProtectedSecret, out var account)
            && SourceAccountKinds.IsLinkedDevice(account!)
            && account!.ExternalUserId == selfKey;
        if (found)
        {
            account!.ProtectedSecret = protectedSecret;
            account.UserName = userName;
            account.NeedsSignIn = false;
            account.LastError = null;
        }

        Calls.Add($"RelinkDevice:{found}");
        return Task.FromResult(found);
    }

    public Task<bool> SaveLinkedDeviceErrorAsync(Guid accountId, string? error, CancellationToken cancellationToken)
    {
        if (!_accounts.TryGetValue(accountId, out var account) || !SourceAccountKinds.IsLinkedDevice(account))
        {
            return Task.FromResult(false);
        }

        account.LastError = error;
        return Task.FromResult(true);
    }

    public Task<bool> SaveLinkedDeviceSyncAsync(Guid accountId, DateTime syncUtc, CancellationToken cancellationToken)
    {
        if (!_accounts.TryGetValue(accountId, out var account) || !SourceAccountKinds.IsLinkedDevice(account))
        {
            return Task.FromResult(false);
        }

        account.LastSyncUtc = syncUtc;
        return Task.FromResult(true);
    }

    private static SourceAccount Copy(SourceAccount account) => new()
    {
        Id = account.Id, Kind = account.Kind, AuthKind = account.AuthKind, DisplayName = account.DisplayName, Host = account.Host,
        Port = account.Port, UseSsl = account.UseSsl, UserName = account.UserName, ProtectedSecret = account.ProtectedSecret,
        Folder = account.Folder, UidValidity = account.UidValidity, LastSeenUid = account.LastSeenUid, IsEnabled = account.IsEnabled,
        NeedsSignIn = account.NeedsSignIn, LastError = account.LastError, LastSyncUtc = account.LastSyncUtc, CreatedUtc = account.CreatedUtc,
        ProcessingMode = account.ProcessingMode, NotifyPreviewEnabled = account.NotifyPreviewEnabled, IconKey = account.IconKey,
        ExternalTeamId = account.ExternalTeamId, ExternalUserId = account.ExternalUserId, SlackWorkspaceUrl = account.SlackWorkspaceUrl,
        ChatBacklogBoundaryUtc = account.ChatBacklogBoundaryUtc, ChatBacklogTaken = account.ChatBacklogTaken,
        ChatBacklogClosedUtc = account.ChatBacklogClosedUtc, IncludeBotMessages = account.IncludeBotMessages,
        TelegramApiId = account.TelegramApiId, FailingMailExternalId = account.FailingMailExternalId,
        FailingMailPasses = account.FailingMailPasses, MailOpenLinkState = account.MailOpenLinkState, MailOpenLinksDeclined = account.MailOpenLinksDeclined,
    };
}
