// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.Telegram;

/// <summary>
/// In-memory flood waits per account (design 3.6). The gate is open again at the end of the wait; a later wait never shortens an
/// earlier one. Singleton.
/// </summary>
public sealed class TelegramFloodGate : ITelegramFloodGate
{
    private readonly ConcurrentDictionary<Guid, DateTime> _closedUntil = new();

    public DateTime? ClosedUntil(Guid accountId, DateTime nowUtc) =>
        _closedUntil.TryGetValue(accountId, out var until) && until > nowUtc ? until : null;

    public void Close(Guid accountId, DateTime untilUtc) =>
        _closedUntil.AddOrUpdate(accountId, untilUtc, (_, existing) => existing > untilUtc ? existing : untilUtc);
}
