// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

internal sealed class FakeSourceReader : ISourceReader
{
    internal const long UidValidity = 7;

    internal Dictionary<Guid, List<SourceMessage>> MessagesByAccount { get; } = [];

    internal HashSet<Guid> FailingAccounts { get; } = [];

    internal HashSet<long> UnreadableUids { get; } = [];

    internal List<long> FetchedUids { get; } = [];

    internal long? FolderTopUid { get; set; }

    internal HashSet<long> OutsideFirstReadWindowUids { get; } = [];

    internal List<long?> ReceivedCursors { get; } = [];

    internal List<Guid> ReadAccountIds { get; } = [];

    internal List<Guid>? ReadOrder { get; set; }

    internal List<MailboxCredential> ReceivedCredentials { get; } = [];

    internal HashSet<Guid> StoredFetchFailingAccounts { get; } = [];

    internal List<long> StoredFetches { get; } = [];

    internal string FailureMessage { get; set; } = "connection refused";

    internal int AccessTokenRejections { get; set; }

    internal int StoredAccessTokenRejections { get; set; }

    public Task<SourceFetchResult> FetchNewAsync(SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        ReadAccountIds.Add(account.Id);
        ReadOrder?.Add(account.Id);
        ReceivedCredentials.Add(credential);
        ReceivedCursors.Add(account.LastSeenUid);
        if (FailingAccounts.Contains(account.Id))
        {
            throw new IOException(FailureMessage);
        }

        if (credential.IsAccessToken && AccessTokenRejections > 0)
        {
            AccessTokenRejections--;
            throw new MailboxLoginRejectedException();
        }

        var all = MessagesByAccount.GetValueOrDefault(account.Id) ?? [];
        var fresh = all
            .Where(message => account.LastSeenUid is { } lastSeen
                ? message.Uid > lastSeen
                : !OutsideFirstReadWindowUids.Contains(message.Uid))
            .OrderBy(message => message.Uid)
            .ToList();

        var readable = new List<SourceMessage>();
        long? unreadableUid = null;
        foreach (var message in fresh)
        {
            if (UnreadableUids.Contains(message.Uid))
            {
                unreadableUid = message.Uid;
                break;
            }

            readable.Add(message);
            FetchedUids.Add(message.Uid);
        }

        return Task.FromResult(new SourceFetchResult(UidValidity, readable, unreadableUid, FolderTopUid));
    }

    public Task<StoredMessageFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, long uidValidity, long uid, CancellationToken cancellationToken)
    {
        StoredFetches.Add(uid);
        ReceivedCredentials.Add(credential);
        if (FailingAccounts.Contains(account.Id) || StoredFetchFailingAccounts.Contains(account.Id))
        {
            throw new IOException(FailureMessage);
        }

        if (credential.IsAccessToken && StoredAccessTokenRejections > 0)
        {
            StoredAccessTokenRejections--;
            throw new MailboxLoginRejectedException();
        }

        if (uidValidity != UidValidity)
        {
            return Task.FromResult(new StoredMessageFetch(StoredMessageStatus.FolderChanged));
        }

        if (UnreadableUids.Contains(uid))
        {
            return Task.FromResult(new StoredMessageFetch(StoredMessageStatus.Unreadable));
        }

        var message = (MessagesByAccount.GetValueOrDefault(account.Id) ?? []).FirstOrDefault(candidate => candidate.Uid == uid);
        return Task.FromResult(message is null
            ? new StoredMessageFetch(StoredMessageStatus.Gone)
            : new StoredMessageFetch(StoredMessageStatus.Found, message));
    }
}
