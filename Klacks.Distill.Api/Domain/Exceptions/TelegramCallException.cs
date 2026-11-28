// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Exceptions;

/// <summary>
/// A Telegram call failed with a known kind (<see cref="TelegramErrorKind"/>) and, for a flood wait, the seconds Telegram asked to wait.
/// The message is fixed and names the kind only: no Telegram text, no input, no peer.
/// </summary>
/// <param name="kind">Distill's name for the failure</param>
/// <param name="retryAfterSeconds">The wait of a flood error, else null</param>
public sealed class TelegramCallException(TelegramErrorKind kind, int? retryAfterSeconds = null)
    : Exception($"Telegram call failed: {kind}")
{
    public TelegramErrorKind Kind { get; } = kind;

    public int? RetryAfterSeconds { get; } = retryAfterSeconds;
}
