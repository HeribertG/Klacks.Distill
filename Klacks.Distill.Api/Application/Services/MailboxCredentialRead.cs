// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Runs one read of a mailbox with its login credential. An account whose credential cannot be produced is not read (null), and
/// its last error names the reason when the caller asks for that. When the mail server refuses an access token, the token is dropped
/// and the read is tried exactly once more with a new one; a second refusal drops that token too and propagates. Any other failure
/// of the read propagates unchanged. Logs carry the account id and the credential status only.
/// </summary>
/// <param name="accounts">Stores the last error of an account whose credential cannot be produced</param>
/// <param name="credentials">Produces the login credential (password or Microsoft access token)</param>
/// <param name="clock">UTC now, for the stored error</param>
/// <param name="logger">The caller's logger</param>
internal sealed class MailboxCredentialRead(
    ISourceAccountRepository accounts, IMailboxCredentialResolver credentials, IDistillClock clock, ILogger logger)
{
    /// <param name="account">The mailbox</param>
    /// <param name="read">The read, with the credential</param>
    /// <param name="recordCredentialFailure">True to store the reason as the account's last error when no credential can be produced</param>
    /// <param name="cancellationToken">Cancels the read</param>
    internal async Task<T?> ReadAsync<T>(
        SourceAccount account,
        Func<MailboxCredential, CancellationToken, Task<T>> read,
        bool recordCredentialFailure,
        CancellationToken cancellationToken)
        where T : class
    {
        var credential = await ResolveAsync(account, recordCredentialFailure, cancellationToken);
        if (credential is null)
        {
            return null;
        }

        try
        {
            return await read(credential, cancellationToken);
        }
        catch (MailboxLoginRejectedException) when (credential.IsAccessToken)
        {
            credentials.DiscardRejectedAccessToken(account.Id);
            logger.LogWarning("The mail server rejected the access token of source account {AccountId}; trying once with a new one", account.Id);
        }

        var renewed = await ResolveAsync(account, recordCredentialFailure, cancellationToken);
        if (renewed is null)
        {
            return null;
        }

        try
        {
            return await read(renewed, cancellationToken);
        }
        catch (MailboxLoginRejectedException)
        {
            credentials.DiscardRejectedAccessToken(account.Id);
            throw;
        }
    }

    private async Task<MailboxCredential?> ResolveAsync(SourceAccount account, bool recordFailure, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is { } credential)
        {
            return credential;
        }

        logger.LogWarning("Source account {AccountId} was not read: {CredentialStatus}", account.Id, resolution.Status);
        if (recordFailure)
        {
            await accounts.SaveSyncStateAsync(
                account.Id, account.UidValidity, account.LastSeenUid, CredentialErrors.For(resolution.Status), clock.UtcNow, cancellationToken);
        }

        return null;
    }
}
