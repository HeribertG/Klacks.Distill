// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// The answer of the pending Telegram sign-in store to a reservation: a place was reserved, every place is taken, or the account to
/// renew already has a sign-in reserved or waiting.
/// </summary>
public enum TelegramSignInReservation
{
    Reserved = 0,
    Full = 1,
    AccountBusy = 2,
}
