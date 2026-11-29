// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The connection test and the removal of a WhatsApp or Signal account (design D12). The test answers SignInRequired for an account
/// that needs a new link (no helper call) and otherwise asks the supervisor; it takes no account lock (decision P16). The removal
/// first marks the account as being removed with its own network (every new line of its helper is refused at once, a linked helper is
/// no longer adopted), then ends a pending link of the account (a newly linked device is unlinked), then waits for the account's lock
/// (the line in flight finishes first), reads the account again, asks the supervisor to end the device at the network (not for an
/// account that needs a new link: the device is gone already, the outcome is Failed), removes the rows (references and notes go with
/// the account; crypto-shredding: the store key goes with the row), and stops and forgets the helper with its store folders. The rows
/// are removed whatever the unlink did. When anything fails or is cancelled before the rows are gone, the removal mark is taken back,
/// so the account's helper may start again.
/// </summary>
/// <param name="accounts">Reads and removes the account</param>
/// <param name="helpers">The supervisor</param>
/// <param name="accountLock">The account's lock, shared with the intake</param>
/// <param name="links">Ends a pending link of the account</param>
public sealed class LinkedDeviceAccountSession(
    ISourceAccountRepository accounts, ILinkedDeviceHelpers helpers, ILinkedDeviceLock accountLock, ILinkedDeviceLinkRemoval links)
{
    /// <returns>The result, or null when no account has this id</returns>
    public async Task<SourceConnectionTestResult?> TestAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(accountId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        if (SourceAccountKinds.NetworkOf(account) is not { } network)
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }

        return account.NeedsSignIn
            ? SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired)
            : await helpers.TestAsync(account.Id, network, cancellationToken);
    }

    /// <returns>Whether the account was removed and whether its device was logged out at the network first</returns>
    public async Task<DeleteSourceAccountOutcome> UnlinkAndRemoveAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(accountId, cancellationToken) is not { } found || SourceAccountKinds.NetworkOf(found) is not { } network)
        {
            return new DeleteSourceAccountOutcome(false, RemoteLogoutResult.NotNeeded);
        }

        helpers.BeginRemoval(accountId, network);
        bool removed;
        RemoteLogoutResult remote;
        try
        {
            await links.EndLinksOfAccountAsync(accountId);
            using var lease = await accountLock.AcquireAsync(accountId, cancellationToken);
            var account = await accounts.FindAsync(accountId, CancellationToken.None);
            remote = account is null ? RemoteLogoutResult.NotNeeded
                : account.NeedsSignIn ? RemoteLogoutResult.Failed
                : await helpers.UnlinkAsync(accountId, CancellationToken.None);
            removed = account is not null && await accounts.RemoveAsync(accountId, CancellationToken.None);
        }
        catch
        {
            helpers.EndRemoval(accountId);
            throw;
        }

        await helpers.StopAndForgetAsync(accountId);
        return new DeleteSourceAccountOutcome(removed, removed ? remote : RemoteLogoutResult.NotNeeded);
    }
}
