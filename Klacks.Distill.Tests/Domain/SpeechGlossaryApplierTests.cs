// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Speech;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The name list rewrites known mishearings as whole words or phrases only, without regard to letter case, with any white space inside
/// a phrase, in one pass (no chains), only in the languages a rule names; ordinary words and parts of words stay untouched.
/// </summary>
[TestFixture]
public class SpeechGlossaryApplierTests
{
    private const string German = "de";
    private const string English = "en";

    private static string Apply(string text, string language = German) => SpeechGlossaryApplier.Apply(text, language, SpeechGlossaryBuiltIns.All);

    [TestCase("Was kann Distel?", "Was kann Distill?")]
    [TestCase("Öffne die Style bitte", "Öffne Distill bitte")]
    [TestCase("öffne DIE   style", "öffne Distill")]
    [TestCase("Frag Quen und Klaxi.", "Frag Qwen und Klacksy.")]
    [TestCase("Hat Host Point geantwortet?", "Hat Hostpoint geantwortet?")]
    [TestCase("Hallo Todi, was gibt es Neues?", "Hallo Dodi, was gibt es Neues?")]
    [TestCase("Totti", "Dodi")]
    [TestCase("Frag Dudi", "Frag Dodi")]
    public void Known_mishearings_become_the_name(string heard, string expected) => Apply(heard).ShouldBe(expected);

    [TestCase("Die Distelblüte ist lila")]
    [TestCase("Die Stylesheets sind fertig")]
    [TestCase("Ich schicke ein Telegramm")]
    [TestCase("Der Outlook für morgen")]
    [TestCase("Die Totenstille")]
    [TestCase("")]
    public void Ordinary_words_and_parts_of_words_stay(string heard) => Apply(heard).ShouldBe(heard);

    [Test]
    public void A_german_only_mishearing_stays_in_english_speech()
    {
        Apply("the style of the page", English).ShouldBe("the style of the page");
        Apply("Distel", English).ShouldBe("Distel");
        Apply("ha molte doti", "it").ShouldBe("ha molte doti");
    }

    [Test]
    public void An_owner_rule_wins_over_a_built_in_rule_and_applies_in_every_language()
    {
        var rules = new[] { new SpeechGlossaryRule("Distilled", ["Distel"]) }.Concat(SpeechGlossaryBuiltIns.All);

        SpeechGlossaryApplier.Apply("Distel", German, rules).ShouldBe("Distilled");
        SpeechGlossaryApplier.Apply("Distel", English, rules).ShouldBe("Distilled");
    }

    [Test]
    public void The_replacement_runs_once_so_rules_never_chain()
    {
        var rules = new[] { new SpeechGlossaryRule("Beta", ["Alpha"]), new SpeechGlossaryRule("Gamma", ["Beta"]) };

        SpeechGlossaryApplier.Apply("Alpha Beta", English, rules).ShouldBe("Beta Gamma");
    }

    [Test]
    public void Regex_characters_of_a_mishearing_are_literal()
    {
        var rules = new[] { new SpeechGlossaryRule("Cplusplus", ["C++"]), new SpeechGlossaryRule("Dotted", ["a.b"]) };

        SpeechGlossaryApplier.Apply("I like C++ and axb", English, rules).ShouldBe("I like Cplusplus and axb");
    }

    [Test]
    public void A_french_elision_before_a_mishearing_still_matches()
    {
        var rules = new[] { new SpeechGlossaryRule("Distill", ["Destill"]) };

        SpeechGlossaryApplier.Apply("l'Destill est prêt", "fr", rules).ShouldBe("l'Distill est prêt");
    }
}
