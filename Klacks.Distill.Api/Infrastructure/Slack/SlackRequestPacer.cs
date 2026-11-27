// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Slack;

/// <summary>
/// Gives every account and Slack method its own turn: <c>auth.test</c> is not spaced, <c>search.messages</c> (Tier 2) waits 3.5 s
/// between calls, every other method 1.2 s (Slack recommends designing for one request per second per method). A turn is reserved
/// under a lock and waited for outside it. Registered as a singleton.
/// </summary>
/// <param name="timeProvider">The clock the turns are measured with and the waits run on</param>
public sealed class SlackRequestPacer(TimeProvider timeProvider) : ISlackRequestPacer
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(Guid AccountId, string Method), DateTimeOffset> _nextTurn = [];

    public async Task WaitTurnAsync(Guid accountId, string method, CancellationToken cancellationToken)
    {
        var wait = ReserveTurn(accountId, method);
        if (wait > TimeSpan.Zero)
        {
            await Task.Delay(wait, timeProvider, cancellationToken);
        }
    }

    public Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken) =>
        delay > TimeSpan.Zero ? Task.Delay(delay, timeProvider, cancellationToken) : Task.CompletedTask;

    internal TimeSpan ReserveTurn(Guid accountId, string method)
    {
        var spacing = SpacingOf(method);
        if (spacing == TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        lock (_gate)
        {
            var now = timeProvider.GetUtcNow();
            var key = (accountId, method);
            var start = _nextTurn.TryGetValue(key, out var next) && next > now ? next : now;
            _nextTurn[key] = start + spacing;
            return start - now;
        }
    }

    private static TimeSpan SpacingOf(string method) => method switch
    {
        SlackApiMethods.AuthTest => TimeSpan.Zero,
        SlackApiMethods.SearchMessages => TimeSpan.FromMilliseconds(SlackApiConstants.SearchSpacingMilliseconds),
        _ => TimeSpan.FromMilliseconds(SlackApiConstants.StandardSpacingMilliseconds),
    };
}
