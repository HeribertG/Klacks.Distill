// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one rule set of a brake counter (login design §7.2), free of storage and clock. A counter is locked while its lock end lies
/// after the moment (an end equal to the moment counts as over). A failure on an unlocked counter starts a new window when the old one
/// ran out, counts, and locks the counter when it reaches the limit; a lock restarts the count. An escalating counter that has locked
/// before (lock level above zero) locks again at once with every further failure, each lock twice as long as the one before and never
/// longer than the policy's maximum; its level survives the end of a lock and of the window, and only a success (the row is removed) or
/// a reset lowers it.
/// </summary>
public static class AuthThrottleRules
{
    /// <param name="entry">The stored counter, or null when there is none</param>
    /// <param name="nowUtc">The moment of the attempt</param>
    /// <returns>The time until the lock ends, or null when the counter is not locked</returns>
    public static TimeSpan? RemainingLock(AuthThrottleEntry? entry, DateTime nowUtc) =>
        entry?.LockedUntilUtc is { } until && until > nowUtc ? until - nowUtc : null;

    /// <summary>Counts one failure on a counter that is not locked at <paramref name="nowUtc"/>.</summary>
    /// <param name="entry">The counter; changed in place</param>
    /// <param name="policy">Its rule</param>
    /// <param name="nowUtc">The moment of the attempt</param>
    /// <returns>True when this failure locked the counter</returns>
    public static bool CountFailure(AuthThrottleEntry entry, AuthThrottlePolicy policy, DateTime nowUtc)
    {
        if (policy.Escalates && entry.LockLevel > 0)
        {
            Lock(entry, policy, nowUtc);
            return true;
        }

        if (entry.Failures == 0 || nowUtc - entry.WindowStartUtc >= policy.Window)
        {
            entry.Failures = 0;
            entry.WindowStartUtc = nowUtc;
        }

        entry.Failures++;
        if (entry.Failures < policy.MaxFailures)
        {
            return false;
        }

        Lock(entry, policy, nowUtc);
        return true;
    }

    /// <param name="policy">The rule of the counter</param>
    /// <param name="lockLevel">How often the counter has locked before this lock</param>
    public static TimeSpan LockDuration(AuthThrottlePolicy policy, int lockLevel)
    {
        if (!policy.Escalates)
        {
            return policy.Lock;
        }

        var duration = policy.Lock;
        for (var level = 0; level < lockLevel && duration < policy.MaxLock; level++)
        {
            duration += duration;
        }

        return duration < policy.MaxLock ? duration : policy.MaxLock;
    }

    private static void Lock(AuthThrottleEntry entry, AuthThrottlePolicy policy, DateTime nowUtc)
    {
        var duration = LockDuration(policy, entry.LockLevel);
        entry.LockedUntilUtc = nowUtc + duration;
        if (policy.Escalates && (entry.LockLevel == 0 || duration < policy.MaxLock))
        {
            entry.LockLevel++;
        }

        entry.Failures = 0;
        entry.WindowStartUtc = nowUtc;
    }
}
