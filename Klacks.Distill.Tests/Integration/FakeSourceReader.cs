// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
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

    internal List<Guid> ReadAccountIds { get; } = [];

    internal List<MailboxCredential> ReceivedCredentials { get; } = [];

    internal string FailureMessage { get; set; } = "connection refused";

    internal int AccessTokenRejections { get; set; }

    public Task<SourceFetchResult> FetchNewAsync(SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        ReadAccountIds.Add(account.Id);
        ReceivedCredentials.Add(credential);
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
            .Where(message => account.LastSeenUid is null || message.Uid > account.LastSeenUid)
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

        return Task.FromResult(new SourceFetchResult(UidValidity, readable, unreadableUid));
    }
}
