// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Tests.Domain;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The facts the reader takes from a parsed mail: every From domain normalised, every Authentication-Results field in header order
/// (at most twenty), parsed or marked unparsed, with lower-case method and result, the normalised header.from, header.d and the
/// domain of header.i, and a reason only when it is a short token; the authserv-ids of the ARC fields. Nothing else of the header.
/// </summary>
[TestFixture]
public class MailAuthenticationFactsReaderTests
{
    private const int FieldLimit = 20;

    [Test]
    public void A_gmail_style_field_gives_its_id_and_the_normalised_properties()
    {
        var facts = Read(AuthenticityFixtures.Mail("GitHub <Notifications@GitHub.com>", AuthenticityFixtures.GmailPass));

        facts.FromDomains.ShouldBe(["github.com"]);
        var field = facts.Fields.Single();
        field.Parsed.ShouldBeTrue();
        field.AuthServId.ShouldBe(AuthenticityFixtures.GmailId);
        var dmarc = field.Methods.Single(method => method.Method == "dmarc");
        dmarc.Result.ShouldBe("pass");
        dmarc.HeaderFrom.ShouldBe("github.com");
        var dkim = field.Methods.Single(method => method.Method == "dkim");
        dkim.HeaderD.ShouldBeNull();
        dkim.HeaderIdentityDomain.ShouldBe("github.com");
    }

    [Test]
    public void A_microsoft_style_field_has_no_id_and_keeps_the_compauth_reason()
    {
        var facts = Read(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.MicrosoftForged));

        var field = facts.Fields.Single();
        field.AuthServId.ShouldBeNull();
        field.Methods.Single(method => method.Method == "compauth").Reason.ShouldBe(AuthenticityFixtures.MicrosoftFailReason);
        field.Methods.Single(method => method.Method == "dmarc").Result.ShouldBe("fail");
    }

    [Test]
    public void Fields_keep_their_order_and_an_unparseable_one_is_marked()
    {
        var facts = Read(AuthenticityFixtures.Mail(
            "GitHub <notifications@github.com>", AuthenticityFixtures.GmailPass, ["Authentication-Results: ;;; = ="]));

        facts.Fields.Count.ShouldBe(2);
        facts.Fields[0].AuthServId.ShouldBe(AuthenticityFixtures.GmailId);
        facts.Fields[1].Parsed.ShouldBeFalse();
    }

    [TestCase("Authentication-Results: ;")]
    [TestCase("Authentication-Results: ; none")]
    [TestCase("Authentication-Results: =")]
    public void An_empty_or_malformed_field_is_marked_unparsed(string line)
    {
        Read(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", [line])).Fields.Single().Parsed.ShouldBeFalse();
    }

    [Test]
    public void A_bare_none_field_is_read_as_an_authserv_id_named_none_without_any_method()
    {
        var field = Read(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", ["Authentication-Results: none"])).Fields.Single();

        field.Parsed.ShouldBeTrue();
        field.AuthServId.ShouldBe("none");
        field.Methods.ShouldBeEmpty();
    }

    [Test]
    public void More_than_twenty_fields_are_flagged_and_only_twenty_kept()
    {
        var many = Enumerable.Range(0, FieldLimit + 1).Select(index => $"Authentication-Results: relay{index}.example; spf=pass").ToArray();

        var facts = Read(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", many));

        facts.TooManyFields.ShouldBeTrue();
        facts.Fields.Count.ShouldBe(FieldLimit);
    }

    [Test]
    public void Two_from_mailboxes_and_an_idn_domain_are_kept_as_they_are_normalised()
    {
        Read(AuthenticityFixtures.Mail("a@github.com, b@example.org")).FromDomains.ShouldBe(["github.com", "example.org"]);
        Read(AuthenticityFixtures.Mail("x@gíthub.com")).FromDomains.Single().ShouldStartWith("xn--");
    }

    [Test]
    public void An_encoded_word_that_looks_like_a_github_address_is_never_read_as_one()
    {
        Read(AuthenticityFixtures.Mail("=?utf-8?q?x=40github.com?= <x@evil.example>")).FromDomains.ShouldBe(["evil.example"]);
        Read(AuthenticityFixtures.Mail("=?utf-8?q?x=40github.com?=")).FromDomains.ShouldNotContain("github.com");
    }

    [Test]
    public void The_names_of_all_header_fields_are_kept_in_lower_case_and_no_value()
    {
        var facts = Read(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", ["X-Gmail-Fetch-Info: value-marker-6d2e"]));

        facts.HeaderNames.ShouldNotBeNull();
        facts.HeaderNames.ShouldContain("x-gmail-fetch-info");
        facts.HeaderNames.ShouldContain("from");
        facts.HeaderNames.ShouldNotContain("value-marker-6d2e");
    }

    [Test]
    public void Arc_fields_give_their_authserv_ids()
    {
        Read(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.GmailArcOwn)).ArcAuthServIds
            .ShouldBe([AuthenticityFixtures.GmailId]);
    }

    [Test]
    public void A_reason_that_is_not_a_short_token_is_dropped()
    {
        var facts = Read(AuthenticityFixtures.Mail(
            "GitHub <notifications@github.com>", ["Authentication-Results: mx.google.com; dmarc=fail reason=\"click here now\" header.from=github.com"]));

        facts.Fields.Single().Methods.Single().Reason.ShouldBeNull();
    }

    [TestCase("abcd1234", "abcd1234")]
    [TestCase("abcd12345", null)]
    public void A_reason_token_is_kept_only_up_to_its_length_bound(string reason, string? kept)
    {
        var facts = Read(AuthenticityFixtures.Mail(
            "GitHub <notifications@github.com>", [$"Authentication-Results: spf=fail smtp.mailfrom=evil.example; compauth=fail reason={reason}"]));

        facts.Fields.Single().Methods.Single(method => method.Method == "compauth").Reason.ShouldBe(kept);
    }

    [Test]
    public void The_string_form_of_the_facts_holds_no_domain_and_no_id()
    {
        var facts = Read(AuthenticityFixtures.Mail("x@marker-7f3a.example", ["Authentication-Results: marker-id-9c2e.example; dmarc=pass header.from=marker-7f3a.example"]));

        var printed = facts.ToString() + facts.Fields.Single().ToString() + facts.Fields.Single().Methods.Single().ToString();

        printed.ShouldNotContain("marker-7f3a");
        printed.ShouldNotContain("marker-id-9c2e");
    }

    private static Klacks.Distill.Api.Domain.Models.MailAuthenticationFacts Read(IEnumerable<string> lines) =>
        MailAuthenticationFactsReader.Read(RawMail.Load(lines).Headers);
}
