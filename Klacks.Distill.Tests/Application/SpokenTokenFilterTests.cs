// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// No pseudonym token is ever spoken: a canonical token (prefix, hyphen, four digits, an optional name part and possessive s) and every
/// form the neutraliser recognises (underscore, space, the neutralised hyphen, no separator, any letter case) is replaced by the
/// withheld word; words that only start like a prefix, and numbers without a prefix, stay.
/// </summary>
[TestFixture]
public class SpokenTokenFilterTests
{
    private const string Word = "unbekannt";

    [TestCase("NAME-0003", "Frau unbekannt kommt.")]
    [TestCase("MAIL-0001", "Frau unbekannt kommt.")]
    [TestCase("NAME-0003-1", "Frau unbekannt kommt.")]
    [TestCase("NAME-0003s", "Frau unbekannt kommt.")]
    [TestCase("TEL-0042", "Frau unbekannt kommt.")]
    [TestCase("URL-0007", "Frau unbekannt kommt.")]
    [TestCase("IBAN-0100", "Frau unbekannt kommt.")]
    [TestCase("AHV-0100", "Frau unbekannt kommt.")]
    [TestCase("REF-0001", "Frau unbekannt kommt.")]
    public void A_canonical_token_is_replaced(string token, string expected)
    {
        SpokenTokenFilter.Replace($"Frau {token} kommt.", Word).ShouldBe(expected);
    }

    [TestCase("NAME\u20110003")]
    [TestCase("name_0003")]
    [TestCase("MAIL 0002")]
    [TestCase("NAME0001")]
    [TestCase("Name-0001")]
    [TestCase("NAME\u20110003-2")]
    [TestCase("NAME-0003x")]
    public void Neutralised_and_loose_forms_are_replaced(string token)
    {
        var result = SpokenTokenFilter.Replace($"Frau {token} kommt.", Word);

        result.ShouldContain(Word);
        result.ShouldNotContain("0003");
        result.ShouldNotContain("0001");
        result.ShouldNotContain("0002");
    }

    [TestCase("NA\u200BME-0001")]
    [TestCase("NAME\u200B-0001")]
    [TestCase("NAME\u00AD0001")]
    [TestCase("NAME\u200C-0001")]
    [TestCase("NAME\u2060-0001")]
    [TestCase("\uFF2E\uFF21\uFF2D\uFF25-0001")]
    [TestCase("NAME-\uFF10\uFF10\uFF10\uFF11")]
    [TestCase("NAME\u20130001")]
    [TestCase("NAME\u00A00001")]
    [TestCase("NAME  0001")]
    [TestCase("NAME - 0001")]
    [TestCase("MAIL.0001")]
    [TestCase("NAME:0001")]
    [TestCase("NAME\n0001")]
    public void Invisible_look_alike_and_loose_separator_forms_are_replaced(string token)
    {
        var result = SpokenTokenFilter.Replace($"Frau {token} kommt.", Word);

        result.ShouldBe("Frau unbekannt kommt.");
    }

    [TestCase("\u039D\u0391\u039C\u0395-0001")]
    [TestCase("N\u0410ME-0001")]
    [TestCase("N\u0410M\u0415-0001")]
    [TestCase("\u0130BAN-0001")]
    [TestCase("\u0131BAN-0001")]
    [TestCase("TE\u013F-0001")]
    [TestCase("\u0274AME-0001")]
    [TestCase("NAME,0001")]
    [TestCase("NAME+0001")]
    [TestCase("NAME~0001")]
    [TestCase("NAME(0001")]
    [TestCase("NAME)0001")]
    [TestCase("NAME'0001")]
    [TestCase("NAME=0001")]
    [TestCase("NAME\\0001")]
    [TestCase("NAME\u00B70001")]
    [TestCase("NAME\u20220001")]
    [TestCase("NAME\u28000001")]
    [TestCase("NAME\u31640001")]
    [TestCase("NAME\uFE0F-0001")]
    [TestCase("NAME-\u034F0001")]
    [TestCase("NA\u034FME-0001")]
    [TestCase("NAME\U000E0100-0001")]
    [TestCase("NAME\U000E0020-0001")]
    [TestCase("NA\U000E0041ME-0001")]
    [TestCase("NAME\U0001BCA00001")]
    [TestCase("NAME\U0001D173-0001")]
    [TestCase("N\u00C4ME-0001")]
    [TestCase("NAME-0001\uFE0F")]
    public void Confusable_unusual_separator_and_combining_mark_forms_are_replaced(string token)
    {
        var result = SpokenTokenFilter.Replace($"Frau {token} kommt.", Word);

        result.ShouldStartWith("Frau unbekannt");
        result.ShouldNotContain("0001");
        result.ShouldEndWith(" kommt.");
    }

    [Test]
    public void Letters_with_accents_stay_in_the_spoken_text()
    {
        SpokenTokenFilter.Replace("Z\u00FCrich und caf\u00E9 mit NAME-0001.", Word).ShouldBe("Z\u00FCrich und caf\u00E9 mit unbekannt.");
    }

    [Test]
    public void A_prefix_standing_alone_at_the_end_is_replaced_but_only_in_capitals()
    {
        SpokenTokenFilter.Replace("Bitte schreibe heute an NAME", Word).ShouldBe("Bitte schreibe heute an unbekannt");
        SpokenTokenFilter.Replace("Bitte schreibe heute an NAME.", Word).ShouldBe("Bitte schreibe heute an unbekannt");
        SpokenTokenFilter.Replace("Bitte schreibe heute an NAME \n", Word).ShouldBe("Bitte schreibe heute an unbekannt");
        SpokenTokenFilter.Replace("Schick mir bitte eine Mail.", Word).ShouldBe("Schick mir bitte eine Mail.");
        SpokenTokenFilter.Replace("Schick mir bitte die NAMES", Word).ShouldBe("Schick mir bitte die NAMES");
    }

    [Test]
    public void A_text_starting_with_the_digits_of_a_token_is_replaced()
    {
        SpokenTokenFilter.Replace("0001 kommt morgen vorbei.", Word).ShouldBe("unbekannt kommt morgen vorbei.");
        SpokenTokenFilter.Replace("0001-2 kommt morgen vorbei.", Word).ShouldBe("unbekannt kommt morgen vorbei.");
        SpokenTokenFilter.Replace("0001s Chef kommt.", Word).ShouldBe("unbekannt Chef kommt.");
        SpokenTokenFilter.Replace("Heute 0001 Dinge.", Word).ShouldBe("Heute 0001 Dinge.");
        SpokenTokenFilter.Replace("00012 kommt.", Word).ShouldBe("00012 kommt.");
    }

    [Test]
    public void A_lone_surrogate_does_not_throw_and_a_token_next_to_it_is_still_replaced()
    {
        SpokenTokenFilter.Replace("a\ud800b NAME-0001 \udc00", Word).ShouldBe("ab unbekannt ");
    }

    [Test]
    public void Adversarial_input_of_the_longest_sentence_is_matched_fast()
    {
        var text = string.Concat(Enumerable.Repeat("NAME - - ", 45));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        SpokenTokenFilter.Replace(text, Word);

        clock.ElapsedMilliseconds.ShouldBeLessThan(500);
    }

    [TestCase("NAMES sind wichtig")]
    [TestCase("Tel. 044 123 45 67")]
    [TestCase("URLaub ab 12.12.")]
    [TestCase("Referenz 12 und 4711")]
    [TestCase("am 2026-12-02 um 10:00")]
    [TestCase("NAME-00031 ist keine Marke")]
    public void Words_and_numbers_that_are_no_tokens_stay(string text)
    {
        SpokenTokenFilter.Replace(text, Word).ShouldBe(text);
    }

    [Test]
    public void Several_tokens_in_one_text_are_all_replaced()
    {
        SpokenTokenFilter.Replace("NAME-0001 schrieb an MAIL-0002 und NAME-0001s Chef.", Word).ShouldBe("unbekannt schrieb an unbekannt und unbekannt Chef.");
    }

    [Test]
    public void The_neutralised_separator_matches_the_pseudonymisation_constant()
    {
        PseudonymDefaults.NeutralisedSeparator.ShouldBe('\u2011');
    }

    [TestCase("de", "unbekannt")]
    [TestCase("en", "unknown")]
    [TestCase("fr", "inconnu")]
    [TestCase("it", "sconosciuto")]
    public void The_withheld_word_follows_the_language(string language, string expected)
    {
        SpeechSynthesisRules.WithheldWord[language].ShouldBe(expected);
        SpeechRules.Languages.ShouldAllBe(code => SpeechSynthesisRules.WithheldWord.ContainsKey(code));
    }
}
