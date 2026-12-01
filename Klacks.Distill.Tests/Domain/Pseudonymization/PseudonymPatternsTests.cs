// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static Klacks.Distill.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// The pattern rules without a dictionary: which values become tokens (mail, phone, url, IBAN, AHV, reference numbers, card numbers) and
/// which ordinary text stays as it is (dates, amounts, times, short numbers).
/// </summary>
[TestFixture]
public class PseudonymPatternsTests
{
    [Test]
    public void Mail_phone_url_iban_ahv_and_reference_numbers_become_tokens()
    {
        const string text =
            "Write to anna@example.ch or call +41 44 123 45 67, see https://example.org/a?b=1 and www.example.com. " +
            "IBAN CH93 0076 2011 6238 5295 7, AHV 756.1234.5678.97, ref 123456789012.";

        Forward(text).ShouldBe(
            "Write to MAIL-0001 or call TEL-0001, see URL-0001 and URL-0002. IBAN IBAN-0001, AHV AHV-0001, ref REF-0001.");
    }

    [Test]
    public void Dates_amounts_times_and_short_numbers_stay()
    {
        const string text =
            "Deadline 2026-12-01 or 01.12.2026, CHF 1'250.50, at 12:30, invoice 4711, +5 % more, 01/12/2026 - 05/12/2026, id 20261201.";

        Forward(text).ShouldBe(text);
    }

    [Test]
    public void The_same_value_gets_the_same_token_and_each_kind_counts_by_itself()
    {
        Forward("a@x.ch b@x.ch a@x.ch 0791234567, 0791234568").ShouldBe("MAIL-0001 MAIL-0002 MAIL-0001 TEL-0001, TEL-0002");
    }

    [Test]
    public void A_mail_address_inside_a_url_is_part_of_the_url()
    {
        Forward("open https://example.org/unsub?e=anna@example.ch now").ShouldBe("open URL-0001 now");
    }

    [Test]
    public void An_iban_without_a_valid_checksum_is_not_taken_for_one()
    {
        Forward("CH00 0076 2011 6238 5295 7").ShouldNotContain("IBAN-");
    }

    [Test]
    public void An_iban_stops_before_the_next_word()
    {
        Forward("pay CH93 0076 2011 6238 5295 7 until Friday").ShouldBe("pay IBAN-0001 until Friday");
    }

    [Test]
    public void A_card_number_with_a_valid_luhn_sum_is_a_reference_and_one_without_is_not()
    {
        Forward("card 4111 1111 1111 1111 ok").ShouldBe("card REF-0001 ok");
        Forward("card 4111 1111 1111 1112 ok").ShouldBe("card 4111 1111 1111 1112 ok");
    }

    [Test]
    public void A_swiss_phone_with_a_slash_is_a_phone_and_a_date_range_is_not()
    {
        Forward("call 044/123 45 67 today").ShouldBe("call TEL-0001 today");
        Forward("from 01-12-2026 - 05-12-2026").ShouldBe("from 01-12-2026 - 05-12-2026");
    }

    [Test]
    public void A_phone_without_the_leading_zero_or_plus_and_with_less_than_nine_digits_stays()
    {
        Forward("room 12 34 56 78").ShouldBe("room 12 34 56 78");
        Forward("short 044 123 45").ShouldBe("short 044 123 45");
    }

    [Test]
    public void Trailing_punctuation_is_not_part_of_a_url()
    {
        Forward("see (https://example.org/x), and www.example.com/a!").ShouldBe("see (URL-0001), and URL-0002!");
    }

    [TestCase("Tel:079 123 45 67", "Tel:TEL-0001")]
    [TestCase("Mobile:+41 79 123 45 67", "Mobile:TEL-0001")]
    [TestCase("Tel.: 079 123 45 67 oder Fax:044 123 45 67", "Tel.: TEL-0001 oder Fax:TEL-0002")]
    [TestCase("(Tel:0791234567)", "(Tel:TEL-0001)")]
    public void A_phone_after_a_label_with_a_colon_is_a_phone(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("at 10:0123456789")]
    [TestCase("ratio 3:0123456789")]
    [TestCase("time 12:30:45 and 2026-12-01 08:00:00")]
    [TestCase("range 0123-456 and 12:30")]
    [TestCase("sum CHF 1'250.50, 4711, +5 %")]
    public void A_colon_after_a_digit_still_keeps_a_number_from_being_a_phone(string text)
    {
        Forward(text).ShouldNotContain("TEL-");
    }

    [TestCase("jürg.meier@gmx.ch", "MAIL-0001")]
    [TestCase("info@müller.de", "MAIL-0001")]
    [TestCase("Write to Zoë.Müller@exämple.org.", "Write to MAIL-0001.")]
    [TestCase("anna@example.ch", "MAIL-0001")]
    public void A_mail_address_may_hold_letters_of_any_script(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("See example.com/pfad now", "See URL-0001 now")]
    [TestCase("go to shop.example.co.uk/a/b?c=1.", "go to URL-0001.")]
    [TestCase("(müller.de/seite)", "(URL-0001)")]
    public void A_web_address_without_a_scheme_is_found_when_it_has_a_path(string text, string expected)
    {
        Forward(text).ShouldBe(expected);
    }

    [TestCase("see report.pdf and notes.txt")]
    [TestCase("version 1.2.3 and 1.5/2.0 and and/or")]
    [TestCase("e.g. this/that, i.e. so, km/h, 24/7")]
    [TestCase("file report.pdf, example.com alone")]
    [TestCase("mail anna@example.com/x")]
    public void Names_of_files_numbers_and_words_are_not_taken_for_a_web_address(string text)
    {
        Forward(text).ShouldNotContain("URL-");
    }

    [Test]
    public void The_pattern_match_prints_no_text()
    {
        var matches = PseudonymPatterns.Find("secret@example.ch");

        matches.ShouldHaveSingleItem().ToString().ShouldNotContain("secret");
    }
}
