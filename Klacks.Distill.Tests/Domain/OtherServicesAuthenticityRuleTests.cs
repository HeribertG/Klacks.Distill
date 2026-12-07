// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The truth table of the fixed service rule for Facebook, Instagram, LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest,
/// Tumblr and Teams with their main From domain (Tumblr's policy is quarantine, which enforces like reject): a pass is
/// Verified only with a DKIM pass of the same service, a DMARC fail is Failed only under an enforcing reviewed policy and without
/// any trace of the service, the most specific policy decides for a sub-domain (the non-enforcing e.linkedin.com copy never warns),
/// one service's signature never proves another, and look-alikes claim nothing. The provider rows here are test-only.
/// </summary>
[TestFixture]
public class OtherServicesAuthenticityRuleTests
{
    private const string Foreign = "evil.example";
    private const string RelayArcId = "relay.example";

    private static readonly TrustedVerdictProvider Gmail = new(
        AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, AuthenticityFixtures.GmailId, null, "test");

    private static readonly TrustedVerdictProvider Microsoft = new(
        AuthenticityFixtures.MicrosoftHost, null, AuthenticityFixtures.MicrosoftArcId, AuthenticityFixtures.MicrosoftFailReason, "test");

    private static readonly (string Key, string Domain)[] Services =
    [
        (KnownServices.FacebookKey, KnownServices.FacebookMailDomain),
        (KnownServices.InstagramKey, KnownServices.InstagramMailDomain),
        (KnownServices.LinkedInKey, KnownServices.LinkedInDomain),
        (KnownServices.RedditKey, KnownServices.RedditMailDomain),
        (KnownServices.DiscordKey, KnownServices.DiscordDomain),
        (KnownServices.DiscordKey, KnownServices.DiscordAppDomain),
        (KnownServices.TikTokKey, KnownServices.TikTokDomain),
        (KnownServices.SnapchatKey, KnownServices.SnapchatDomain),
        (KnownServices.QuoraKey, KnownServices.QuoraDomain),
        (KnownServices.PinterestKey, KnownServices.PinterestDomain),
        (KnownServices.TumblrKey, KnownServices.TumblrDomain),
        (KnownServices.TeamsKey, KnownServices.TeamsDomain),
    ];

    public static IEnumerable<TestCaseData> Cases()
    {
        foreach (var (key, domain) in Services)
        {
            yield return Case($"{key} dmarc pass with a dkim pass by header.d", Gmail, Facts([domain], Field(Gmail, Dkim("pass", domain, null), Dmarc("pass", domain))), ServiceAuthenticity.Verified, true, key);
            yield return Case($"{key} dmarc pass with a dkim pass by header.i only", Gmail, Facts([domain], Field(Gmail, Dkim("pass", null, domain), Dmarc("pass", domain))), ServiceAuthenticity.Verified, true, key);
            yield return Case($"{key} microsoft dmarc pass", Microsoft, Facts([domain], Field(Microsoft, Dkim("pass", domain, null), Dmarc("pass", domain), CompAuth("pass", "100"))), ServiceAuthenticity.Verified, true, key);
            yield return Case($"{key} gmail dmarc fail", Gmail, Facts([domain], Field(Gmail, Method("spf", "fail"), Dmarc("fail", domain))), ServiceAuthenticity.Failed, true, key);
            yield return Case($"{key} microsoft compauth fail 000", Microsoft, Facts([domain], Field(Microsoft, Dmarc("fail", domain), CompAuth("fail", "000"))), ServiceAuthenticity.Failed, true, key);
            yield return Case($"{key} microsoft compauth 108", Microsoft, Facts([domain], Field(Microsoft, Dmarc("fail", domain), CompAuth("fail", "108"))), ServiceAuthenticity.None, true, null);
            yield return Case($"{key} dmarc pass carried by spf alone", Gmail, Facts([domain], Field(Gmail, Method("spf", "pass"), Dmarc("pass", domain))), ServiceAuthenticity.None, true, null);
            yield return Case($"{key} dmarc pass with a foreign arc set", Gmail, Facts([domain], Field(Gmail, Dkim("pass", domain, null), Dmarc("pass", domain))) with { ArcAuthServIds = [RelayArcId] }, ServiceAuthenticity.None, true, null);
            yield return Case($"{key} dmarc fail with a dkim fail of the service", Gmail, Facts([domain], Field(Gmail, Dkim("fail", domain, null), Dmarc("fail", domain))), ServiceAuthenticity.None, true, null);
            yield return Case($"{key} dmarc fail with a foreign arc set", Gmail, Facts([domain], Field(Gmail, Dmarc("fail", domain))) with { ArcAuthServIds = [RelayArcId] }, ServiceAuthenticity.None, true, null);
            yield return Case($"{key} look-alike suffix", Gmail, Facts([$"{domain}.evil"], Field(Gmail, Dmarc("fail", $"{domain}.evil"))), ServiceAuthenticity.None, false, null);
            yield return Case($"{key} look-alike with dashes", Gmail, Facts([DashedLookAlike(domain)], Field(Gmail, Dmarc("fail", DashedLookAlike(domain)))), ServiceAuthenticity.None, false, null);
        }

        yield return Case("instagram dmarc pass with the facebook key only", Gmail, Facts([KnownServices.InstagramMailDomain], Field(Gmail, Dkim("pass", KnownServices.FacebookMailDomain, null), Dmarc("pass", KnownServices.InstagramMailDomain))), ServiceAuthenticity.None, true, null);
        yield return Case("instagram dmarc fail with a facebook signature", Gmail, Facts([KnownServices.InstagramMailDomain], Field(Gmail, Dkim("pass", KnownServices.FacebookMailDomain, null), Dmarc("fail", KnownServices.InstagramMailDomain))), ServiceAuthenticity.Failed, true, KnownServices.InstagramKey);
        yield return Case("facebook dmarc pass with the instagram key only", Gmail, Facts([KnownServices.FacebookMailDomain], Field(Gmail, Dkim("pass", KnownServices.InstagramMailDomain, null), Dmarc("pass", KnownServices.FacebookMailDomain))), ServiceAuthenticity.None, true, null);
        yield return Case("linkedin marketing sub-domain dmarc fail", Gmail, Facts(["e.linkedin.com"], Field(Gmail, Dmarc("fail", "e.linkedin.com"))), ServiceAuthenticity.None, true, null);
        yield return Case("linkedin marketing sub-domain dmarc pass with its own dkim", Gmail, Facts(["e.linkedin.com"], Field(Gmail, Dkim("pass", "e.linkedin.com", null), Dmarc("pass", "e.linkedin.com"))), ServiceAuthenticity.Verified, true, KnownServices.LinkedInKey);
        yield return Case("linkedin other sub-domain dmarc fail", Gmail, Facts(["el.linkedin.com"], Field(Gmail, Dmarc("fail", "el.linkedin.com"))), ServiceAuthenticity.Failed, true, KnownServices.LinkedInKey);
        yield return Case("reddit sub-domain dmarc fail", Gmail, Facts(["x.reddit.com"], Field(Gmail, Dmarc("fail", "x.reddit.com"))), ServiceAuthenticity.Failed, true, KnownServices.RedditKey);
        yield return Case("facebook full domain dmarc fail", Gmail, Facts([KnownServices.FacebookDomain], Field(Gmail, Dmarc("fail", KnownServices.FacebookDomain))), ServiceAuthenticity.Failed, true, KnownServices.FacebookKey);
        yield return Case("instagram apex dmarc fail", Gmail, Facts([KnownServices.InstagramDomain], Field(Gmail, Dmarc("fail", KnownServices.InstagramDomain))), ServiceAuthenticity.Failed, true, KnownServices.InstagramKey);
        yield return Case("look-alike faceb00k", Gmail, Facts(["faceb00k.com"], Field(Gmail, Dmarc("fail", "faceb00k.com"))), ServiceAuthenticity.None, false, null);
        yield return Case("two From mailboxes of two services", Gmail, Facts([KnownServices.LinkedInDomain, KnownServices.FacebookMailDomain], Field(Gmail, Dkim("pass", KnownServices.LinkedInDomain, null), Dmarc("pass", KnownServices.LinkedInDomain))), ServiceAuthenticity.None, true, null);
        yield return Case("tumblr sub-domain dmarc fail under quarantine", Gmail, Facts(["x.tumblr.com"], Field(Gmail, Dmarc("fail", "x.tumblr.com"))), ServiceAuthenticity.Failed, true, KnownServices.TumblrKey);
        yield return Case("tiktok account sub-domain dmarc fail under its own record", Gmail, Facts([KnownServices.TikTokAccountDomain], Field(Gmail, Dmarc("fail", KnownServices.TikTokAccountDomain))), ServiceAuthenticity.Failed, true, KnownServices.TikTokKey);
        yield return Case("discord dmarc pass with the discordapp key", Gmail, Facts([KnownServices.DiscordDomain], Field(Gmail, Dkim("pass", KnownServices.DiscordAppDomain, null), Dmarc("pass", KnownServices.DiscordDomain))), ServiceAuthenticity.Verified, true, KnownServices.DiscordKey);
        yield return Case("teams parent mail.microsoft claims nothing", Gmail, Facts(["mail.microsoft"], Field(Gmail, Dmarc("fail", "mail.microsoft"))), ServiceAuthenticity.None, false, null);
        yield return Case("teams sibling sub-domain claims nothing", Gmail, Facts(["outlook.mail.microsoft"], Field(Gmail, Dmarc("fail", "outlook.mail.microsoft"))), ServiceAuthenticity.None, false, null);
    }

    [TestCaseSource(nameof(Cases))]
    public void The_verdict_follows_the_truth_table(
        TrustedVerdictProvider provider, MailAuthenticationFacts facts, ServiceAuthenticity expected, bool claims, string? expectedKey)
    {
        var verdict = ServiceAuthenticityRule.Decide(provider, facts);

        verdict.Authenticity.ShouldBe(expected);
        verdict.ClaimsService.ShouldBe(claims);
        verdict.ServiceKey.ShouldBe(expectedKey);
    }

    private static string DashedLookAlike(string domain) => $"{domain.Replace('.', '-')}.example";

    private static TestCaseData Case(
        string name, TrustedVerdictProvider provider, MailAuthenticationFacts facts, ServiceAuthenticity expected, bool claims, string? expectedKey) =>
        new TestCaseData(provider, facts, expected, claims, expectedKey).SetName(name);

    private static MailAuthenticationFacts Facts(IReadOnlyList<string?> fromDomains, params AuthenticationResultsFact[] fields) =>
        new(fromDomains, fields, [], false);

    private static AuthenticationResultsFact Field(TrustedVerdictProvider row, params AuthenticationMethodFact[] methods) =>
        new(true, row.AuthServId, methods);

    private static AuthenticationMethodFact Dmarc(string result, string headerFrom) => new("dmarc", result, headerFrom, null, null, null);

    private static AuthenticationMethodFact Dkim(string result, string? headerD, string? identityDomain) =>
        new("dkim", result, null, headerD, identityDomain, null);

    private static AuthenticationMethodFact CompAuth(string result, string reason) => new("compauth", result, null, null, null, reason);

    private static AuthenticationMethodFact Method(string method, string result) => new(method, result, null, null, null, null);
}
