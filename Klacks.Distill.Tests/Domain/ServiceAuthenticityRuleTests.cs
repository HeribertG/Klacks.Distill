// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The truth table of design D7 (T1 to T21) for the rule that decides from the own provider's verdict whether a mail that claims
/// GitHub is genuine, a forgery or unverifiable. The rows here are test-only; production ships none in stage A.
/// </summary>
[TestFixture]
public class ServiceAuthenticityRuleTests
{
    private const string GitHub = "github.com";
    private const string Foreign = "evil.example";

    private static readonly TrustedVerdictProvider Gmail = new(
        AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, AuthenticityFixtures.GmailId, null, "test");

    private static readonly TrustedVerdictProvider Microsoft = new(
        AuthenticityFixtures.MicrosoftHost, null, AuthenticityFixtures.MicrosoftArcId, AuthenticityFixtures.MicrosoftFailReason, "test");

    public static IEnumerable<TestCaseData> Cases()
    {
        yield return Case("T1 foreign From domain", Gmail, Facts([Foreign], Field(Gmail, Dmarc("pass", Foreign))), ServiceAuthenticity.None, false);
        yield return Case("T1 look-alike From domain", Gmail, Facts(["githubnotify.com"], Field(Gmail, Dmarc("fail", "githubnotify.com"))), ServiceAuthenticity.None, false);
        yield return Case("T2 no field", Gmail, Facts([GitHub]), ServiceAuthenticity.None, true);
        yield return Case("T3 no row for the host", null, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T4 foreign id on top", Gmail, Facts([GitHub], Field("forged.example", Dmarc("pass", GitHub)), Field(Gmail, Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T4 microsoft row, field with an id on top", Microsoft, Facts([GitHub], Field("forged.example", Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T5 two provider fields", Gmail, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub)), Field(Gmail, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T5 two id-less fields", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("pass", GitHub)), Field(Microsoft, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T5b unparseable field below", Gmail, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub)), AuthenticationResultsFact.Unparsed), ServiceAuthenticity.None, true);
        yield return Case("T6 unparseable top", Gmail, Facts([GitHub], AuthenticationResultsFact.Unparsed), ServiceAuthenticity.None, true);
        yield return Case("T6b too many fields", Gmail, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub))) with { TooManyFields = true }, ServiceAuthenticity.None, true);
        yield return Case("T7 two From mailboxes", Gmail, Facts([GitHub, Foreign], Field(Gmail, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T7 unreadable second From", Gmail, Facts([GitHub, null], Field(Gmail, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T8 dmarc pass for From", Gmail, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))), ServiceAuthenticity.Verified, true);
        yield return Case("T8 sub-domain From", Gmail, Facts(["noreply.github.com"], Field(Gmail, GmailDkimPass, Dmarc("pass", "noreply.github.com"))), ServiceAuthenticity.Verified, true);
        yield return Case("T8m microsoft dmarc pass", Microsoft, Facts([GitHub], Field(Microsoft, Dkim("pass", GitHub, null), Dmarc("pass", GitHub), CompAuth("pass", "100"))), ServiceAuthenticity.Verified, true);
        yield return Case("T23 dmarc pass carried by spf alone", Gmail, Facts([GitHub], Field(Gmail, Method("spf", "pass"), Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T23 dmarc pass with a foreign dkim pass", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", Foreign, null), Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T23 dmarc pass with a foreign header.d and a github header.i", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", Foreign, GitHub), Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T23 dmarc pass with a github dkim fail only", Gmail, Facts([GitHub], Field(Gmail, Dkim("fail", null, GitHub), Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T23 dmarc pass with a dkim pass by header.d", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", GitHub, null), Dmarc("pass", GitHub))), ServiceAuthenticity.Verified, true);
        yield return Case("T24 dmarc pass with arc pass", Gmail, Facts([GitHub], Field(Gmail, Method("arc", "pass"), GmailDkimPass, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T24 dmarc pass with arc fail", Gmail, Facts([GitHub], Field(Gmail, Method("arc", "fail"), GmailDkimPass, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T24 dmarc pass with arc none", Gmail, Facts([GitHub], Field(Gmail, Method("arc", "none"), GmailDkimPass, Dmarc("pass", GitHub))), ServiceAuthenticity.Verified, true);
        yield return Case("T24 dmarc pass with a foreign arc set", Gmail, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { ArcAuthServIds = ["relay.example"] }, ServiceAuthenticity.None, true);
        yield return Case("T24 dmarc pass with an unparseable arc set", Gmail, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { ArcAuthServIds = [null] }, ServiceAuthenticity.None, true);
        yield return Case("T24 dmarc pass with the own arc set", Gmail, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { ArcAuthServIds = [AuthenticityFixtures.GmailId] }, ServiceAuthenticity.Verified, true);
        yield return Case("T24 dmarc pass with the own and a foreign arc set", Gmail, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { ArcAuthServIds = [AuthenticityFixtures.GmailId, "relay.example"] }, ServiceAuthenticity.None, true);
        yield return Case("T24 microsoft own arc set", Microsoft, Facts([GitHub], Field(Microsoft, Dkim("pass", GitHub, null), Dmarc("pass", GitHub))) with { ArcAuthServIds = [AuthenticityFixtures.MicrosoftArcId] }, ServiceAuthenticity.Verified, true);
        yield return Case("T24 row without an own arc set and an arc set", Gmail with { OwnArcAuthServId = null }, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { ArcAuthServIds = [AuthenticityFixtures.GmailId] }, ServiceAuthenticity.None, true);
        yield return Case("T24 no dmarc, dkim pass with a foreign arc set", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", GitHub, null))) with { ArcAuthServIds = ["relay.example"] }, ServiceAuthenticity.None, true);
        yield return Case("T24 no dmarc, dkim pass with arc pass", Gmail, Facts([GitHub], Field(Gmail, Method("arc", "pass"), Dkim("pass", GitHub, null))), ServiceAuthenticity.None, true);
        yield return Case("T9 dmarc pass for another From", Gmail, Facts([GitHub], Field(Gmail, Dmarc("pass", Foreign))), ServiceAuthenticity.None, true);
        yield return Case("T10 no dmarc, aligned dkim pass", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", GitHub, null))), ServiceAuthenticity.Verified, true);
        yield return Case("T10b no dmarc, dkim pass with header.i only", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", null, GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T11 no dmarc, foreign dkim pass", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", Foreign, null))), ServiceAuthenticity.None, true);
        yield return Case("T12 spf pass only", Gmail, Facts([GitHub], Field(Gmail, Method("spf", "pass"))), ServiceAuthenticity.None, true);
        yield return Case("T13 spf fail only", Gmail, Facts([GitHub], Field(Gmail, Method("spf", "fail"))), ServiceAuthenticity.None, true);
        yield return Case("T14 dkim fail for github, no dmarc", Gmail, Facts([GitHub], Field(Gmail, Dkim("fail", GitHub, null))), ServiceAuthenticity.None, true);
        yield return Case("T15 dmarc none", Gmail, Facts([GitHub], Field(Gmail, Dmarc("none", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T15 dmarc bestguesspass", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("bestguesspass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T15 dmarc temperror", Gmail, Facts([GitHub], Field(Gmail, Dmarc("temperror", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T16 gmail dmarc fail, nothing else", Gmail, Facts([GitHub], Field(Gmail, Method("spf", "fail"), Dmarc("fail", GitHub))), ServiceAuthenticity.Failed, true);
        yield return Case("T16 gmail own arc set", Gmail, Facts([GitHub], Field(Gmail, Dmarc("fail", GitHub))) with { ArcAuthServIds = [AuthenticityFixtures.GmailId] }, ServiceAuthenticity.Failed, true);
        yield return Case("T16 sub-domain under sp=reject", Gmail, Facts(["noreply.github.com"], Field(Gmail, Dmarc("fail", "noreply.github.com"))), ServiceAuthenticity.Failed, true);
        yield return Case("T16m microsoft compauth fail 000", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("fail", GitHub), CompAuth("fail", "000"))), ServiceAuthenticity.Failed, true);
        yield return Case("T16n microsoft compauth 108", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("fail", GitHub), CompAuth("fail", "108"))), ServiceAuthenticity.None, true);
        yield return Case("T16n microsoft compauth 905", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("fail", GitHub), CompAuth("fail", "905"))), ServiceAuthenticity.None, true);
        yield return Case("T16n microsoft no compauth", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T17 dmarc fail with dkim fail for github", Gmail, Facts([GitHub], Field(Gmail, Dkim("fail", GitHub, null), Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T17 dmarc fail with dkim pass for github", Gmail, Facts([GitHub], Field(Gmail, Dkim("pass", GitHub, null), Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T17 dmarc fail with dkim header.i github", Gmail, Facts([GitHub], Field(Gmail, Dkim("neutral", null, GitHub), Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T18 dmarc fail with arc pass", Gmail, Facts([GitHub], Field(Gmail, Method("arc", "pass"), Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T18 dmarc fail with a foreign arc set", Gmail, Facts([GitHub], Field(Gmail, Dmarc("fail", GitHub))) with { ArcAuthServIds = ["relay.example"] }, ServiceAuthenticity.None, true);
        yield return Case("T18 dmarc fail with an unparseable arc set", Gmail, Facts([GitHub], Field(Gmail, Dmarc("fail", GitHub))) with { ArcAuthServIds = [null] }, ServiceAuthenticity.None, true);
        yield return Case("T18 microsoft compauth 130", Microsoft, Facts([GitHub], Field(Microsoft, Dmarc("fail", GitHub), CompAuth("fail", "130"))), ServiceAuthenticity.None, true);
        yield return Case("T19 the shipped github policy is enforcing", Gmail, Facts([GitHub], Field(Gmail, Dmarc("fail", GitHub))), ServiceAuthenticity.Failed, true);
        yield return Case("T20 dmarc pass and fail together", Gmail, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub), Dmarc("fail", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T21 dmarc pass with dkim fail", Gmail, Facts([GitHub], Field(Gmail, Dkim("fail", GitHub, null), GmailDkimPass, Dmarc("pass", GitHub))), ServiceAuthenticity.Verified, true);
        yield return Case("T22 a header the row requires absent is present", GmailWithAbsence, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub))) with { HeaderNames = new HashSet<string> { "from", FetchHeader } }, ServiceAuthenticity.None, true);
        yield return Case("T22 the same forged mail is no warning either", GmailWithAbsence, Facts([GitHub], Field(Gmail, Dmarc("fail", GitHub))) with { HeaderNames = new HashSet<string> { "from", FetchHeader } }, ServiceAuthenticity.None, true);
        yield return Case("T22 header names unknown and the row requires absences", GmailWithAbsence, Facts([GitHub], Field(Gmail, Dmarc("pass", GitHub))), ServiceAuthenticity.None, true);
        yield return Case("T22 a row entry in another case still finds the header", Gmail with { AbsentHeaders = ["X-Gmail-Fetch-Info"] }, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { HeaderNames = new HashSet<string> { "from", FetchHeader } }, ServiceAuthenticity.None, true);
        yield return Case("T22 the required headers are absent", GmailWithAbsence, Facts([GitHub], Field(Gmail, GmailDkimPass, Dmarc("pass", GitHub))) with { HeaderNames = new HashSet<string> { "from" } }, ServiceAuthenticity.Verified, true);
    }

    private const string FetchHeader = "x-gmail-fetch-info";

    private static readonly AuthenticationMethodFact GmailDkimPass = Dkim("pass", null, GitHub);

    private static readonly TrustedVerdictProvider GmailWithAbsence = Gmail with { AbsentHeaders = [FetchHeader] };

    [TestCaseSource(nameof(Cases))]
    public void The_verdict_follows_the_truth_table(
        TrustedVerdictProvider? provider, MailAuthenticationFacts facts, ServiceAuthenticity expected, bool claims)
    {
        var verdict = ServiceAuthenticityRule.Decide(provider, facts);

        verdict.Authenticity.ShouldBe(expected);
        verdict.ClaimsService.ShouldBe(claims);
        verdict.ServiceKey.ShouldBe(expected == ServiceAuthenticity.None ? null : KnownServices.GitHubKey);
    }

    [Test]
    public void T19_a_from_domain_without_an_enforcing_policy_never_gives_a_warning()
    {
        var weak = new EnforcingDmarcPolicy(GitHub, "none", "none", AuthenticationResultsTokens.FullPercent, new DateOnly(2026, 11, 28), "test");
        var partial = new EnforcingDmarcPolicy(GitHub, "quarantine", "reject", 50, new DateOnly(2026, 11, 28), "test");

        ServiceAuthenticityRule.IsEnforcing(weak, GitHub).ShouldBeFalse();
        ServiceAuthenticityRule.IsEnforcing(partial, GitHub).ShouldBeFalse();
        ServiceAuthenticityRule.IsEnforcing(KnownServices.ByKey(KnownServices.GitHubKey)!.EnforcingPolicies.Single(), GitHub).ShouldBeTrue();
        ServiceAuthenticityRule.IsEnforcing(KnownServices.ByKey(KnownServices.GitHubKey)!.EnforcingPolicies.Single(), "x.github.com").ShouldBeTrue();
    }

    [Test]
    public void PolicyFor_takes_the_most_specific_policy_whatever_the_order()
    {
        var reviewedOn = new DateOnly(2026, 11, 28);
        var parent = new EnforcingDmarcPolicy("example.org", "reject", "reject", AuthenticationResultsTokens.FullPercent, reviewedOn, "test");
        var child = new EnforcingDmarcPolicy("e.example.org", "none", "none", AuthenticationResultsTokens.FullPercent, reviewedOn, "test");

        foreach (var policies in new[] { new[] { parent, child }, new[] { child, parent } })
        {
            var service = new KnownService("test", "Test", ["example.org"], policies, [], "test", reviewedOn, "https://example.org/");

            ServiceAuthenticityRule.PolicyFor(service, "e.example.org")!.Domain.ShouldBe("e.example.org");
            ServiceAuthenticityRule.PolicyFor(service, "x.e.example.org")!.Domain.ShouldBe("e.example.org");
            ServiceAuthenticityRule.PolicyFor(service, "example.org")!.Domain.ShouldBe("example.org");
            ServiceAuthenticityRule.PolicyFor(service, "other.org").ShouldBeNull();
        }
    }

    private static TestCaseData Case(
        string name, TrustedVerdictProvider? provider, MailAuthenticationFacts facts, ServiceAuthenticity expected, bool claims) =>
        new TestCaseData(provider, facts, expected, claims).SetName(name);

    private static MailAuthenticationFacts Facts(IReadOnlyList<string?> fromDomains, params AuthenticationResultsFact[] fields) =>
        new(fromDomains, fields, [], false);

    private static AuthenticationResultsFact Field(TrustedVerdictProvider row, params AuthenticationMethodFact[] methods) =>
        new(true, row.AuthServId, methods);

    private static AuthenticationResultsFact Field(string authServId, params AuthenticationMethodFact[] methods) =>
        new(true, authServId, methods);

    private static AuthenticationMethodFact Dmarc(string result, string headerFrom) => new("dmarc", result, headerFrom, null, null, null);

    private static AuthenticationMethodFact Dkim(string result, string? headerD, string? identityDomain) =>
        new("dkim", result, null, headerD, identityDomain, null);

    private static AuthenticationMethodFact CompAuth(string result, string reason) => new("compauth", result, null, null, null, reason);

    private static AuthenticationMethodFact Method(string method, string result) => new(method, result, null, null, null, null);
}
