// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Removes an account with its message references, notes and chat positions from Distill's own storage, and drops its access token,
/// its Graph token and its cached chat names from memory. Nothing happens on a mail server or in Slack. A Telegram account first ends
/// its own Telegram session under its session lock (best effort, bounded; design 7.4, <see cref="TelegramAccountSession"/>): a stolen
/// copy of the old session is then useless and the device leaves the user's list; the rows are removed whether that worked or not,
/// and the outcome says which. A WhatsApp or Signal account first ends its device at the network through its helper (best effort,
/// bounded; <see cref="LinkedDeviceAccountSession"/>) and its store folders are deleted; the outcome says whether the logout was
/// confirmed. The two tokens are dropped after the rows, inside the account's refresh lock (never cancelled): a refresh that was
/// running during the removal has cached its token by then, so it is dropped too, and a later one finds no account and caches nothing.
/// </summary>
/// <param name="repository">Finds and removes the account</param>
/// <param name="tokenCache">Drops a cached Microsoft access token of the account; its per-account refresh lock orders the drop</param>
/// <param name="graphTokens">Drops a cached Graph token of the account</param>
/// <param name="names">Drops the cached chat display names of the account</param>
/// <param name="telegram">Ends a Telegram account's session and removes the account</param>
/// <param name="linkedDevices">Ends a WhatsApp or Signal account's device and removes the account</param>
public sealed class DeleteSourceAccountCommandHandler(
    ISourceAccountRepository repository,
    IMicrosoftAccessTokenCache tokenCache,
    IMicrosoftGraphTokenCache graphTokens,
    IChatNameCache names,
    TelegramAccountSession telegram,
    LinkedDeviceAccountSession linkedDevices)
    : IRequestHandler<DeleteSourceAccountCommand, DeleteSourceAccountOutcome>
{
    public async Task<DeleteSourceAccountOutcome> Handle(DeleteSourceAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        var outcome = account is not null && SourceAccountKinds.IsTelegram(account)
            ? await telegram.LogOutAndRemoveAsync(account.Id, cancellationToken)
            : account is not null && SourceAccountKinds.IsLinkedDevice(account)
                ? await linkedDevices.UnlinkAndRemoveAsync(account.Id, cancellationToken)
                : new DeleteSourceAccountOutcome(
                    await repository.RemoveAsync(request.AccountId, cancellationToken), RemoteLogoutResult.NotNeeded);
        using (await tokenCache.LockAsync(request.AccountId, CancellationToken.None))
        {
            tokenCache.Forget(request.AccountId);
            graphTokens.Forget(request.AccountId);
        }

        names.Forget(request.AccountId);
        return outcome;
    }
}
