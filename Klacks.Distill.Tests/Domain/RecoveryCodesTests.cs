// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The recovery codes: ten different codes of ten characters from the alphabet without look-alikes, shown as two groups; a typed code
/// ignores letter case, spaces and the separator and is refused for any other character or length.
/// </summary>
[TestFixture]
public class RecoveryCodesTests
{
    [Test]
    public void Ten_different_codes_of_ten_characters_from_the_alphabet_are_made()
    {
        var codes = RecoveryCodes.Generate();

        codes.Count.ShouldBe(RecoveryCodeDefaults.Count);
        codes.Distinct().Count().ShouldBe(RecoveryCodeDefaults.Count);
        foreach (var code in codes)
        {
            code.Length.ShouldBe(RecoveryCodeDefaults.Length + 1);
            code[RecoveryCodeDefaults.GroupLength].ShouldBe(RecoveryCodeDefaults.GroupSeparator);
            RecoveryCodes.Normalize(code).ShouldNotBeNull().All(character => RecoveryCodeDefaults.Alphabet.Contains(character)).ShouldBeTrue();
        }
    }

    [Test]
    public void The_alphabet_has_no_characters_that_are_easy_to_mistake()
    {
        foreach (var character in "01ILOU")
        {
            RecoveryCodeDefaults.Alphabet.ShouldNotContain(character);
        }
    }

    [TestCase("ABCDE-FGH23", "ABCDEFGH23")]
    [TestCase("abcde fgh23", "ABCDEFGH23")]
    [TestCase(" ABCDEFGH23 ", "ABCDEFGH23")]
    [TestCase("ABCDE-FGH2", null)]
    [TestCase("ABCDE-FGH230", null)]
    [TestCase("ABCDE-FGH2O", null)]
    [TestCase("ABCDE_FGH23", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void A_typed_code_ignores_case_spaces_and_the_separator(string? typed, string? expected) =>
        RecoveryCodes.Normalize(typed).ShouldBe(expected);
}
