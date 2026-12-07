// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The reviewed table of services Distill recognises in mail (design D9/D10): code constants, changed only through a code and
/// security review. GitHub, Facebook, Instagram, LinkedIn and Reddit. A table change applies to new mail only; a reference keeps the
/// verdict it got. meta.com is not entered: a Meta account mail is neither "Facebook" nor "Instagram", a label would be wrong.
/// e.linkedin.com could not be resolved (SERVFAIL on 2026-11-29), so its policy is entered non-enforcing and a dmarc=fail there never
/// warns; the parent policy of linkedin.com applies to every other sub-domain. The sender lists of the four social services are empty
/// until the owner's genuine mails confirm them. Look-alikes: IDNA maps full-width letters (for example "ｇｉｔｈｕｂ.com") to their
/// ASCII form, so such a From domain may count as claiming the service. It can at most get the warning, never the label: the label
/// needs the provider's DMARC or DKIM pass for the real domain, which no one but the service can earn.
/// </summary>
public static class KnownServices
{
    public const string GitHubKey = "github";
    public const string GitHubDomain = "github.com";
    public const string FacebookKey = "facebook";
    public const string FacebookMailDomain = "facebookmail.com";
    public const string FacebookDomain = "facebook.com";
    public const string InstagramKey = "instagram";
    public const string InstagramDomain = "instagram.com";
    public const string InstagramMailDomain = "mail.instagram.com";
    public const string LinkedInKey = "linkedin";
    public const string LinkedInDomain = "linkedin.com";
    public const string LinkedInMarketingDomain = "e.linkedin.com";
    public const string RedditKey = "reddit";
    public const string RedditMailDomain = "redditmail.com";
    public const string RedditDomain = "reddit.com";

    private const string GitHubDisplayName = "GitHub";
    private const string FacebookDisplayName = "Facebook";
    private const string InstagramDisplayName = "Instagram";
    private const string LinkedInDisplayName = "LinkedIn";
    private const string RedditDisplayName = "Reddit";
    private const string GitHubNotificationSender = "notifications@github.com";
    private const string GitHubPolicySource = "DNS TXT _dmarc.github.com: v=DMARC1; p=quarantine; sp=reject; pct=100";
    private const string GitHubSendersSource = "https://docs.github.com/en/subscriptions-and-notifications/reference/email-notification-headers";
    private const string FacebookMailPolicySource = "DNS TXT _dmarc.facebookmail.com: v=DMARC1; p=reject; rua=…; pct=100 (sp derived per RFC 7489 6.3)";
    private const string FacebookPolicySource = "DNS TXT _dmarc.facebook.com: v=DMARC1; p=reject; rua=…; pct=100 (sp derived per RFC 7489 6.3)";
    private const string InstagramPolicySource = "DNS TXT _dmarc.instagram.com: v=DMARC1; p=reject; rua=…; pct=100 (sp derived per RFC 7489 6.3)";
    private const string InstagramMailPolicySource = "DNS TXT _dmarc.mail.instagram.com: v=DMARC1; p=reject; rua=…; pct=100 (own record; sp derived per RFC 7489 6.3)";
    private const string LinkedInPolicySource = "DNS TXT _dmarc.linkedin.com: v=DMARC1; p=reject; rua=…; ruf=… (sp and pct derived per RFC 7489 6.3)";
    private const string LinkedInMarketingPolicySource = "DNS TXT _dmarc.e.linkedin.com: unresolved (SERVFAIL 2026-11-29, twice); entered non-enforcing so a dmarc=fail never warns";
    private const string RedditMailPolicySource = "DNS TXT _dmarc.redditmail.com: v=DMARC1; p=reject; fo=1; ruf=…; rua=… (sp and pct derived per RFC 7489 6.3)";
    private const string RedditPolicySource = "DNS TXT _dmarc.reddit.com: v=DMARC1; p=reject; fo=1; ruf=…; rua=… (sp and pct derived per RFC 7489 6.3)";
    private const string SocialSendersSource = "no official sender list found (web, 2026-11-29); filled from the owner's genuine mails in the supervised check";
    private const int CheckedYear = 2026;
    private const int CheckedMonth = 11;
    private const int CheckedDay = 28;
    private const int SocialServicesCheckedDay = 29;

    private static readonly DateOnly GitHubCheckedOn = new(CheckedYear, CheckedMonth, CheckedDay);
    private static readonly DateOnly SocialServicesCheckedOn = new(CheckedYear, CheckedMonth, SocialServicesCheckedDay);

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
        new(
            FacebookKey,
            FacebookDisplayName,
            [FacebookMailDomain, FacebookDomain],
            [Reject(FacebookMailDomain, FacebookMailPolicySource, SocialServicesCheckedOn), Reject(FacebookDomain, FacebookPolicySource, SocialServicesCheckedOn)],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn),
        new(
            InstagramKey,
            InstagramDisplayName,
            [InstagramDomain],
            [Reject(InstagramDomain, InstagramPolicySource, SocialServicesCheckedOn), Reject(InstagramMailDomain, InstagramMailPolicySource, SocialServicesCheckedOn)],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn),
        new(
            LinkedInKey,
            LinkedInDisplayName,
            [LinkedInDomain],
            [
                Reject(LinkedInDomain, LinkedInPolicySource, SocialServicesCheckedOn),
                new EnforcingDmarcPolicy(
                    LinkedInMarketingDomain, AuthenticationResultsTokens.None, AuthenticationResultsTokens.None,
                    AuthenticationResultsTokens.FullPercent, SocialServicesCheckedOn, LinkedInMarketingPolicySource),
            ],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn),
        new(
            RedditKey,
            RedditDisplayName,
            [RedditMailDomain, RedditDomain],
            [Reject(RedditMailDomain, RedditMailPolicySource, SocialServicesCheckedOn), Reject(RedditDomain, RedditPolicySource, SocialServicesCheckedOn)],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn),
    ];

    public static KnownService? ByKey(string? key) =>
        key is null ? null : All.FirstOrDefault(service => string.Equals(service.Key, key, StringComparison.Ordinal));

    private static EnforcingDmarcPolicy Reject(string domain, string source, DateOnly checkedOn) => new(
        domain, AuthenticationResultsTokens.RejectPolicy, AuthenticationResultsTokens.RejectPolicy,
        AuthenticationResultsTokens.FullPercent, checkedOn, source);

    private static EnforcingDmarcPolicy Quarantine(string domain, string source, DateOnly checkedOn) => new(
        domain, AuthenticationResultsTokens.QuarantinePolicy, AuthenticationResultsTokens.QuarantinePolicy,
        AuthenticationResultsTokens.FullPercent, checkedOn, source);
}
