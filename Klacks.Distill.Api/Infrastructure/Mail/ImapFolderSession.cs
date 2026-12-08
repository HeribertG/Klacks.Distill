// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using MailKit;
using MailKit.Net.Imap;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// A connected, authenticated IMAP client with one folder opened read-only. Disposing it drops the connection.
/// <see cref="OpenTrashReadOnlyAsync"/> opens the mailbox's trash folder read-only instead (IMAP has one selected folder per
/// connection), found only by its SPECIAL-USE <c>\Trash</c> attribute (RFC 6154, or the older XLIST), never guessed by name. A server
/// that does not announce SPECIAL-USE or XLIST may still mark its trash in the LIST answer; then the top-level folders of the personal
/// namespace are listed once (LIST, reads folder names only) and the one marked <c>\Trash</c> is taken.
/// </summary>
/// <param name="client">The connected client</param>
/// <param name="folder">The folder, opened read-only</param>
internal sealed class ImapFolderSession(ImapClient client, IMailFolder folder) : IDisposable
{
    internal IMailFolder Folder { get; } = folder;

    internal async Task<IMailFolder?> OpenTrashReadOnlyAsync(CancellationToken cancellationToken)
    {
        var trash = (client.Capabilities & (ImapCapabilities.SpecialUse | ImapCapabilities.XList)) != ImapCapabilities.None
            ? client.GetFolder(SpecialFolder.Trash)
            : await ListedTrashAsync(cancellationToken);
        if (trash is null || string.Equals(trash.FullName, Folder.FullName, StringComparison.Ordinal))
        {
            return null;
        }

        await trash.OpenAsync(FolderAccess.ReadOnly, cancellationToken);
        return trash;
    }

    private async Task<IMailFolder?> ListedTrashAsync(CancellationToken cancellationToken)
    {
        if (client.PersonalNamespaces.Count == 0)
        {
            return null;
        }

        var root = client.GetFolder(client.PersonalNamespaces[0]);
        var folders = await root.GetSubfoldersAsync(false, cancellationToken);
        return folders.FirstOrDefault(folder => folder.Attributes.HasFlag(FolderAttributes.Trash));
    }

    internal Task DisconnectAsync(CancellationToken cancellationToken) => client.DisconnectAsync(true, cancellationToken);

    public void Dispose() => client.Dispose();
}
