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

    [TestCase("NAME‑0003")]
    [TestCase("name_0003")]
    [TestCase("MAIL 0002")]
    [TestCase("NAME0001")]
    [TestCase("Name-0001")]
    [TestCase("NAME‑0003-2")]
    [TestCase("NAME-0003x")]
    public void Neutralised_and_loose_forms_are_replaced(string token)
    {
        var result = SpokenTokenFilter.Replace($"Frau {token} kommt.", Word);

        result.ShouldContain(Word);
        result.ShouldNotContain("0003");
        result.ShouldNotContain("0001");
        result.ShouldNotContain("0002");
    }

    [TestCase("NA​ME-0001")]
    [TestCase("NAME​-0001")]
    [TestCase("NAME­0001")]
    [TestCase("NAME‌-0001")]
    [TestCase("NAME⁠-0001")]
    [TestCase("ＮＡＭＥ-0001")]
    [TestCase("NAME-０００１")]
    [TestCase("NAME–0001")]
    [TestCase("NAME 0001")]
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
        PseudonymDefaults.NeutralisedSeparator.ShouldBe('‑');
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
