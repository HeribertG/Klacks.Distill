// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using MailKit;
using MailKit.Net.Imap;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// A connected, authenticated IMAP client with one folder opened read-only. Disposing it drops the connection.
/// </summary>
/// <param name="client">The connected client</param>
/// <param name="folder">The folder, opened read-only</param>
internal sealed class ImapFolderSession(ImapClient client, IMailFolder folder) : IDisposable
{
    internal IMailFolder Folder { get; } = folder;

    internal Task DisconnectAsync(CancellationToken cancellationToken) => client.DisconnectAsync(true, cancellationToken);

    public void Dispose() => client.Dispose();
}
