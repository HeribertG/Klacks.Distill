// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Holds started Telegram sign-ins (design 4.2): at most <see cref="TelegramDefaults.MaxPendingSignIns"/> that have not expired,
/// reserved places included, and at most one reserved or waiting sign-in per account being renewed (decided under the same lock as
/// the reservation, so two renewals of one account can never both reach Telegram). Whenever a place is reserved, a sign-in is looked
/// up with "now", or the periodic sweep runs, expired ones are dropped and their connection disposed, except one whose <see cref="PendingTelegramSignIn.Gate"/> is held (a step is running; it
/// ends the sign-in itself). Thread-safe; lost on restart (the user then starts again); every held connection is disposed when the
/// store is disposed at shutdown.
/// </summary>
public interface IPendingTelegramSignInStore
{
    /// <param name="nowUtc">Now, for the expiry sweep</param>
    /// <param name="accountId">The account being renewed, or null for a new account</param>
    /// <returns>Anything but <see cref="TelegramSignInReservation.Reserved"/> reserves nothing; then Telegram must not be asked</returns>
    TelegramSignInReservation TryReserve(DateTime nowUtc, Guid? accountId);

    /// <summary>
    /// Fills a place reserved with <see cref="TryReserve"/> for the sign-in's <see cref="PendingTelegramSignIn.AccountId"/>.
    /// </summary>
    void AddReserved(PendingTelegramSignIn signIn);

    /// <summary>
    /// Gives back a place reserved with <see cref="TryReserve"/> for <paramref name="accountId"/> that was not filled.
    /// </summary>
    void ReleaseReservation(Guid? accountId);

    /// <summary>
    /// Looks a sign-in up without sweeping; for a step that already holds the sign-in's gate.
    /// </summary>
    PendingTelegramSignIn? Find(Guid signInId);

    /// <summary>
    /// Sweeps every expired sign-in whose step is not running (disposing its connection under its gate), then looks the sign-in up.
    /// </summary>
    /// <param name="expired">True when the requested sign-in was among the swept ones (it is then gone)</param>
    PendingTelegramSignIn? Find(Guid signInId, DateTime nowUtc, out bool expired);

    /// <summary>
    /// Sweeps every expired sign-in whose step is not running and waits until their connections are disposed.
    /// </summary>
    Task SweepExpiredAsync(DateTime nowUtc);

    /// <returns>The removed sign-in (only this caller disposes its connection), or null when it was not held</returns>
    PendingTelegramSignIn? Remove(Guid signInId);
}
