// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The markdown stripper ported from Klacks.Api: formatting characters go, the content stays, so the voice reads words and never
/// "Raute" or "Stern".
/// </summary>
[TestFixture]
public class TtsTextSanitizerTests
{
    [Test]
    public void Headings_lose_the_hash_markers()
    {
        TtsTextSanitizer.Sanitize("### Die Ansicht Bestellungen\nText dazu.").ShouldBe("Die Ansicht Bestellungen\nText dazu.");
    }

    [Test]
    public void Bold_and_italic_keep_their_content()
    {
        TtsTextSanitizer.Sanitize("Die **versiegelte Bestellung** ist *unveränderlich*.").ShouldBe("Die versiegelte Bestellung ist unveränderlich.");
    }

    [Test]
    public void Inline_code_and_links_keep_their_labels()
    {
        TtsTextSanitizer.Sanitize("Der Button `Speichern` öffnet [die Planung](/workplace/schedule).").ShouldBe("Der Button Speichern öffnet die Planung.");
    }

    [Test]
    public void List_bullets_and_quotes_lose_their_markers()
    {
        TtsTextSanitizer.Sanitize("- Erster Punkt\n- Zweiter Punkt\n> Hinweis").ShouldBe("Erster Punkt\nZweiter Punkt\nHinweis");
    }

    [Test]
    public void Code_fences_lose_the_fence_lines_but_keep_the_text()
    {
        var result = TtsTextSanitizer.Sanitize("Vorher\n```text\nInhalt\n```\nNachher");

        result.ShouldContain("Inhalt");
        result.ShouldNotContain("```");
    }

    [Test]
    public void Table_pipes_become_spaces_and_the_separator_row_goes()
    {
        var result = TtsTextSanitizer.Sanitize("| Spalte A | Spalte B |\n|---|---|\n| Wert 1 | Wert 2 |");

        result.ShouldNotContain("|");
        result.ShouldNotContain("---");
        result.ShouldContain("Spalte A");
        result.ShouldContain("Wert 2");
    }

    [Test]
    public void Images_keep_their_alt_text_and_rules_go()
    {
        TtsTextSanitizer.Sanitize("![Logo](a.png)\n---\n__stark__").ShouldBe("Logo\n\nstark");
    }

    [Test]
    public void Three_or_more_line_breaks_shrink_to_two()
    {
        TtsTextSanitizer.Sanitize("Eins.\n\n\n\nZwei.").ShouldBe("Eins.\n\nZwei.");
    }

    [Test]
    public void Plain_text_stays_untouched()
    {
        TtsTextSanitizer.Sanitize("Ganz normaler Satz ohne Formatierung.").ShouldBe("Ganz normaler Satz ohne Formatierung.");
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Blank_text_comes_back_as_it_is(string text)
    {
        TtsTextSanitizer.Sanitize(text).ShouldBe(text);
    }
}
