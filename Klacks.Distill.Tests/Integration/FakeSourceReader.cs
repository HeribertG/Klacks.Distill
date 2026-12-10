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

    internal long CurrentUidValidity { get; set; } = UidValidity;

    internal Dictionary<long, SourceReadState> ReadStates { get; } = [];

    internal bool ReadStateFails { get; set; }

    internal HashSet<string> TrashedMessageIds { get; } = [];

    internal List<MailReadStateRequest?> ReceivedReadStateRequests { get; } = [];

    internal HashSet<long> AnsweredUids { get; } = [];

    internal List<MailReadStateRequest> ReceivedRecheckRequests { get; } = [];

    internal int RecheckAccessTokenRejections { get; set; }

    internal bool RecheckPasswordRejected { get; set; }

    public Task<SourceFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken, MailReadStateRequest? readState = null)
    {
        ReceivedReadStateRequests.Add(readState);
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

        if (readState is null)
        {
            return Task.FromResult(new SourceFetchResult(CurrentUidValidity, readable, unreadableUid, FolderTopUid));
        }

        if (ReadStateFails)
        {
            return Task.FromResult(new SourceFetchResult(
                CurrentUidValidity, readable, unreadableUid, FolderTopUid, new Dictionary<long, SourceReadState>()));
        }

        var captured = readable
            .Select(message => ReadStates.TryGetValue(message.Uid, out var state) ? message with { ReadStateAtCapture = state } : message)
            .Select(message => ReadStates.ContainsKey(message.Uid) ? message with { AnsweredAtCapture = AnsweredUids.Contains(message.Uid) } : message)
            .ToList();
        return Task.FromResult(new SourceFetchResult(
            CurrentUidValidity, captured, unreadableUid, FolderTopUid, CheckedStates(readState), CheckedAnswered(readState)));
    }

    public Task<SourceFetchResult> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, MailReadStateRequest readState, CancellationToken cancellationToken)
    {
        ReceivedRecheckRequests.Add(readState);
        ReceivedCredentials.Add(credential);
        if (FailingAccounts.Contains(account.Id))
        {
            throw new IOException(FailureMessage);
        }

        if (!credential.IsAccessToken && RecheckPasswordRejected)
        {
            throw new MailboxLoginRejectedException();
        }

        if (credential.IsAccessToken && RecheckAccessTokenRejections > 0)
        {
            RecheckAccessTokenRejections--;
            throw new MailboxLoginRejectedException();
        }

        return Task.FromResult(ReadStateFails
            ? new SourceFetchResult(CurrentUidValidity, [], null, null, new Dictionary<long, SourceReadState>(), new Dictionary<long, bool>())
            : new SourceFetchResult(CurrentUidValidity, [], null, null, CheckedStates(readState), CheckedAnswered(readState)));
    }

    private Dictionary<long, SourceReadState> CheckedStates(MailReadStateRequest readState) =>
        readState.UidValidity == CurrentUidValidity
            ? readState.CheckUids.Distinct().ToDictionary(uid => uid, uid => CheckedState(readState, uid))
            : [];

    private Dictionary<long, bool> CheckedAnswered(MailReadStateRequest readState) =>
        readState.UidValidity == CurrentUidValidity
            ? readState.CheckUids.Distinct().Where(ReadStates.ContainsKey).ToDictionary(uid => uid, AnsweredUids.Contains)
            : [];

    private SourceReadState CheckedState(MailReadStateRequest readState, long uid)
    {
        if (ReadStates.TryGetValue(uid, out var state))
        {
            return state;
        }

        return readState.TrashCheckMessageIds?.TryGetValue(uid, out var messageId) == true && TrashedMessageIds.Contains(messageId)
            ? SourceReadState.Deleted
            : SourceReadState.Gone;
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
