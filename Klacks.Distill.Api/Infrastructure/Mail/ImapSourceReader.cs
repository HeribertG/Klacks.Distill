// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using MailKit;
using MailKit.Search;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Reads new messages of one IMAP folder, or one stored message again by its UID. The folder is opened read-only, so nothing in the
/// mailbox changes, not even the seen flag. Transport encryption is mandatory. Without a stored position under the folder's UID
/// validity the read covers the last <see cref="ImapDefaults.InitialBackfillDays"/> days; with one it covers the UIDs above it. The
/// folder's top UID (taken when it is opened, before the search) is returned, so a pass that read nothing can store it as the position.
/// </summary>
/// <param name="timeProvider">Clock for the first-run window</param>
/// <param name="logger">Logs an unreadable message by account id, UID and exception type, never by content</param>
public sealed class ImapSourceReader(TimeProvider timeProvider, ILogger<ImapSourceReader> logger) : ISourceReader
{
    public async Task<SourceFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        using var session = await ImapFolderConnector.OpenReadOnlyAsync(account, credential, cancellationToken);
        var folder = session.Folder;

        var uidValidity = (long)folder.UidValidity;
        var folderTopUid = ImapFolderTop.Of(folder.UidNext);
        var resumeAfter = account.UidValidity == uidValidity ? account.LastSeenUid : null;
        SearchQuery query = resumeAfter is { } lastSeen
            ? SearchQuery.Uids(new UniqueIdRange(new UniqueId((uint)lastSeen + 1), UniqueId.MaxValue))
            : SearchQuery.DeliveredAfter(
                timeProvider.GetUtcNow().UtcDateTime.AddDays(-ImapDefaults.InitialBackfillDays));

        var uids = await folder.SearchAsync(query, cancellationToken);
        var wanted = uids
            .Where(uid => resumeAfter is null || uid.Id > resumeAfter)
            .OrderBy(uid => uid.Id)
            .Take(ImapDefaults.MaxMessagesPerPass)
            .ToList();

        var uidsById = wanted.ToDictionary(uid => uid.Id);
        var collected = await ImapMessageCollector.CollectAsync(
            wanted.Select(uid => uid.Id).ToList(),
            uidValidity,
            (id, token) => folder.GetMessageAsync(uidsById[id], token),
            cancellationToken);

        if (collected.UnreadableUid is { } unreadableUid)
        {
            logger.LogWarning(
                "Message {Uid} of source account {AccountId} could not be read: {ErrorType}",
                unreadableUid, account.Id, collected.UnreadableErrorType);
        }

        await session.DisconnectAsync(cancellationToken);
        return new SourceFetchResult(uidValidity, collected.Messages, collected.UnreadableUid, folderTopUid);
    }

    public async Task<StoredMessageFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, long uidValidity, long uid, CancellationToken cancellationToken)
    {
        using var session = await ImapFolderConnector.OpenReadOnlyAsync(account, credential, cancellationToken);
        var folder = session.Folder;

        var lookup = await ImapStoredMessageLookup.FindAsync(
            uidValidity,
            uid,
            (long)folder.UidValidity,
            async (id, token) => (await folder.SearchAsync(SearchQuery.Uids([new UniqueId(id)]), token)).Count > 0,
            (id, token) => folder.GetMessageAsync(new UniqueId(id), token),
            cancellationToken);

        if (lookup.UnreadableErrorType is { } errorType)
        {
            logger.LogWarning("Stored message {Uid} of source account {AccountId} could not be read: {ErrorType}", uid, account.Id, errorType);
        }

        await session.DisconnectAsync(cancellationToken);
        return lookup.Fetch;
    }
}
