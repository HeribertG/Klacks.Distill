// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeyTokenRulesTests
{
    private const string Token = "aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1dE";

    [Test]
    public void A_token_is_32_alphanumerics()
    {
        Token.Length.ShouldBe(32);
        MisskeyTokenRules.IsToken(Token).ShouldBeTrue();
        MisskeyTokenRules.IsToken(new string('0', 32)).ShouldBeTrue();
        MisskeyTokenRules.IsToken(new string('Z', 32)).ShouldBeTrue();
    }

    [Test]
    public void A_16_character_native_token_is_never_accepted()
    {
        MisskeyTokenRules.IsToken(Token[..16]).ShouldBeFalse();
    }

    [Test]
    public void The_neighbouring_lengths_are_refused()
    {
        MisskeyTokenRules.IsToken(Token[..31]).ShouldBeFalse();
        MisskeyTokenRules.IsToken(Token + "a").ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1d-")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1d_")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1d ")]
    [TestCase(" B3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1dE")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1dE\n")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1d\n")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1dä")]
    [TestCase("aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1d١")]
    [TestCase("Bearer aB3dE5gH7jK9mN1pQ3sT5vW7yZ9bC1dE")]
    public void A_hyphen_underscore_whitespace_newline_or_non_ascii_is_refused(string? value)
    {
        MisskeyTokenRules.IsToken(value).ShouldBeFalse();
    }
}
