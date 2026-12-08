// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The reviewed table of services Distill recognises in mail (design D9/D10): code constants, changed only through a code and
/// security review. Twelve services: GitHub, Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest,
/// Tumblr and Teams. A table change applies to new mail only; a reference keeps the verdict it got. meta.com is not entered: a Meta
/// account mail is neither "Facebook" nor "Instagram", a label would be wrong. e.linkedin.com could not be resolved (SERVFAIL on
/// 2026-11-29), so its policy is entered non-enforcing and a dmarc=fail there never warns; the parent policy of linkedin.com applies
/// to every other sub-domain. Teams is only teams.mail.microsoft: mail.microsoft is shared by several Microsoft services, a "Teams"
/// label on all of it would be wrong. Tumblr's policy is quarantine, which enforces like reject. The sender lists of the four social
/// services are empty until the owner's genuine mails confirm them; for the seven services added on 2026-12-07 no sender list was
/// researched at all (their proving domains come from DNS only), so their lists are empty too. Each service has a fixed https entry
/// page, checked with curl on 2026-12-08: Facebook could not be verified with curl (400 to bots) and Quora redirects by country.
/// Look-alikes: IDNA maps full-width letters (for example "ｇｉｔｈｕｂ.com") to their ASCII form, so such a From domain may count as
/// claiming the service. It can at most get the warning, never the label: the label needs the provider's DMARC or DKIM pass for the
/// real domain, which no one but the service can earn.
/// </summary>
public static class KnownServices
{
    public const string GitHubKey = "github";
    public const string GitHubDomain = "github.com";
    public const string GitHubEntryUrl = "https://github.com/notifications";
    public const string FacebookKey = "facebook";
    public const string FacebookMailDomain = "facebookmail.com";
    public const string FacebookDomain = "facebook.com";
    public const string FacebookEntryUrl = "https://www.facebook.com/";
    public const string InstagramKey = "instagram";
    public const string InstagramDomain = "instagram.com";
    public const string InstagramMailDomain = "mail.instagram.com";
    public const string InstagramEntryUrl = "https://www.instagram.com/";
    public const string LinkedInKey = "linkedin";
    public const string LinkedInDomain = "linkedin.com";
    public const string LinkedInMarketingDomain = "e.linkedin.com";
    public const string LinkedInEntryUrl = "https://www.linkedin.com/feed/";
    public const string RedditKey = "reddit";
    public const string RedditMailDomain = "redditmail.com";
    public const string RedditDomain = "reddit.com";
    public const string RedditEntryUrl = "https://www.reddit.com/";
    public const string DiscordKey = "discord";
    public const string DiscordDomain = "discord.com";
    public const string DiscordAppDomain = "discordapp.com";
    public const string DiscordEntryUrl = "https://discord.com/channels/@me";
    public const string TikTokKey = "tiktok";
    public const string TikTokDomain = "tiktok.com";
    public const string TikTokAccountDomain = "account.tiktok.com";
    public const string TikTokEntryUrl = "https://www.tiktok.com/";
    public const string SnapchatKey = "snapchat";
    public const string SnapchatDomain = "snapchat.com";
    public const string SnapchatEntryUrl = "https://www.snapchat.com/web";
    public const string QuoraKey = "quora";
    public const string QuoraDomain = "quora.com";
    public const string QuoraEntryUrl = "https://www.quora.com/";
    public const string PinterestKey = "pinterest";
    public const string PinterestDomain = "pinterest.com";
    public const string PinterestEntryUrl = "https://www.pinterest.com/";
    public const string TumblrKey = "tumblr";
    public const string TumblrDomain = "tumblr.com";
    public const string TumblrEntryUrl = "https://www.tumblr.com/dashboard";
    public const string TeamsKey = "teams";
    public const string TeamsDomain = "teams.mail.microsoft";
    public const string TeamsEntryUrl = "https://teams.microsoft.com/";

    private const string GitHubDisplayName = "GitHub";
    private const string FacebookDisplayName = "Facebook";
    private const string InstagramDisplayName = "Instagram";
    private const string LinkedInDisplayName = "LinkedIn";
    private const string RedditDisplayName = "Reddit";
    private const string DiscordDisplayName = "Discord";
    private const string TikTokDisplayName = "TikTok";
    private const string SnapchatDisplayName = "Snapchat";
    private const string QuoraDisplayName = "Quora";
    private const string PinterestDisplayName = "Pinterest";
    private const string TumblrDisplayName = "Tumblr";
    private const string TeamsDisplayName = "Teams";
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
    private const string DiscordPolicySource = "DNS TXT _dmarc.discord.com: v=DMARC1; p=reject; rua=… (sp and pct derived per RFC 7489 6.3)";
    private const string DiscordAppPolicySource = "DNS TXT _dmarc.discordapp.com: v=DMARC1; p=reject; rua=… (sp and pct derived per RFC 7489 6.3)";
    private const string TikTokPolicySource = "DNS TXT _dmarc.tiktok.com: v=DMARC1; p=reject; pct=100 (sp derived per RFC 7489 6.3)";
    private const string TikTokAccountPolicySource = "DNS TXT _dmarc.account.tiktok.com: v=DMARC1; p=reject; pct=100; rua=… (own record; sp derived per RFC 7489 6.3)";
    private const string SnapchatPolicySource = "DNS TXT _dmarc.snapchat.com: v=DMARC1; p=reject; rua=…; rf=afrf; pct=100; ri=86400 (sp derived per RFC 7489 6.3)";
    private const string QuoraPolicySource = "DNS TXT _dmarc.quora.com: v=DMARC1; p=reject; rua=… (sp and pct derived per RFC 7489 6.3)";
    private const string PinterestPolicySource = "DNS TXT _dmarc.pinterest.com: v=DMARC1; p=reject; fo=1; pct=100; rua=…; ruf=… (sp derived per RFC 7489 6.3)";
    private const string TumblrPolicySource = "DNS TXT _dmarc.tumblr.com: v=DMARC1; p=quarantine; rua=… (sp and pct derived per RFC 7489 6.3)";
    private const string TeamsPolicySource = "DNS TXT _dmarc.teams.mail.microsoft: v=DMARC1; p=reject; pct=100; rua=…; ruf=…; fo=1 (sp derived per RFC 7489 6.3)";
    private const string SocialSendersSource = "no official sender list found (web, 2026-11-29); filled from the owner's genuine mails in the supervised check";
    private const string UnresearchedSendersSource = "sender list not researched (2026-12-07); proving domains from DNS only";
    private const int CheckedYear = 2026;
    private const int CheckedMonth = 11;
    private const int CheckedDay = 28;
    private const int SocialServicesCheckedDay = 29;
    private const int DnsOnlyServicesCheckedMonth = 12;
    private const int DnsOnlyServicesCheckedDay = 7;

    private static readonly DateOnly GitHubCheckedOn = new(CheckedYear, CheckedMonth, CheckedDay);
    private static readonly DateOnly SocialServicesCheckedOn = new(CheckedYear, CheckedMonth, SocialServicesCheckedDay);
    private static readonly DateOnly DnsOnlyServicesCheckedOn = new(CheckedYear, DnsOnlyServicesCheckedMonth, DnsOnlyServicesCheckedDay);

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
            GitHubCheckedOn,
            GitHubEntryUrl),
        new(
            FacebookKey,
            FacebookDisplayName,
            [FacebookMailDomain, FacebookDomain],
            [Reject(FacebookMailDomain, FacebookMailPolicySource, SocialServicesCheckedOn), Reject(FacebookDomain, FacebookPolicySource, SocialServicesCheckedOn)],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn,
            FacebookEntryUrl),
        new(
            InstagramKey,
            InstagramDisplayName,
            [InstagramDomain],
            [Reject(InstagramDomain, InstagramPolicySource, SocialServicesCheckedOn), Reject(InstagramMailDomain, InstagramMailPolicySource, SocialServicesCheckedOn)],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn,
            InstagramEntryUrl),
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
            SocialServicesCheckedOn,
            LinkedInEntryUrl),
        new(
            RedditKey,
            RedditDisplayName,
            [RedditMailDomain, RedditDomain],
            [Reject(RedditMailDomain, RedditMailPolicySource, SocialServicesCheckedOn), Reject(RedditDomain, RedditPolicySource, SocialServicesCheckedOn)],
            [],
            SocialSendersSource,
            SocialServicesCheckedOn,
            RedditEntryUrl),
        new(DiscordKey, DiscordDisplayName, [DiscordDomain, DiscordAppDomain],
            [Reject(DiscordDomain, DiscordPolicySource, DnsOnlyServicesCheckedOn), Reject(DiscordAppDomain, DiscordAppPolicySource, DnsOnlyServicesCheckedOn)],
            [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            DiscordEntryUrl),
        new(TikTokKey, TikTokDisplayName, [TikTokDomain],
            [Reject(TikTokDomain, TikTokPolicySource, DnsOnlyServicesCheckedOn), Reject(TikTokAccountDomain, TikTokAccountPolicySource, DnsOnlyServicesCheckedOn)],
            [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            TikTokEntryUrl),
        new(SnapchatKey, SnapchatDisplayName, [SnapchatDomain],
            [Reject(SnapchatDomain, SnapchatPolicySource, DnsOnlyServicesCheckedOn)], [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            SnapchatEntryUrl),
        new(QuoraKey, QuoraDisplayName, [QuoraDomain],
            [Reject(QuoraDomain, QuoraPolicySource, DnsOnlyServicesCheckedOn)], [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            QuoraEntryUrl),
        new(PinterestKey, PinterestDisplayName, [PinterestDomain],
            [Reject(PinterestDomain, PinterestPolicySource, DnsOnlyServicesCheckedOn)], [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            PinterestEntryUrl),
        new(TumblrKey, TumblrDisplayName, [TumblrDomain],
            [Quarantine(TumblrDomain, TumblrPolicySource, DnsOnlyServicesCheckedOn)], [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            TumblrEntryUrl),
        new(TeamsKey, TeamsDisplayName, [TeamsDomain],
            [Reject(TeamsDomain, TeamsPolicySource, DnsOnlyServicesCheckedOn)], [], UnresearchedSendersSource, DnsOnlyServicesCheckedOn,
            TeamsEntryUrl),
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
