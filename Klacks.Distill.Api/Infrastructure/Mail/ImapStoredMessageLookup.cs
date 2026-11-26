// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using MailKit;
using MimeKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Finds one stored message again in an opened folder. A folder whose UID validity differs from the stored one is reported as
/// changed before any UID is used, because a UID means nothing across validities. Otherwise the UID is searched first, so a message
/// that is no longer there is reported as gone instead of failing the fetch. A message that is there but cannot be fetched or mapped
/// is unreadable; cancellation and connection-level failures propagate.
/// </summary>
internal static class ImapStoredMessageLookup
{
    /// <param name="storedUidValidity">UID validity stored with the message</param>
    /// <param name="uid">UID stored with the message</param>
    /// <param name="folderUidValidity">UID validity of the folder as it is now</param>
    /// <param name="exists">Searches the folder for exactly this UID</param>
    /// <param name="fetch">Fetches one parsed message by UID</param>
    /// <param name="cancellationToken">Cancels the lookup</param>
    internal static async Task<ImapStoredLookupResult> FindAsync(
        long storedUidValidity,
        long uid,
        long folderUidValidity,
        Func<uint, CancellationToken, Task<bool>> exists,
        Func<uint, CancellationToken, Task<MimeMessage>> fetch,
        CancellationToken cancellationToken)
    {
        if (storedUidValidity != folderUidValidity)
        {
            return new ImapStoredLookupResult(new StoredMessageFetch(StoredMessageStatus.FolderChanged));
        }

        if (uid is <= 0 or > uint.MaxValue)
        {
            return new ImapStoredLookupResult(new StoredMessageFetch(StoredMessageStatus.Gone));
        }

        var imapUid = (uint)uid;
        if (!await exists(imapUid, cancellationToken))
        {
            return new ImapStoredLookupResult(new StoredMessageFetch(StoredMessageStatus.Gone));
        }

        try
        {
            var message = await fetch(imapUid, cancellationToken);
            return new ImapStoredLookupResult(
                new StoredMessageFetch(StoredMessageStatus.Found, ImapMessageMapper.Map(message, folderUidValidity, imapUid)));
        }
        catch (MessageNotFoundException)
        {
            return new ImapStoredLookupResult(new StoredMessageFetch(StoredMessageStatus.Gone));
        }
        catch (Exception exception) when (!Propagates(exception, cancellationToken))
        {
            return new ImapStoredLookupResult(new StoredMessageFetch(StoredMessageStatus.Unreadable), exception.GetType().Name);
        }
    }

    private static bool Propagates(Exception exception, CancellationToken cancellationToken) =>
        (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        || ImapConnectionFailures.IsConnectionLevel(exception);
}
