// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The one rule for the state a sign-in step reports: read from the store after the step, never derived from the step's result.
/// </summary>
public static class PendingTelegramSignInStoreState
{
    /// <param name="store">Holds the waiting sign-ins</param>
    /// <param name="signInId">The sign-in the step was about</param>
    /// <returns><see cref="TelegramSignInState.Waiting"/> while the store holds the sign-in, otherwise <see cref="TelegramSignInState.Ended"/></returns>
    public static TelegramSignInState StateOf(this IPendingTelegramSignInStore store, Guid signInId) =>
        store.Find(signInId) is null ? TelegramSignInState.Ended : TelegramSignInState.Waiting;
}
