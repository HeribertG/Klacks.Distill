// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class HackerNewsUserNameTests
{
    private static readonly string ThirtyTwoLetters = new('a', 32);
    private static readonly string ThirtyThreeLetters = new('a', 33);

    [TestCase("pg")]
    [TestCase("Pg")]
    [TestCase("a")]
    [TestCase("dang_2-x")]
    [TestCase("8863")]
    public void Letters_digits_dash_and_underscore_up_to_32_are_accepted(string value) =>
        HackerNewsUserName.IsUserName(value).ShouldBeTrue();

    [Test]
    public void Thirty_two_letters_are_accepted() => HackerNewsUserName.IsUserName(ThirtyTwoLetters).ShouldBeTrue();

    [TestCase("")]
    [TestCase(" ")]
    [TestCase("p g")]
    [TestCase("pg.json")]
    [TestCase("pg/../x")]
    [TestCase("pä")]
    [TestCase("pg\n")]
    [TestCase("%70g")]
    [TestCase(null)]
    public void Other_shapes_are_refused(string? value) => HackerNewsUserName.IsUserName(value).ShouldBeFalse();

    [Test]
    public void Thirty_three_letters_are_refused() => HackerNewsUserName.IsUserName(ThirtyThreeLetters).ShouldBeFalse();

    [Test]
    public void Normalize_trims_but_never_changes_case()
    {
        HackerNewsUserName.Normalize(" Pg ").ShouldBe("Pg");
        HackerNewsUserName.Normalize("pg").ShouldBe("pg");
        HackerNewsUserName.Normalize(" p g ").ShouldBeNull();
        HackerNewsUserName.Normalize(null).ShouldBeNull();
    }
}
