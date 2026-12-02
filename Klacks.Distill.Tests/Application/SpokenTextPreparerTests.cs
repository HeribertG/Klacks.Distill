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
        SpokenTextPreparer.Prepare("Hal​lo ‮Welt‬.", "de").ShouldBe("Hallo Welt.");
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
    [TestCase("​​")]
    public void Only_markup_gives_nothing(string text)
    {
        SpokenTextPreparer.Prepare(text, "de").ShouldBeNull();
    }

    [Test]
    public void Unpaired_emphasis_markers_from_a_sentence_cut_are_removed()
    {
        SpokenTextPreparer.Prepare("**Wichtig: die Frist", "de").ShouldBe("Wichtig: die Frist");
        SpokenTextPreparer.Prepare("läuft heute ab.**", "de").ShouldBe("läuft heute ab.");
        SpokenTextPreparer.Prepare("`halber Code", "de").ShouldBe("halber Code");
        SpokenTextPreparer.Prepare("## Titel ohne Ende", "de").ShouldBe("Titel ohne Ende");
    }

    [Test]
    public void An_unknown_language_falls_back_to_the_english_word()
    {
        SpokenTextPreparer.Prepare("NAME-0001 spricht.", "xx").ShouldBe("unknown spricht.");
    }
}
