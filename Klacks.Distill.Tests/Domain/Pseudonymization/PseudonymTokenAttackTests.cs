// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using Shouldly;
using static Klacks.Distill.Tests.Domain.Pseudonymization.PseudonymTestSupport;

namespace Klacks.Distill.Tests.Domain.Pseudonymization;

/// <summary>
/// Spellings of a token in foreign text, as an attacker would try them: every spelling the restorer would accept is neutralised in
/// text from a note and never restored; a token with digits of another script is neutralised and counted as unknown; look-alikes with
/// another dash, a no-break space, a zero-width joiner or a Cyrillic letter are no tokens (pinned as they are today, with the residual
/// risk that a model which normalises one to the canonical form gets the real value shown); a token that touches a letter or digit is
/// none; and a token split over chunks of a stream is restored with its possessive ending.
/// </summary>
[TestFixture]
public class PseudonymTokenAttackTests
{
    private const char Hyphen = PseudonymDefaults.NeutralisedSeparator;

    private static readonly PseudonymDictionary People = Dictionary(names: ["Hans Gruber"]);

    [TestCase("name-0001")]
    [TestCase("name_0001")]
    [TestCase("MAIL 0002")]
    [TestCase("TEL0003")]
    [TestCase("Iban-0001")]
    [TestCase("ref‑0004")]
    [TestCase("NAME-0001-1s report")]
    public void A_spelling_the_restorer_accepts_is_neutralised_and_then_restored_to_nothing(string forged)
    {
        var neutralised = PseudonymTokenNeutralizer.Neutralize("see " + forged);
        var map = new PseudonymMap();
        Forward("Hans Gruber a@example.ch +41 44 123 45 67", People, map);

        neutralised.ShouldContain(Hyphen.ToString());
        neutralised.ShouldNotContain("-0001", Case.Sensitive);
        PseudonymRestorer.RestoreText(neutralised, map, out var unknown).ShouldBe(neutralised);
        unknown.ShouldBe(0);
        PseudonymTokenNeutralizer.Neutralize(neutralised).ShouldBe(neutralised);
    }

    [TestCase("NAME-٠٠٠١")]
    [TestCase("NAME-０００１")]
    public void A_token_with_digits_of_another_script_is_neutralised_and_unknown_to_the_restorer(string forged)
    {
        var map = new PseudonymMap();
        Forward("Hans Gruber", People, map);

        PseudonymTokenNeutralizer.Neutralize(forged).ShouldBe("NAME" + Hyphen + forged["NAME-".Length..]);
        PseudonymRestorer.RestoreText(forged, map, out var unknown).ShouldBe(forged);
        unknown.ShouldBe(1);
    }

    [TestCase("NAME–0001")]
    [TestCase("NAME—0001")]
    [TestCase("NAME‒0001")]
    [TestCase("NAME 0001")]
    [TestCase("NA‌ME-0001")]
    [TestCase("NАME-0001")]
    public void A_look_alike_is_no_token_today_and_stays_as_it_is_in_both_directions(string lookalike)
    {
        var map = new PseudonymMap();
        Forward("Hans Gruber", People, map);

        PseudonymTokenNeutralizer.Neutralize(lookalike).ShouldBe(lookalike);
        PseudonymRestorer.RestoreText(lookalike, map, out var unknown).ShouldBe(lookalike);
        unknown.ShouldBe(0);
    }

    [TestCase("xNAME-0001")]
    [TestCase("NAME-0001x")]
    [TestCase("NAME-00012")]
    [TestCase("1NAME-0001")]
    public void A_token_that_touches_a_letter_or_a_digit_is_not_a_token(string text)
    {
        var map = new PseudonymMap();
        Forward("Hans Gruber", People, map);

        PseudonymRestorer.RestoreText(text, map, out var unknown).ShouldBe(text);
        unknown.ShouldBe(0);
    }

    [Test]
    public void A_token_split_into_four_chunks_with_a_possessive_ending_is_restored_whole()
    {
        var map = new PseudonymMap();
        Forward("Hans Gruber", People, map);
        var restorer = new PseudonymStreamRestorer(map);

        var shown = string.Concat(new[] { "NA", "ME-00", "01", "s", " wrote." }.SelectMany(chunk => restorer.Push(chunk)))
            + string.Concat(restorer.Flush());

        shown.ShouldBe("Hans Grubers wrote.");
    }
}
