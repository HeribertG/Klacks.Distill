// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The inspection report shows parsed facts only, and only for a mail that claims a known service or that the owner chose himself:
/// domains, authserv-ids, method=result pairs, reason tokens and the verdict. A value outside a plain token alphabet is shown as a
/// placeholder, never as written; every other mail is only counted.
/// </summary>
[TestFixture]
public class MailAuthenticationReportTests
{
    [Test]
    public void A_service_mail_is_shown_with_its_facts_and_its_verdict()
    {
        var facts = new MailAuthenticationFacts(
            ["github.com"],
            [new AuthenticationResultsFact(true, "mx.google.com", [new AuthenticationMethodFact("dmarc", "pass", "github.com", null, null, null)])],
            ["mx.google.com"],
            false);

        var text = string.Join('\n', MailAuthenticationReport.Lines("imap.gmail.com", null, [new MailAuthenticationSample(false, facts)]));

        text.ShouldContain("imap.gmail.com");
        text.ShouldContain("authserv-id mx.google.com");
        text.ShouldContain("dmarc=pass header.from=github.com");
        text.ShouldContain("ARC authserv-ids: mx.google.com");
        text.ShouldContain("Verdict with the given row: None");
        text.ShouldContain("Mails read: 1, shown: 1");
    }

    [Test]
    public void A_mail_without_a_claim_that_the_owner_did_not_choose_is_only_counted()
    {
        var facts = new MailAuthenticationFacts(["private-marker-2b7c.example"], [], [], false);

        var text = string.Join('\n', MailAuthenticationReport.Lines("imap.gmail.com", null, [new MailAuthenticationSample(false, facts)]));

        text.ShouldNotContain("private-marker-2b7c");
        text.ShouldContain("Mails read: 1, shown: 0");
    }

    [Test]
    public void A_chosen_test_mail_is_shown_and_an_unusual_value_is_replaced()
    {
        var facts = new MailAuthenticationFacts(
            ["second.example"],
            [new AuthenticationResultsFact(true, "evil id<script>", [new AuthenticationMethodFact("dmarc", "pass", "github.com", null, null, null)])],
            [],
            false);

        var text = string.Join('\n', MailAuthenticationReport.Lines("outlook.office365.com", null, [new MailAuthenticationSample(true, facts)]));

        text.ShouldContain("second.example");
        text.ShouldNotContain("<script>");
        text.ShouldContain("authserv-id (unusual value)");
    }

    [Test]
    public void The_marker_line_names_only_known_path_headers_and_never_their_values()
    {
        KeyValuePair<string, string>[] headers =
        [
            new("X-Gmail-Fetch-Info", "fetched-value-3c8e"),
            new("X-Forwarded-To", "owner-7d2a@example.org"),
            new("X-MS-Exchange-CrossTenant-Id", "tenant-value-1b9f"),
            new("Received-SPF", "pass (spf-value-6e4d)"),
            new("received-spf", "fail"),
            new("X-Private-Marker-5f0a", "x"),
            new("Subject", "Fix the build"),
        ];

        var line = MailAuthenticationReport.MarkerLine(headers);

        line.ShouldBe("  Marker headers present: x-gmail-fetch-info, x-forwarded-to, x-ms-exchange-crosstenant-id. Received-SPF fields: 2.");
    }

    [TestCase("Internal", "Internal")]
    [TestCase("internal", "Internal")]
    [TestCase("Anonymous", "Anonymous")]
    [TestCase("Partner", "Partner")]
    [TestCase("Internal<script>", "other")]
    [TestCase("owner-4a1e@example.org", "other")]
    public void An_authas_value_is_printed_only_as_one_of_the_known_tokens(string value, string printed)
    {
        var line = MailAuthenticationReport.MarkerLine([new("X-MS-Exchange-Organization-AuthAs", value)]);

        line.ShouldBe($"  Marker headers present: x-ms-exchange-organization-authas={printed}. Received-SPF fields: 0.");
    }

    [Test]
    public void Without_a_marker_the_line_says_none()
    {
        MailAuthenticationReport.MarkerLine([new("From", "a@b.example")])
            .ShouldBe("  Marker headers present: none. Received-SPF fields: 0.");
    }

    [Test]
    public void A_candidate_row_shows_its_absent_headers_and_account_domains()
    {
        var row = new TrustedVerdictProvider(
            "imap.gmail.com", "mx.google.com", null, null, "candidate", AccountDomains: ["gmail.com"], AbsentHeaders: ["x-gmail-fetch-info"]);
        var facts = new MailAuthenticationFacts(["github.com"], [], [], false);

        var text = string.Join('\n', MailAuthenticationReport.Lines("imap.gmail.com", row, [new MailAuthenticationSample(true, facts)]));

        text.ShouldContain("Row absent headers: x-gmail-fetch-info. Row account domains (scope only, not checked here): gmail.com.");
    }

    [Test]
    public void A_value_with_an_at_sign_is_never_printed_because_it_can_be_an_address()
    {
        var facts = new MailAuthenticationFacts(
            ["github.com"],
            [new AuthenticationResultsFact(true, "local-part-9d3f@mx.google.com", [new AuthenticationMethodFact("dkim", "pass", null, "github.com", null, null)])],
            [],
            false);

        var text = string.Join('\n', MailAuthenticationReport.Lines("imap.gmail.com", null, [new MailAuthenticationSample(true, facts)]));

        text.ShouldNotContain("local-part-9d3f");
        text.ShouldContain("authserv-id (unusual value)");
    }
}
