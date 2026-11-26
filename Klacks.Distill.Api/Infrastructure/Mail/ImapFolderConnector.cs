// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// The one place that connects to a mailbox: transport encryption is mandatory (TLS from the start, or STARTTLS), the
/// login uses the credential handed in (password, or an access token by XOAUTH2) and the folder is opened read-only, so nothing
/// in the mailbox can change.
/// Used by the reader and the connection test, so both behave the same.
/// </summary>
internal static class ImapFolderConnector
{
    internal static async Task<ImapFolderSession> OpenReadOnlyAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        var client = new ImapClient();
        try
        {
            var socketOptions = account.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            await client.ConnectAsync(account.Host, account.Port, socketOptions, cancellationToken);
            await ImapAuthenticator.AuthenticateAsync(client, account.UserName, credential, cancellationToken);

            var folder = await client.GetFolderAsync(account.Folder, cancellationToken);
            await folder.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
            return new ImapFolderSession(client, folder);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }
}
