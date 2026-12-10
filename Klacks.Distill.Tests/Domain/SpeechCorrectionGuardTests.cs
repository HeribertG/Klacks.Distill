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
}
