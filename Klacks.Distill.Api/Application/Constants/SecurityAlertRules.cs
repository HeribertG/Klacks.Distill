// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The numbers of the security alerts (delivery L10). A row of the sign-in log is an alert only while it is younger than
/// <see cref="MaxAgeHours"/> hours: older rows (the log of the first start, a time without a recipient) are never sent late. Within
/// <see cref="WindowMinutes"/> minutes at most <see cref="MaxChangeAlertsPerWindow"/> sign-ins and changes and at most
/// <see cref="MaxLockAlertsPerWindow"/> locks are reported; the last message a limit allows sums up all that wait. The ledger key is
/// <see cref="KeyPrefix"/>, the group (<see cref="KeyChange"/> or <see cref="KeyLock"/>) and the id of the log row. A message that
/// certainly did not leave is tried again after <see cref="RetryMinutes"/> minutes; the time in a message has the format
/// <see cref="TimeFormat"/>. The alerts of the recovery way (<see cref="KeyAnnounce"/>: an announced change, a new passkey, a sign-in with
/// a recovery code) have a group of their own whose limit <see cref="MaxAnnounceAlertsPerWindow"/> is never reached (one announcement
/// per kind and target, at most 20 passkeys, ten codes), so none of them is ever folded into a summary by a flood of other changes; the
/// date an announced change takes effect has the format <see cref="EffectiveFormat"/>.
/// </summary>
public static class SecurityAlertRules
{
    public const int MaxAgeHours = 6;
    public const int WindowMinutes = 60;
    public const int MaxChangeAlertsPerWindow = 5;
    public const int MaxLockAlertsPerWindow = 2;
    public const int RetryMinutes = 2;

    public const string KeyPrefix = "security";
    public const string KeyChange = "change";
    public const string KeyLock = "lock";
    public const string KeyRecipient = "recipient";
    public const string KeyAnnounce = "announce";
    public const int MaxAnnounceAlertsPerWindow = 64;
    public const string EffectiveFormat = "yyyy-MM-dd HH:mm";
    public const string TimeFormat = "HH:mm";

    public const int RecipientWarningSeconds = 30;
    public const int MaxRecipientAlertsPerWindow = 20;
    public const int MaxRecipientRetryWaitSeconds = 5;
}
