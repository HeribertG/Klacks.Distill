// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// The in-memory process-wide flood wait for Telegram sign-ins. The gate is open again at the end of the wait; a later wait never
/// shortens an earlier one; a wait without seconds counts as <see cref="TelegramDefaults.DefaultFloodWaitSeconds"/>. Singleton.
/// </summary>
public sealed class TelegramSignInFloodGate : ITelegramSignInFloodGate
{
    private readonly Lock _gate = new();
    private DateTime? _closedUntil;

    public DateTime? ClosedUntil(DateTime nowUtc)
    {
        lock (_gate)
        {
            return _closedUntil is { } until && until > nowUtc ? until : null;
        }
    }

    public void Close(DateTime nowUtc, int? waitSeconds)
    {
        var until = nowUtc.AddSeconds(waitSeconds ?? TelegramDefaults.DefaultFloodWaitSeconds);
        lock (_gate)
        {
            if (_closedUntil is not { } existing || existing < until)
            {
                _closedUntil = until;
            }
        }
    }
}
