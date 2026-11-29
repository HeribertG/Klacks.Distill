// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The reviewed table of services Distill recognises in mail (design D9/D10): code constants, changed only through a code and
/// security review. GitHub only in this stage. A table change applies to new mail only; a reference keeps the verdict it got.
/// Look-alikes: IDNA maps full-width letters (for example "ｇｉｔｈｕｂ.com") to their ASCII form, so such a From domain may count as
/// claiming the service. It can at most get the warning, never the label: the label needs the provider's DMARC or DKIM pass for the
/// real domain, which no one but the service can earn.
/// </summary>
public static class KnownServices
{
    public const string GitHubKey = "github";
    public const string GitHubDomain = "github.com";

    private const string GitHubDisplayName = "GitHub";
    private const string GitHubNotificationSender = "notifications@github.com";
    private const string GitHubPolicySource = "DNS TXT _dmarc.github.com: v=DMARC1; p=quarantine; sp=reject; pct=100";
    private const string GitHubSendersSource = "https://docs.github.com/en/subscriptions-and-notifications/reference/email-notification-headers";
    private const int CheckedYear = 2026;
    private const int CheckedMonth = 11;
    private const int CheckedDay = 28;

    private static readonly DateOnly GitHubCheckedOn = new(CheckedYear, CheckedMonth, CheckedDay);

    public static IReadOnlyList<KnownService> All { get; } =
    [
        new(
            GitHubKey,
            GitHubDisplayName,
            [GitHubDomain],
            [
                new EnforcingDmarcPolicy(
                    GitHubDomain, AuthenticationResultsTokens.QuarantinePolicy, AuthenticationResultsTokens.RejectPolicy,
                    AuthenticationResultsTokens.FullPercent, GitHubCheckedOn, GitHubPolicySource),
            ],
            [GitHubNotificationSender],
            GitHubSendersSource,
            GitHubCheckedOn),
    ];

    public static KnownService? ByKey(string? key) =>
        key is null ? null : All.FirstOrDefault(service => string.Equals(service.Key, key, StringComparison.Ordinal));
}
