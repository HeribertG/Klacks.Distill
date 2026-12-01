// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services.Assistant;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class UsageEstimateTests
{
    [TestCase(0, 0)]
    [TestCase(-5, 0)]
    [TestCase(1, 1)]
    [TestCase(3, 1)]
    [TestCase(4, 2)]
    [TestCase(6, 2)]
    [TestCase(7, 3)]
    [TestCase(30000, 10000)]
    public void The_estimate_rounds_up_to_whole_tokens_at_three_characters_each(int chars, int expected)
    {
        UsageEstimate.Tokens(chars).ShouldBe(expected);
    }
}
