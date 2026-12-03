// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Greeting;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The rules a model greeting must pass: length, lines, digits that were sent, no pseudonym token, no address, no markup.
/// </summary>
[TestFixture]
public class StartGreetingValidatorTests
{
    private static readonly IReadOnlySet<string> Sent = new HashSet<string>(StringComparer.Ordinal) { "3", "12" };

    [TestCase("Good morning. 3 new notes are waiting.")]
    [TestCase("Guten Morgen. Es sind 12 Notizen offen, 3 davon neu.")]
    [TestCase("Bonjour, rien d'urgent pour le moment.")]
    [TestCase("Buongiorno.\nNiente di urgente.")]
    [TestCase("Guten Morgen. Du hast 3 neue Notizen.")]
    [TestCase("Guten Morgen, z.B. 3 Notizen sind neu.")]
    [TestCase("Bonjour. Tu as 3 nouvelles notes, etc. Rien d'urgent.")]
    [TestCase("Buongiorno. Hai 12 note aperte, e.g. 3 nuove.")]
    [TestCase("Good morning. You have 3 new notes. Nothing urgent.")]
    public void A_short_greeting_with_the_sent_numbers_is_accepted(string text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBe(text);
    }

    [Test]
    public void The_text_is_trimmed_and_carriage_returns_are_dropped()
    {
        StartGreetingValidator.Accept("  Hello.\r\nAll quiet.  \r\n", Sent).ShouldBe("Hello.\nAll quiet.");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   \n ")]
    public void Nothing_is_refused(string? text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBeNull();
    }

    [Test]
    public void A_text_over_the_character_limit_is_refused_and_one_at_the_limit_is_accepted()
    {
        StartGreetingValidator.Accept(new string('a', StartGreetingDefaults.MaxChars), Sent).ShouldNotBeNull();
        StartGreetingValidator.Accept(new string('a', StartGreetingDefaults.MaxChars + 1), Sent).ShouldBeNull();
    }

    [Test]
    public void More_than_two_lines_are_refused()
    {
        StartGreetingValidator.Accept("One.\nTwo.", Sent).ShouldNotBeNull();
        StartGreetingValidator.Accept("One.\nTwo.\nThree.", Sent).ShouldBeNull();
    }

    [TestCase("You have 4 new notes.")]
    [TestCase("It is 0 urgent.")]
    [TestCase("Since 2026 nothing.")]
    [TestCase("About 30 notes.")]
    [TestCase("Room 123 is open.")]
    public void A_number_that_was_not_sent_is_refused(string text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBeNull();
    }

    [TestCase("Hello NAME-0003, welcome.")]
    [TestCase("Mail from MAIL-0001 is waiting.")]
    [TestCase("Call TEL-0002.")]
    [TestCase("See URL-0004.")]
    [TestCase("IBAN-0001 is due.")]
    [TestCase("AHV-0001 REF-0005")]
    public void A_pseudonym_token_is_refused(string text)
    {
        StartGreetingValidator.Accept(text, new HashSet<string>(StringComparer.Ordinal) { "0001", "0002", "0003", "0004", "0005" })
            .ShouldBeNull();
    }

    [TestCase("Read https://example.org now.")]
    [TestCase("See www.example.org.")]
    [TestCase("Write to anna@example.org.")]
    [TestCase("Hello <b>there</b>.")]
    [TestCase("Hello **there**.")]
    [TestCase("# Hello")]
    [TestCase("Hello `there`.")]
    [TestCase("Hello {name}.")]
    [TestCase("Hello [there](x).")]
    [TestCase("Hello | there.")]
    [TestCase("Hello\tthere.")]
    [TestCase("Hello\u0000there.")]
    public void An_address_markup_or_control_character_is_refused(string text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBeNull();
    }

    [TestCase("Read http://example.org now.")]
    [TestCase("Read example://now.")]
    [TestCase("Open the folder a/b today.")]
    [TestCase("Open the folder a\\b today.")]
    public void A_scheme_a_slash_or_a_back_slash_is_refused(string text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBeNull();
    }

    [TestCase("Visit example.org today.")]
    [TestCase("Visit Example.COM today.")]
    [TestCase("Mail the office.de team.")]
    [TestCase("Visit my-site.co.uk today.")]
    public void A_bare_domain_is_refused(string text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBeNull();
    }

    [TestCase("Hello\u200Bthere.")]
    [TestCase("Hello\u200Dthere.")]
    [TestCase("Hello\u202Ethere.")]
    [TestCase("Hello\u2066there.")]
    [TestCase("Hello\uFEFFthere.")]
    [TestCase("Hello\u00ADthere.")]
    public void An_invisible_format_character_is_refused(string text)
    {
        StartGreetingValidator.Accept(text, Sent).ShouldBeNull();
    }
}
