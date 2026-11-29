// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Domain;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Tools;

/// <summary>
/// The offline inspection turns one exported mail into report lines: the mail is always shown (the owner chose it), with its parsed
/// facts and the verdict under the given candidate row; nothing of the subject, the addresses' local parts or the body is printed.
/// </summary>
[TestFixture]
public class MailAuthenticationFileInspectionTests
{
    [Test]
    public void A_chosen_mail_is_shown_with_its_facts_and_the_verdict_of_the_candidate_row()
    {
        var mail = RawMail.Load(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.GmailPass));

        var text = string.Join('\n', MailAuthenticationFileInspection.Lines(mail, AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, null, null));

        text.ShouldContain("authserv-id mx.google.com");
        text.ShouldContain("dmarc=pass header.from=github.com");
        text.ShouldContain("Verdict with the given row: Verified");
        text.ShouldNotContain("notifications@");
        text.ShouldNotContain("Fix the build");
        text.ShouldNotContain("Body");
    }

    [Test]
    public void The_id_less_candidate_form_is_given_with_the_word_idless()
    {
        var mail = RawMail.Load(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.MicrosoftForged));

        var text = string.Join('\n', MailAuthenticationFileInspection.Lines(
            mail, AuthenticityFixtures.MicrosoftHost, MailAuthenticationFileInspection.IdLess, null, AuthenticityFixtures.MicrosoftFailReason));

        text.ShouldContain("authserv-id -");
        text.ShouldContain("Verdict with the given row: Failed");
    }

    [Test]
    public void A_candidate_absent_header_withholds_the_verdict_and_the_marker_is_named_without_its_value()
    {
        var mail = RawMail.Load(AuthenticityFixtures.Mail(
            "GitHub <notifications@github.com>", AuthenticityFixtures.GmailPass, ["X-Gmail-Fetch-Info: fetched-marker-5a1c"]));

        var with = string.Join('\n', MailAuthenticationFileInspection.Lines(
            mail, AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, null, null, " X-Gmail-Fetch-Info ,", "Gmail.com"));
        var without = string.Join('\n', MailAuthenticationFileInspection.Lines(mail, AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, null, null));

        with.ShouldContain("Verdict with the given row: None");
        with.ShouldContain("Row absent headers: x-gmail-fetch-info. Row account domains (scope only, not checked here): gmail.com.");
        with.ShouldContain("Marker headers present: x-gmail-fetch-info.");
        with.ShouldNotContain("fetched-marker-5a1c");
        without.ShouldContain("Verdict with the given row: Verified");
    }

    [Test]
    public void Without_a_candidate_the_verdict_is_that_of_no_row()
    {
        var mail = RawMail.Load(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.GmailPass));

        string.Join('\n', MailAuthenticationFileInspection.Lines(mail, AuthenticityFixtures.GmailHost, null, null, null))
            .ShouldContain("Verdict with the given row: None");
    }
}
