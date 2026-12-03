// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The cooldown of the owner's test message, kept in memory for the whole process (register it as a singleton): a test message may
/// go out only once per <see cref="OwnerNotificationRules.TestCooldownSeconds"/> seconds, however many requests ask for it. The
/// cooldown is measured on the monotonic timestamp of the time provider, so a wall clock that is set back or forward changes nothing.
/// </summary>
/// <param name="timeProvider">Gives the monotonic timestamp the cooldown is measured on</param>
public sealed class OwnerNotificationTestGate(TimeProvider timeProvider)
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(OwnerNotificationRules.TestCooldownSeconds);

    private readonly Lock _lock = new();
    private long? _lastTimestamp;

    /// <summary>
    /// Takes the cooldown slot when it is free; returns false while the last test message is younger than the cooldown.
    /// </summary>
    public bool TryEnter()
    {
        lock (_lock)
        {
            if (Remaining() > TimeSpan.Zero)
            {
                return false;
            }

            _lastTimestamp = timeProvider.GetTimestamp();
            return true;
        }
    }

    /// <summary>
    /// How long the slot stays taken, zero when it is free. Reading it never takes the slot.
    /// </summary>
    public TimeSpan RemainingCooldown()
    {
        lock (_lock)
        {
            return Remaining();
        }
    }

    private TimeSpan Remaining() =>
        _lastTimestamp is { } last ? Max(Cooldown - timeProvider.GetElapsedTime(last), TimeSpan.Zero) : TimeSpan.Zero;

    private static TimeSpan Max(TimeSpan left, TimeSpan right) => left > right ? left : right;
}
