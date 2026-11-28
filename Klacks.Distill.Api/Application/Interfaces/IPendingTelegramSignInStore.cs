// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Holds started Telegram sign-ins (design 4.2): at most <see cref="TelegramDefaults.MaxPendingSignIns"/> that have not expired,
/// reserved places included, and at most one reserved or waiting sign-in per account being renewed (decided under the same lock as
/// the reservation, so two renewals of one account can never both reach Telegram). Whenever a place is reserved, expired ones are
/// dropped and their connection disposed, except one whose <see cref="PendingTelegramSignIn.Gate"/> is held (a step is running; it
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

    PendingTelegramSignIn? Find(Guid signInId);

    /// <returns>The removed sign-in (only this caller disposes its connection), or null when it was not held</returns>
    PendingTelegramSignIn? Remove(Guid signInId);
}
