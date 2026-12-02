// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What the voice gets for one sentence: markdown stripped, pseudonym tokens replaced by the withheld word of the language, format
/// characters removed, trimmed; null when nothing speakable is left. The length is not checked here (the route checks the input).
/// </summary>
[TestFixture]
public class SpokenTextPreparerTests
{
    private const int MaxChars = SpeechSynthesisRules.MaxTextChars;

    [Test]
    public void Markdown_and_tokens_are_removed()
    {
        SpokenTextPreparer.Prepare("**Wichtig:** NAME-0003 meldet sich [hier](/x).", "de").ShouldBe("Wichtig: unbekannt meldet sich hier.");
    }

    [Test]
    public void The_withheld_word_is_the_one_of_the_language()
    {
        SpokenTextPreparer.Prepare("MAIL-0001 wrote.", "en").ShouldBe("unknown wrote.");
        SpokenTextPreparer.Prepare("MAIL-0001 a ecrit.", "fr").ShouldBe("inconnu a ecrit.");
        SpokenTextPreparer.Prepare("MAIL-0001 ha scritto.", "it").ShouldBe("sconosciuto ha scritto.");
    }

    [Test]
    public void Bidi_and_zero_width_characters_are_removed()
    {
        SpokenTextPreparer.Prepare("Hal\u200Blo \u202EWelt\u202C.", "de").ShouldBe("Hallo Welt.");
    }

    [Test]
    public void A_token_that_grows_when_replaced_is_still_spoken()
    {
        var text = string.Concat(Enumerable.Repeat("REF-0001 ", MaxChars / "REF-0001 ".Length));

        var prepared = SpokenTextPreparer.Prepare(text, "it");

        prepared.ShouldNotBeNull();
        prepared.ShouldNotContain("REF-0001");
        prepared.Length.ShouldBeGreaterThan(text.Trim().Length);
    }

    [TestCase("---")]
    [TestCase("```")]
    [TestCase("```csharp")]
    [TestCase("|---|---|")]
    [TestCase("   ")]
    [TestCase("\u200B\u200B")]
    public void Only_markup_gives_nothing(string text)
    {
        SpokenTextPreparer.Prepare(text, "de").ShouldBeNull();
    }

    [Test]
    public void Unpaired_emphasis_markers_from_a_sentence_cut_are_removed()
    {
        SpokenTextPreparer.Prepare("**Wichtig: die Frist", "de").ShouldBe("Wichtig: die Frist");
        SpokenTextPreparer.Prepare("l\u00E4uft heute ab.**", "de").ShouldBe("l\u00E4uft heute ab.");
        SpokenTextPreparer.Prepare("`halber Code", "de").ShouldBe("halber Code");
        SpokenTextPreparer.Prepare("## Titel ohne Ende", "de").ShouldBe("Titel ohne Ende");
    }

    [TestCase("NAME\U000E0020-0001")]
    [TestCase("NA\U000E0041ME-0001")]
    [TestCase("NAME\U0001BCA00001")]
    [TestCase("N\U0001D173AME\U0001D17A-0001")]
    [TestCase("NAME\uFE0F-0001")]
    [TestCase("\u039D\u0391\u039C\u0395-0001")]
    [TestCase("NAME,0001")]
    public void A_token_hidden_by_characters_outside_the_basic_plane_is_not_spoken(string token)
    {
        SpokenTextPreparer.Prepare($"Frau {token} kommt.", "de").ShouldBe("Frau unbekannt kommt.");
    }

    [Test]
    public void The_number_half_of_a_token_cut_at_a_sentence_end_is_not_spoken_but_a_lone_prefix_word_and_years_are()
    {
        SpokenTextPreparer.Prepare("0001 kommt morgen vorbei. ", "de").ShouldBe("unbekannt kommt morgen vorbei.");
        SpokenTextPreparer.Prepare("**0001** kommt morgen vorbei.", "de").ShouldBe("unbekannt kommt morgen vorbei.");
        SpokenTextPreparer.Prepare("Das ist meine IBAN.", "de").ShouldBe("Das ist meine IBAN.");
        SpokenTextPreparer.Prepare("Bitte schreibe heute an NAME. ", "de").ShouldBe("Bitte schreibe heute an NAME.");
        SpokenTextPreparer.Prepare("2026 beginnt gut", "de").ShouldBe("2026 beginnt gut");
        SpokenTextPreparer.Prepare("Ruf 0800 an", "de").ShouldBe("Ruf 0800 an");
    }

    [Test]
    public void Accents_stay_in_the_spoken_text()
    {
        SpokenTextPreparer.Prepare("Z\u00FCrich, caf\u00E9 und NAME-0001.", "fr").ShouldBe("Z\u00FCrich, caf\u00E9 und inconnu.");
    }

    [Test]
    public void An_unknown_language_falls_back_to_the_english_word()
    {
        SpokenTextPreparer.Prepare("NAME-0001 spricht.", "xx").ShouldBe("unknown spricht.");
    }
}
