// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Tests.Domain;
using MimeKit;
using MimeKit.Cryptography;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Pins what MimeKit 4.18.1 makes of the two documented provider forms and of an ARC field, before any rule depends on it (plan
/// checks M1 to M3). A failure here after a package update means the reader must be re-checked, not the test relaxed.
/// </summary>
[TestFixture]
public class MimeKitAuthenticationResultsCharacterisationTests
{
    [Test]
    public void The_gmail_form_has_its_authserv_id_and_the_header_properties()
    {
        var parsed = ParseFirst(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.GmailPass));

        parsed.AuthenticationServiceIdentifier.ShouldBe(AuthenticityFixtures.GmailId);
        parsed.Results.Select(result => result.Method).ShouldBe(["dkim", "spf", "dmarc"]);
        var dmarc = parsed.Results.Single(result => result.Method == "dmarc");
        dmarc.Result.ShouldBe("pass");
        dmarc.Properties.Single(property => property.PropertyType == "header" && property.Property == "from").Value.ShouldBe("github.com");
        parsed.Results.Single(result => result.Method == "dkim").Properties
            .Single(property => property.PropertyType == "header" && property.Property == "i").Value.ShouldBe("@github.com");
    }

    [Test]
    public void M1_the_microsoft_form_has_no_authserv_id_and_all_four_methods()
    {
        var parsed = ParseFirst(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.MicrosoftPass));

        parsed.AuthenticationServiceIdentifier.ShouldBeNull();
        parsed.Results.Select(result => result.Method).ShouldBe(["spf", "dkim", "dmarc", "compauth"]);
        parsed.Results.Single(result => result.Method == "dkim").Properties
            .Single(property => property.PropertyType == "header" && property.Property == "d").Value.ShouldBe("github.com");
    }

    [Test]
    public void M2_the_compauth_reason_is_read_as_the_reason()
    {
        var parsed = ParseFirst(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.MicrosoftForged));

        var compAuth = parsed.Results.Single(result => result.Method == "compauth");
        compAuth.Result.ShouldBe("fail");
        compAuth.Reason.ShouldBe("000");
    }

    [Test]
    public void M3_an_arc_field_parses_with_its_instance_and_authserv_id()
    {
        var message = RawMail.Load(AuthenticityFixtures.Mail("GitHub <notifications@github.com>", AuthenticityFixtures.GmailArcOwn));
        var header = message.Headers.Single(candidate => candidate.Id == HeaderId.ArcAuthenticationResults);

        AuthenticationResults.TryParse(header.RawValue, out var parsed).ShouldBeTrue();
        parsed.Instance.ShouldBe(1);
        parsed.AuthenticationServiceIdentifier.ShouldBe(AuthenticityFixtures.GmailId);
    }

    [Test]
    public void The_order_of_several_fields_is_the_order_in_the_mail()
    {
        var message = RawMail.Load(AuthenticityFixtures.Mail(
            "GitHub <notifications@github.com>", AuthenticityFixtures.GmailPass, ["Authentication-Results: forged.example; dmarc=pass header.from=github.com"]));

        var ids = message.Headers.Where(header => header.Id == HeaderId.AuthenticationResults)
            .Select(header => AuthenticationResults.TryParse(header.RawValue, out var parsed) ? parsed.AuthenticationServiceIdentifier : null)
            .ToList();

        ids.ShouldBe([AuthenticityFixtures.GmailId, "forged.example"]);
    }

    private static AuthenticationResults ParseFirst(IEnumerable<string> lines)
    {
        var header = RawMail.Load(lines).Headers.First(candidate => candidate.Id == HeaderId.AuthenticationResults);
        AuthenticationResults.TryParse(header.RawValue, out var parsed).ShouldBeTrue();
        return parsed;
    }
}
