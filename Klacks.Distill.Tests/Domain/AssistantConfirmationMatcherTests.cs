// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// Only a whole message of the fixed list confirms the open card: white space at both ends, case and punctuation at the end do not
/// matter; a longer sentence, an invisible character or a negative word never confirms.
/// </summary>
[TestFixture]
public class AssistantConfirmationMatcherTests
{
    [TestCase("ja")]
    [TestCase("Ja!")]
    [TestCase(" yes. ")]
    [TestCase("Sì")]
    [TestCase("si")]
    [TestCase("JA BITTE")]
    [TestCase("ja, mach")]
    [TestCase("oui, vas-y !")]
    [TestCase("sì, fallo")]
    [TestCase("Bestätigt.")]
    [TestCase("do it")]
    [TestCase("confirme")]
    [TestCase("conferma")]
    [TestCase("OK")]
    [TestCase("okay!!")]
    [TestCase("ja! !")]
    public void Yes_words_in_four_languages_match_after_trim_case_and_trailing_punctuation(string message) =>
        AssistantConfirmationMatcher.IsConfirmation(message).ShouldBeTrue();

    [Test]
    public void A_decomposed_accent_matches_like_the_composed_one() =>
        AssistantConfirmationMatcher.IsConfirmation("si\u0300").ShouldBeTrue();

    [TestCase("ja, aber erst morgen")]
    [TestCase("yes, and also switch off the budget")]
    [TestCase("ja ja")]
    [TestCase("okay, und was noch?")]
    [TestCase("jawohl")]
    public void A_yes_inside_a_longer_sentence_does_not_match(string message) =>
        AssistantConfirmationMatcher.IsConfirmation(message).ShouldBeFalse();

    [TestCase("nein")]
    [TestCase("no")]
    [TestCase("abbrechen")]
    [TestCase("cancel")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("!!!")]
    [TestCase(null)]
    public void No_words_and_empty_messages_do_not_confirm(string? message) =>
        AssistantConfirmationMatcher.IsConfirmation(message).ShouldBeFalse();

    [TestCase("j\u200Ba")]
    [TestCase("\u200Bja")]
    [TestCase("ja\u200B")]
    [TestCase("\u202Eja")]
    [TestCase("ja\u200F")]
    [TestCase("\uFEFFyes")]
    public void Zero_width_and_bidi_characters_do_not_make_a_match(string message) =>
        AssistantConfirmationMatcher.IsConfirmation(message).ShouldBeFalse();
}
