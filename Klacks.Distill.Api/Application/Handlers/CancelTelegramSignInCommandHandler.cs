// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Ends a waiting Telegram sign-in and disposes its connection, once. It waits for a running step of the same sign-in (its gate), so a
/// connection is never disposed while a step may be signing it in; after that step the sign-in may have ended already (then false).
/// A waiting sign-in was never authorized, so Telegram keeps nothing of it.
/// </summary>
/// <param name="store">Holds the waiting sign-ins</param>
public sealed class CancelTelegramSignInCommandHandler(IPendingTelegramSignInStore store) : IRequestHandler<CancelTelegramSignInCommand, bool>
{
    public async Task<bool> Handle(CancelTelegramSignInCommand request, CancellationToken cancellationToken)
    {
        if (store.Find(request.SignInId) is not { } pending)
        {
            return false;
        }

        await pending.Gate.WaitAsync(cancellationToken);
        try
        {
            if (store.Remove(pending.Id) is not { } removed)
            {
                return false;
            }

            await removed.Connection.DisposeAsync();
            return true;
        }
        finally
        {
            pending.Gate.Release();
        }
    }
}
