// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Holds started Telegram sign-ins (design 4.2): at most <see cref="TelegramDefaults.MaxPendingSignIns"/> that have not expired,
/// reserved places included. Whenever a place is reserved, expired ones are dropped and their connection disposed, except one whose
/// <see cref="PendingTelegramSignIn.Gate"/> is held (a step is running; it ends the sign-in itself). Thread-safe; lost on restart (the
/// user then starts again); every held connection is disposed when the store is disposed at shutdown.
/// </summary>
public interface IPendingTelegramSignInStore
{
    /// <returns>False when the maximum is reached; then nothing is reserved and Telegram must not be asked</returns>
    bool TryReserve(DateTime nowUtc);

    void AddReserved(PendingTelegramSignIn signIn);

    void ReleaseReservation();

    PendingTelegramSignIn? Find(Guid signInId);

    /// <returns>The removed sign-in (only this caller disposes its connection), or null when it was not held</returns>
    PendingTelegramSignIn? Remove(Guid signInId);
}
