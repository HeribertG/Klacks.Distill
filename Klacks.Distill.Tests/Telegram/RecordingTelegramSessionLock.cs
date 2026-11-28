// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Telegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// The real session lock that also writes "acquired" and "released" into a shared event list, so a test can order the release of the
/// lock against other events (for example a connection being disposed).
/// </summary>
/// <param name="events">The shared, ordered event list</param>
internal sealed class RecordingTelegramSessionLock(List<string> events) : ITelegramSessionLock
{
    internal const string Acquired = "acquired";
    internal const string Released = "released";

    private readonly TelegramSessionLock _inner = new();

    public async Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var lease = await _inner.AcquireAsync(accountId, cancellationToken);
        events.Add(Acquired);
        return new RecordingLease(lease, events);
    }

    private sealed class RecordingLease(IDisposable inner, List<string> events) : IDisposable
    {
        public void Dispose()
        {
            events.Add(Released);
            inner.Dispose();
        }
    }
}
