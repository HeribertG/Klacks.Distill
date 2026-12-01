// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Only a plain code reaches the model as the last error of an account; anything else, a trailing line break included, becomes the
/// neutral code. The released gist kinds cannot be changed from outside.
/// </summary>
[TestFixture]
public class AssistantAccountErrorRuleTests
{
    [TestCase("SlackRateLimited", "SlackRateLimited")]
    [TestCase("x", "x")]
    [TestCase("code\n", AssistantAccountErrorRule.OtherCode)]
    [TestCase("code with space", AssistantAccountErrorRule.OtherCode)]
    [TestCase("anna@example.org", AssistantAccountErrorRule.OtherCode)]
    [TestCase("1code", AssistantAccountErrorRule.OtherCode)]
    public void Only_a_plain_code_passes(string stored, string expected)
    {
        AssistantAccountErrorRule.Normalize(stored).ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void An_empty_error_is_no_error(string? stored)
    {
        AssistantAccountErrorRule.Normalize(stored).ShouldBeNull();
    }

    [Test]
    public void The_released_gist_kinds_are_not_a_writable_array()
    {
        AssistantGistRule.ReleasedKinds.ShouldNotBeOfType<NoteGistKind[]>();
        ((IList<NoteGistKind>)AssistantGistRule.ReleasedKinds).IsReadOnly.ShouldBeTrue();
    }
}
