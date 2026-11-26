// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Reads new messages of one IMAP folder. The folder is opened read-only, so nothing in the mailbox
/// changes, not even the seen flag. Transport encryption is mandatory.
/// </summary>
/// <param name="timeProvider">Clock for the first-run window</param>
/// <param name="logger">Logs an unreadable message by account id, UID and exception type, never by content</param>
public sealed class ImapSourceReader(TimeProvider timeProvider, ILogger<ImapSourceReader> logger) : ISourceReader
{
    public async Task<SourceFetchResult> FetchNewAsync(SourceAccount account, string secret, CancellationToken cancellationToken)
    {
        using var client = new ImapClient();
        var socketOptions = account.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(account.Host, account.Port, socketOptions, cancellationToken);
        await client.AuthenticateAsync(account.UserName, secret, cancellationToken);

        var folder = await client.GetFolderAsync(account.Folder, cancellationToken);
        await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);

        var uidValidity = (long)folder.UidValidity;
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

        await client.DisconnectAsync(true, cancellationToken);
        return new SourceFetchResult(uidValidity, collected.Messages, collected.UnreadableUid);
    }
}
