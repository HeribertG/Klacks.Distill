// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.OwnerNotifications;

/// <summary>
/// The ledger key of a security alert: <c>security:lock:</c>, <c>security:recipient:</c> (a replaced or removed notification recipient)
/// or <c>security:change:</c> and the id of the row of the sign-in log, ids and lower-case letters only. The group in the key lets the
/// limits of locks, of recipient changes and of the other changes be counted apart.
/// </summary>
public static class SecurityAlertKey
{
    public static string LockPrefix { get; } = Prefix(SecurityAlertRules.KeyLock);

    public static string ChangePrefix { get; } = Prefix(SecurityAlertRules.KeyChange);

    public static string RecipientPrefix { get; } = Prefix(SecurityAlertRules.KeyRecipient);

    /// <param name="row">The row of the sign-in log</param>
    public static string For(SignInEvent row) =>
        (SecurityAlertTriggers.IsLock(row.Kind) ? LockPrefix
            : SecurityAlertTriggers.IsRecipientChange(row.Kind) ? RecipientPrefix
            : ChangePrefix) + row.Id.ToString(OwnerNotificationRules.KeyGuidFormat);

    /// <summary>The group prefix of a key (lock, recipient or change).</summary>
    /// <param name="key">A ledger key of a security alert</param>
    public static string GroupOf(string key) =>
        key.StartsWith(LockPrefix, StringComparison.Ordinal) ? LockPrefix
        : key.StartsWith(RecipientPrefix, StringComparison.Ordinal) ? RecipientPrefix
        : ChangePrefix;

    /// <summary>How many messages of the group a key belongs to may go per window.</summary>
    /// <param name="groupPrefix">The prefix <see cref="GroupOf"/> returned</param>
    public static int LimitOf(string groupPrefix) =>
        groupPrefix == LockPrefix ? SecurityAlertRules.MaxLockAlertsPerWindow
        : groupPrefix == RecipientPrefix ? SecurityAlertRules.MaxRecipientAlertsPerWindow
        : SecurityAlertRules.MaxChangeAlertsPerWindow;

    /// <param name="key">A ledger key of a security alert</param>
    /// <param name="id">The id of the row of the sign-in log</param>
    public static bool TryReadId(string key, out Guid id)
    {
        var prefix = key.StartsWith(LockPrefix, StringComparison.Ordinal) ? LockPrefix
            : key.StartsWith(RecipientPrefix, StringComparison.Ordinal) ? RecipientPrefix
            : key.StartsWith(ChangePrefix, StringComparison.Ordinal) ? ChangePrefix
            : null;
        id = Guid.Empty;
        return prefix is not null && Guid.TryParseExact(key[prefix.Length..], OwnerNotificationRules.KeyGuidFormat, out id);
    }

    /// <param name="key">A ledger key of a security alert</param>
    public static bool IsLock(string key) => key.StartsWith(LockPrefix, StringComparison.Ordinal);

    private static string Prefix(string group) =>
        SecurityAlertRules.KeyPrefix + OwnerNotificationRules.KeySeparator + group + OwnerNotificationRules.KeySeparator;
}
