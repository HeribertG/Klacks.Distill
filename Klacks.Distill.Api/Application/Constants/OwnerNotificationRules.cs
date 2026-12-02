// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Security.Cryptography;
using Klacks.Distill.Api.Domain.Exceptions;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The numbers and code lists of the owner notifications: quiet hours from <see cref="QuietStartHour"/> until
/// <see cref="QuietEndHour"/> (local time of the installation), at most one message per <see cref="MinHoursBetweenMessages"/> hours,
/// a fetch failure is reported after <see cref="FetchFailureHours"/> hours, a deadline counts from today until
/// <see cref="DeadlineLookaheadDays"/> day(s) ahead, and the shape of the event keys (ids and dates only).
/// <see cref="FetchFailureIgnoredErrors"/> lists the account error codes that are no fetch failure, <see cref="SignInLostErrorTypeNames"/>
/// the exception type names a pass writes when the stored credential is refused or unreadable, and <see cref="FetchEvidenceMaxAgeMinutes"/>
/// how old the last read of a pass-read account may be for its error to count as a current fetch failure.
/// </summary>
public static class OwnerNotificationRules
{
    public const int QuietStartHour = 22;
    public const int QuietEndHour = 7;
    public const int MinHoursBetweenMessages = 2;

    public const int FetchFailureHours = 3;
    public const int FetchEvidenceMaxAgeMinutes = 45;
    public const int DeadlineLookaheadDays = 1;
    public const int EventRetentionDays = 30;

    public const string KeyDeadline = "deadline";
    public const string KeySignIn = "signin";
    public const string KeyBudget = "budget";
    public const string KeyFetch = "fetch";
    public const string PassSubject = "pass";
    public const string KeySeparator = ":";
    public const string KeyDateFormat = "yyyyMMdd";
    public const string KeyGuidFormat = "N";

    public const string DashboardPath = "/dashboard";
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
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly IReadOnlySet<string> SignInLostErrorTypeNames = new[]
    {
        nameof(MailboxLoginRejectedException),
        nameof(CryptographicException),
    }.ToFrozenSet(StringComparer.Ordinal);
}
