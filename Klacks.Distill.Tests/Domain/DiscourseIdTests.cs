// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class DiscourseIdTests
{
    [TestCase("1")]
    [TestCase("2073413")]
    [TestCase("999999999999999999")]
    public void Ids_of_1_to_18_digits_without_leading_zero_are_accepted(string value)
    {
        DiscourseId.IsId(value).ShouldBeTrue();
        DiscourseId.MaxLength.ShouldBe(18);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("0")]
    [TestCase("012")]
    [TestCase("-1")]
    [TestCase("+1")]
    [TestCase(" 1")]
    [TestCase("1 ")]
    [TestCase("1a")]
    [TestCase("1.5")]
    [TestCase("١٢")]
    [TestCase("1000000000000000000")]
    public void Zero_sign_letters_and_19_digits_are_refused(string? value) => DiscourseId.IsId(value).ShouldBeFalse();
}
