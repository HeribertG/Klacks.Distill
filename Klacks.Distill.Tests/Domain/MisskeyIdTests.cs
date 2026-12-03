// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeyIdTests
{
    [TestCase("9abcdefghi")]
    [TestCase("9abcdefghi0123456")]
    [TestCase("0123456789abcdef")]
    [TestCase("0a1b2c3d4e5f6a7b8c9d0e1f")]
    [TestCase("g0a1b2c3d4e5f6a7b8c9d0e1")]
    [TestCase("01HZX3Q7M8N9P0R1S2T3V4W5X6")]
    [TestCase("aaaaaaaaaa")]
    [TestCase("AAAAAAAAAA")]
    public void Ids_of_every_format_are_accepted(string value)
    {
        MisskeyId.IsId(value).ShouldBeTrue();
    }

    [Test]
    public void The_lengths_are_the_shortest_and_the_longest_format()
    {
        MisskeyId.MinLength.ShouldBe(10);
        MisskeyId.MaxLength.ShouldBe(26);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("abcdefghi")]
    [TestCase("abcdefghijklmnopqrstuvwxyz0")]
    [TestCase("abcdefghi-")]
    [TestCase("abcdefghi_")]
    [TestCase("abcdefghi ")]
    [TestCase(" abcdefghi")]
    [TestCase("abcdefghi\n")]
    [TestCase("abcdefghij\n")]
    [TestCase("abcdefghi\0")]
    [TestCase("abcdefghiä")]
    [TestCase("abcdefghi١")]
    [TestCase("abcde:ghij")]
    [TestCase("note:abcdefghij")]
    public void Too_short_too_long_and_non_alphanumeric_are_refused(string? value)
    {
        MisskeyId.IsId(value).ShouldBeFalse();
    }
}
