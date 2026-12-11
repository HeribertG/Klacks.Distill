// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Security;
using Microsoft.Extensions.Options;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// The one place that connects to a mailbox: transport encryption is mandatory (TLS from the start, or STARTTLS), the
/// login uses the credential handed in (password, or an access token by XOAUTH2) and the folder is opened read-only, so nothing
/// in the mailbox can change. Used by the reader and the connection test, so both behave the same.
/// In the internet mode the connection is opened by the connect guard (<see cref="PrivateNetworkBlockingConnectCallback"/>): the
/// server name is resolved once, a name or address in a private, loopback, link-local or reserved range is refused with
/// <see cref="PrivateNetworkAccessBlockedException"/> before any socket is opened (so neither a port of the own network can be probed
/// nor the mailbox password sent there) unless the owner approved that address for the port
/// (<see cref="IPrivateDestinationApprovals"/>), and the mail library gets the connected socket to the checked address, so the name
/// is never resolved a second time and the library keeps its own read and write time limits on that socket. The local mode
/// connects as before, so a mail server on the own computer or in the own network works there.
/// </summary>
public sealed class ImapFolderConnector
{
    private readonly IOptions<DeploymentOptions> _deployment;
    private readonly PrivateNetworkBlockingConnectCallback _guard;

    /// <param name="deployment">The deployment mode</param>
    /// <param name="resolver">Resolves the server name for the connect guard</param>
    /// <param name="approvals">The private destinations the owner approved</param>
    public ImapFolderConnector(
        IOptions<DeploymentOptions> deployment, IHostAddressResolver resolver, IPrivateDestinationApprovals approvals)
        : this(deployment, new PrivateNetworkBlockingConnectCallback(resolver, approvals))
    {
    }

    internal ImapFolderConnector(IOptions<DeploymentOptions> deployment, PrivateNetworkBlockingConnectCallback guard)
    {
        _deployment = deployment;
        _guard = guard;
    }

    internal async Task<ImapFolderSession> OpenReadOnlyAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        var client = new ImapClient();
        try
        {
            var socketOptions = account.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
            if (_deployment.Value.IsInternet)
            {
                await ConnectGuardedAsync(client, account, socketOptions, cancellationToken);
            }
            else
            {
                await client.ConnectAsync(account.Host, account.Port, socketOptions, cancellationToken);
            }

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

    private async Task ConnectGuardedAsync(
        ImapClient client, SourceAccount account, SecureSocketOptions socketOptions, CancellationToken cancellationToken)
    {
        var socket = await _guard.ConnectSocketAsync(account.Host, account.Port, cancellationToken);
        try
        {
            await client.ConnectAsync(socket, account.Host, account.Port, socketOptions, cancellationToken);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
