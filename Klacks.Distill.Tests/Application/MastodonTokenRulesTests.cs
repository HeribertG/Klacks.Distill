// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class MastodonTokenRulesTests
{
    private const string UrlSafeToken = "Ab3_-Ab3_-Ab3_-Ab3_-Ab3_-Ab3_-Ab3_-Ab3_-Ab3";
    private const int ShortLength = 15;
    private const int MinimumLength = 16;
    private const int MaximumLength = 200;
    private const int OverMaximumLength = 201;

    [Test]
    public void A_token_of_43_url_safe_characters_is_accepted()
    {
        UrlSafeToken.Length.ShouldBe(43);

        MastodonTokenRules.IsToken(UrlSafeToken).ShouldBeTrue();
    }

    [TestCase(MinimumLength)]
    [TestCase(MaximumLength)]
    public void The_shortest_and_the_longest_token_are_accepted(int length)
    {
        MastodonTokenRules.IsToken(new string('a', length)).ShouldBeTrue();
    }

    [Test]
    public void Fifteen_characters_two_hundred_and_one_characters_an_inner_space_a_tab_a_newline_and_a_non_ascii_character_are_refused()
    {
        MastodonTokenRules.IsToken(new string('a', ShortLength)).ShouldBeFalse();
        MastodonTokenRules.IsToken(new string('a', OverMaximumLength)).ShouldBeFalse();
        MastodonTokenRules.IsToken("aaaaaaaa aaaaaaaa").ShouldBeFalse();
        MastodonTokenRules.IsToken("aaaaaaaa\taaaaaaaa").ShouldBeFalse();
        MastodonTokenRules.IsToken("aaaaaaaaaaaaaaaa\n").ShouldBeFalse();
        MastodonTokenRules.IsToken("aaaaaaaa\naaaaaaaa").ShouldBeFalse();
        MastodonTokenRules.IsToken("aaaaaaaaaaaaaaaä").ShouldBeFalse();
        MastodonTokenRules.IsToken(string.Empty).ShouldBeFalse();
        MastodonTokenRules.IsToken(null).ShouldBeFalse();
    }

    [Test]
    public void Surrounding_spaces_are_trimmed()
    {
        MastodonTokenRules.Normalize($"  {UrlSafeToken}  ").ShouldBe(UrlSafeToken);
        MastodonTokenRules.IsToken($"  {UrlSafeToken}  ").ShouldBeTrue();
    }

    [Test]
    public void A_token_over_the_input_limit_is_refused_even_when_padded_with_spaces()
    {
        MastodonTokenRules.IsToken(UrlSafeToken + new string(' ', FieldLimits.SecretInputLength)).ShouldBeFalse();
    }
}
