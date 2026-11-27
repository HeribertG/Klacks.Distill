// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Persistence;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class LikePatternTests
{
    [TestCase("anna", "%anna%")]
    [TestCase("50%", "%50\\%%")]
    [TestCase("a_b", "%a\\_b%")]
    [TestCase("c:\\temp", "%c:\\\\temp%")]
    [TestCase("\\%_", "%\\\\\\%\\_%")]
    [TestCase("Müller", "%Müller%")]
    public void A_term_becomes_a_contains_pattern_with_its_wildcards_and_escape_character_escaped(string term, string expected)
    {
        LikePattern.Contains(term).ShouldBe(expected);
    }

    [Test]
    public void The_escape_character_is_a_single_backslash()
    {
        LikePattern.EscapeCharacter.ShouldBe("\\");
    }
}
