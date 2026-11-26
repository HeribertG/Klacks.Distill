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
public sealed class ImapSourceReader(TimeProvider timeProvider) : ISourceReader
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

        var messages = new List<SourceMessage>(wanted.Count);
        foreach (var uid in wanted)
        {
            var message = await folder.GetMessageAsync(uid, cancellationToken);
            messages.Add(ImapMessageMapper.Map(message, uidValidity, uid.Id));
        }

        await client.DisconnectAsync(true, cancellationToken);
        return new SourceFetchResult(uidValidity, messages);
    }
}
