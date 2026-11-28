// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Telegram;

namespace Klacks.Distill.Tests.Telegram;

/// <summary>
/// The real session lock that first runs an action of the test (for example removing or disabling the account), so a test can change
/// the account deterministically while the pass "waits" for the lock, after the chat pass's own checks and before the reader reads the
/// account again.
/// </summary>
/// <param name="beforeAcquire">Runs once, right before the first acquire</param>
internal sealed class ActingTelegramSessionLock(Func<Task> beforeAcquire) : ITelegramSessionLock
{
    private Func<Task>? _action = beforeAcquire;

    internal TelegramSessionLock Inner { get; } = new();

    public async Task<IDisposable> AcquireAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _action, null) is { } action)
        {
            await action();
        }

        return await Inner.AcquireAsync(accountId, cancellationToken);
    }
}
