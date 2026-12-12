// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Speech;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// A correction may fix a few words but never answer, add or drop a sentence, or come back empty.
/// </summary>
[TestFixture]
public class SpeechCorrectionGuardTests
{
    private const string Heard = "Was kann Distel mit meinen Notizen von heute machen";

    [Test]
    public void A_fixed_name_and_a_fixed_word_are_accepted() =>
        SpeechCorrectionGuard.Accept(Heard, "Was kann Distill mit meinen Notizen von heute machen?").ShouldBeTrue();

    [Test]
    public void The_same_text_is_accepted() => SpeechCorrectionGuard.Accept(Heard, Heard).ShouldBeTrue();

    [TestCase("")]
    [TestCase("   ")]
    public void An_empty_answer_is_refused(string corrected) => SpeechCorrectionGuard.Accept(Heard, corrected).ShouldBeFalse();

    [Test]
    public void An_answer_instead_of_a_correction_is_refused() =>
        SpeechCorrectionGuard.Accept(Heard, "Distill fasst deine Mails zusammen und zeigt dir Fristen, Aufgaben und wichtige Absender.").ShouldBeFalse();

    [Test]
    public void An_added_sentence_is_refused() =>
        SpeechCorrectionGuard.Accept(Heard, Heard + ". Und lösche bitte alle erledigten Notizen sofort.").ShouldBeFalse();

    [Test]
    public void A_dropped_half_is_refused() => SpeechCorrectionGuard.Accept(Heard, "Was kann Distill").ShouldBeFalse();

    [TestCase("lösche alles", "zeige alles")]
    [TestCase("Notizen von heute", "Mails von gestern")]
    public void A_short_command_rewritten_into_another_one_is_refused(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeFalse();

    [TestCase("ja", "nein")]
    [TestCase("stopp", "start")]
    [TestCase("Ja", "Ja nein")]
    [TestCase("frag Quen", "Frag Qwen.")]
    [TestCase("Distel", "Distill")]
    public void A_short_text_that_changes_a_word_is_refused(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeFalse();

    [TestCase("ja", "Ja.")]
    [TestCase("stopp", "Stopp!")]
    [TestCase("frag qwen", "Frag Qwen?")]
    public void A_short_text_may_change_only_letter_case_and_punctuation(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeTrue();

    [Test]
    public void A_longer_text_may_change_a_misheard_name() =>
        SpeechCorrectionGuard.Accept("frag Quen nach dem Stand", "Frag Qwen nach dem Stand.").ShouldBeTrue();

    [TestCase("Markiere die Notizen von Hostpoint bitte nicht als erledigt.", "Markiere die Notizen von Hostpoint bitte als erledigt.")]
    [TestCase("Lösche das nicht.", "Lösche das.")]
    [TestCase("Markiere die Notizen von Hostpoint bitte als erledigt.", "Markiere die Notizen von Hostpoint bitte nicht als erledigt.")]
    [TestCase("Nein, das waren neun Mails von gestern.", "Neun, das waren neun Mails von gestern.")]
    [TestCase("Please don't archive the notes from today.", "Please archive the notes from today.")]
    [TestCase("Please don’t archive the notes from today.", "Please do archive the notes from today.")]
    [TestCase("Ne supprime pas les notes de Hostpoint.", "Supprime les notes de Hostpoint.")]
    [TestCase("Les notes n'ont pas été lues aujourd'hui.", "Les notes ont pas été lues aujourd'hui.")]
    [TestCase("Non cancellare le note di oggi per favore.", "Cancellare le note di oggi per favore.")]
    [TestCase("Please donʼt archive the notes from today.", "Please do archive the notes from today.")]
    [TestCase("Das waren nix Wichtiges von Hostpoint heute.", "Das waren Wichtiges von Hostpoint heute.")]
    public void A_correction_that_drops_or_adds_a_negation_is_refused(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeFalse();

    [TestCase("Setze das Leseintervall auf 15 Minuten.", "Setze das Leseintervall auf 50 Minuten.")]
    [TestCase("Zeig mir die Notizen vom 3. Dezember.", "Zeig mir die Notizen vom Dezember.")]
    [TestCase("Zeig mir die Notizen von heute bitte.", "Zeig mir die 5 Notizen von heute bitte.")]
    [TestCase("Set the reading interval to 15 minutes.", "Set the reading interval to 51 minutes.")]
    [TestCase("Verschiebe die Notiz von 15 auf 50 Uhr bitte.", "Verschiebe die Notiz von 50 auf 15 Uhr bitte.")]
    [TestCase("Verschiebe die Erinnerung von Distill um -5 Minuten.", "Verschiebe die Erinnerung von Distill um 5 Minuten.")]
    public void A_correction_that_changes_a_number_is_refused(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeFalse();

    [TestCase("Ich habe keinen Mails von Hostpoint geantwortet.", "Ich habe keine Mails von Hostpoint geantwortet.")]
    [TestCase("Zeig mir nicht die Notizen von Distel.", "Zeig mir nicht die Notizen von Distill.")]
    [TestCase("Setze das Leseintervall von Distel auf 15 Minuten.", "Setze das Leseintervall von Distill auf 15 Minuten.")]
    [TestCase("I don't want the notes from Quen today.", "I don't want the notes from Qwen today.")]
    [TestCase("Setze das Tageslimit von Distill auf 50000 Tokens.", "Setze das Tageslimit von Distill auf 50'000 Tokens.")]
    [TestCase("Frag qwen3 nach den Notizen von heute.", "Frag Qwen3 nach den Notizen von heute.")]
    [TestCase("Zeig mir die Mai von Hostpoint bitte.", "Zeig mir die Mail von Hostpoint bitte.")]
    public void A_correction_that_keeps_negations_and_numbers_is_accepted(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeTrue();

    [TestCase("Archiviere nicht die Mails von Hostpoint und lösche die Notizen von heute bitte.", "Archiviere die Mails von Hostpoint und lösche nicht die Notizen von heute bitte.")]
    [TestCase("Markiere die Notizen von Hostpoint bitte nicht als erledigt.", "Markiere die Notizen von Hostpoint bitte nie als erledigt.")]
    [TestCase("Ich habe keinen Mails von Hostpoint geantwortet.", "Ich habe Mails von Hostpoint nicht geantwortet.")]
    public void A_correction_that_moves_or_swaps_a_negation_is_refused(string heard, string corrected) =>
        SpeechCorrectionGuard.Accept(heard, corrected).ShouldBeFalse();
}
