// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

/// <summary>
/// What became of a Telegram sign-in after a step: <see cref="Waiting"/> when the store still holds it (the same id can be used again),
/// <see cref="Ended"/> when it no longer exists on the server.
/// </summary>
public enum TelegramSignInState
{
    Waiting = 0,
    Ended = 1,
}
