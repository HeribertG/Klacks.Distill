// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Security.Cryptography;
using Klacks.Distill.Api.Domain.Exceptions;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The numbers and code lists of the owner notifications: quiet hours from <see cref="QuietStartHour"/> until
/// <see cref="QuietEndHour"/> (local time of the installation), at most one message per <see cref="MinHoursBetweenMessages"/> hours,
/// a fetch failure is reported after <see cref="FetchFailureHours"/> hours or <see cref="FetchFailureIntervalFactor"/> polling intervals,
/// whichever is longer, a deadline counts from today until
/// <see cref="DeadlineLookaheadDays"/> day(s) ahead, and the shape of the event keys (ids and dates only).
/// <see cref="FetchFailureIgnoredErrors"/> lists the account error codes that are no fetch failure, <see cref="SignInLostErrorTypeNames"/>
/// the exception type names a pass writes when the stored credential is refused or unreadable, and <see cref="FetchEvidenceMaxAgeMinutes"/>
/// how old the last read of a pass-read account may be for its error to count as a current fetch failure (at least that many minutes, and
/// at least <see cref="FetchEvidenceIntervalFactor"/> polling intervals plus <see cref="FetchEvidenceMarginMinutes"/> minutes). The service ticks every
/// <see cref="TickSeconds"/> seconds and cuts a tick after <see cref="TickTimeLimitSeconds"/>; a failed delivery that may be tried
/// again waits <see cref="RetryMinutes"/> minutes (a flood wait of the bot service counts instead when it is longer, up to
/// <see cref="MaxRetryAfterSeconds"/> seconds), a refused one <see cref="RefusedRetryMinutes"/> minutes; the owner's test message
/// may be sent once per <see cref="TestCooldownSeconds"/> seconds. A pairing code lives <see cref="PairingMinutes"/> minutes and has
/// <see cref="PairingCodeBytes"/> random bytes; a message may be dated <see cref="PairingClockSkewSeconds"/> seconds before the
/// pairing began; a chat is shown by its last <see cref="ChatIdEndingDigits"/> digits only.
/// </summary>
public static class OwnerNotificationRules
{
    public const int QuietStartHour = 22;
    public const int QuietEndHour = 7;
    public const int MinHoursBetweenMessages = 2;

    public const int FetchFailureHours = 3;
    public const int FetchEvidenceMaxAgeMinutes = 45;
    public const int FetchFailureIntervalFactor = 2;
    public const int FetchEvidenceIntervalFactor = 2;
    public const int FetchEvidenceMarginMinutes = 15;
    public const int DeadlineLookaheadDays = 1;
    public const int EventRetentionDays = 30;

    public const int TickSeconds = 60;
    public const int TickTimeLimitSeconds = 30;
    public const int RetryMinutes = 10;
    public const int RefusedRetryMinutes = 60;
    public const int MaxRetryAfterSeconds = 3600;
    public const int TestCooldownSeconds = 60;

    public const int PairingMinutes = 10;
    public const int PairingCodeBytes = 16;
    public const int PairingClockSkewSeconds = 60;
    public const int ChatIdEndingDigits = 4;

    public const string QuietHoursFormat = "{0:00}:00-{1:00}:00";
    public const string PairingDeepLinkFormat = "https://t.me/{0}?start={1}";

    public const string KeyDeadline = "deadline";
    public const string KeySignIn = "signin";
    public const string KeyBudget = "budget";
    public const string KeyFetch = "fetch";
    public const string PassSubject = "pass";
    public const string KeySeparator = ":";
    public const string KeyDateFormat = "yyyyMMdd";
    public const string KeyGuidFormat = "N";

    public const string DashboardPath = "/dashboard";
    public const string CancelChangesPath = "/cancel-changes";
    public const char UrlPathSeparator = '/';
    public const string LineSeparator = "\n";

    public static readonly IReadOnlySet<string> FetchFailureIgnoredErrors = new[]
    {
        SourceAccountErrors.SignInRequired,
        SourceAccountErrors.TelegramListIncomplete,
        SourceAccountErrors.PrimaryDeviceIdle,
        SourceAccountErrors.SlackMissingScope,
        SourceAccountErrors.SlackSearchUnavailable,
        SourceAccountErrors.SlackRateLimited,
        SourceAccountErrors.TelegramTimeLimit,
        SourceAccountErrors.MastodonTimeLimit,
        SourceAccountErrors.HackerNewsTimeLimit,
        SourceAccountErrors.DiscourseTimeLimit,
        SourceAccountErrors.MisskeyTimeLimit,
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly IReadOnlySet<string> SignInLostErrorTypeNames = new[]
    {
        nameof(MailboxLoginRejectedException),
        nameof(CryptographicException),
    }.ToFrozenSet(StringComparer.Ordinal);
}
