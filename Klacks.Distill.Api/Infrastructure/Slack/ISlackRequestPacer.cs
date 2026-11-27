// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Spaces Slack calls per account and method, and performs every wait of the Slack client, so a test can replace all waiting.
/// </summary>
public interface ISlackRequestPacer
{
    /// <summary>
    /// Waits until the account may call the method again.
    /// </summary>
    Task WaitTurnAsync(Guid accountId, string method, CancellationToken cancellationToken);

    /// <summary>
    /// Waits the given time (used once for a short <c>Retry-After</c>).
    /// </summary>
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}
