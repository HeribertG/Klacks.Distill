// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The cooldown of the owner's test message, kept in memory for the whole process (register it as a singleton): a test message may
/// go out only once per <see cref="OwnerNotificationRules.TestCooldownSeconds"/> seconds, however many requests ask for it.
/// </summary>
public sealed class OwnerNotificationTestGate
{
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(OwnerNotificationRules.TestCooldownSeconds);

    private readonly Lock _lock = new();
    private DateTime? _lastUtc;

    /// <summary>
    /// Takes the cooldown slot when it is free; returns false while the last test message is younger than the cooldown.
    /// </summary>
    /// <param name="nowUtc">The current instant</param>
    public bool TryEnter(DateTime nowUtc)
    {
        lock (_lock)
        {
            if (_lastUtc is { } last && nowUtc < last + Cooldown)
            {
                return false;
            }

            _lastUtc = nowUtc;
            return true;
        }
    }
}
