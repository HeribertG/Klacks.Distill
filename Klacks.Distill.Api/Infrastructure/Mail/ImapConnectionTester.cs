// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Connects exactly like the reader (shared <see cref="ImapFolderConnector"/>), reads the message count of the folder and
/// disconnects. Failures become a result kind; the log gets the account id, the exception type and the kind, never a message or
/// a server reply. Only a cancellation by the caller propagates; hitting the own time limit counts as server unreachable. A server
/// the internet mode does not connect to (a private or reserved address) is answered as
/// <see cref="Domain.Enums.SourceConnectionTestKind.HostNotAllowed"/> without any connection, whatever the port.
/// </summary>
public sealed class ImapConnectionTester : ISourceConnectionTester
{
    private readonly ImapFolderConnector _connector;
    private readonly ILogger<ImapConnectionTester> _logger;
    private readonly TimeSpan _timeout;

    /// <param name="connector">Opens the mailbox connection</param>
    /// <param name="logger">Logs a failed test by account id, exception type and result kind</param>
    public ImapConnectionTester(ImapFolderConnector connector, ILogger<ImapConnectionTester> logger)
        : this(connector, logger, ImapDefaults.ConnectionTestTimeout)
    {
    }

    internal ImapConnectionTester(ImapFolderConnector connector, ILogger<ImapConnectionTester> logger, TimeSpan timeout)
    {
        _connector = connector;
        _logger = logger;
        _timeout = timeout;
    }

    public async Task<SourceConnectionTestResult> TestAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(_timeout);
        try
        {
            using var session = await _connector.OpenReadOnlyAsync(account, credential, limited.Token);
            var count = session.Folder.Count;
            await session.DisconnectAsync(limited.Token);
            return SourceConnectionTestResult.Connected(count);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            var kind = ImapConnectionFailureMapper.Map(exception);
            _logger.LogWarning(
                "Connection test of source account {AccountId} failed: {ErrorType}, result {Kind}",
                account.Id, exception.GetType().Name, kind);
            return SourceConnectionTestResult.Failure(kind);
        }
    }
}
