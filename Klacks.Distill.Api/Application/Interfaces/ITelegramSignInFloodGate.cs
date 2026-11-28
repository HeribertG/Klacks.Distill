// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// One process-wide flood wait for Telegram sign-ins (plan 1g1, Amendment O, M-6): a flood wait Telegram answers to any sign-in call
/// closes it, and while it is closed no new sign-in starts (neither for a new account nor for a renewal), so Telegram is not asked
/// again before the wait has passed. In memory only; lost on restart.
/// </summary>
public interface ITelegramSignInFloodGate
{
    /// <returns>The end of the wait when it is still running, else null</returns>
    DateTime? ClosedUntil(DateTime nowUtc);

    /// <param name="nowUtc">Now</param>
    /// <param name="waitSeconds">The wait Telegram asked for; the library's retry threshold when Telegram named none</param>
    void Close(DateTime nowUtc, int? waitSeconds);
}
