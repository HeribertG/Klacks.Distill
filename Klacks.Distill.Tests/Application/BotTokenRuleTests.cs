// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.OwnerNotifications;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The shape rules for the owner's bot token and the bot's public name: nothing that could change a web address passes.
/// </summary>
[TestFixture]
public class BotTokenRuleTests
{
    private const string Digits = "123456789";
    private const string Tail = "AAEhBP0av28H-marker0123456789abcdefg";

    [TestCase(Digits + ":" + Tail)]
    [TestCase("12345:" + "abcdefghijklmnopqrstuvwxyzABCD_-0123")]
    public void A_token_of_the_usual_shape_is_valid(string token)
    {
        BotTokenRule.IsValid(token).ShouldBeTrue();
    }

    [TestCase("1234:" + Tail)]
    [TestCase(Digits + ":short")]
    [TestCase(Digits + Tail)]
    [TestCase(Digits + ":..abcdefghijklmnopqrstuvwxyzABCD")]
    [TestCase(Digits + ":abcdefghij/lmnopqrstuvwxyzABCDEFG")]
    [TestCase(Digits + ":abcdefghij?lmnopqrstuvwxyzABCDEFG")]
    [TestCase(Digits + ":abcdefghij#lmnopqrstuvwxyzABCDEFG")]
    [TestCase(Digits + ":abcdefghij lmnopqrstuvwxyzABCDEFG")]
    [TestCase(Digits + ":abcdefghij%2Flmnopqrstuvwxyz0123456")]
    [TestCase(" " + Digits + ":" + Tail)]
    [TestCase(Digits + ":" + Tail + "\n")]
    [TestCase("")]
    [TestCase(null)]
    public void A_token_that_could_change_the_address_or_is_not_a_token_is_refused(string? token)
    {
        BotTokenRule.IsValid(token).ShouldBeFalse();
    }

    [TestCase("my_distill_bot", true)]
    [TestCase("Bot12", true)]
    [TestCase("abcd", false)]
    [TestCase("a-b-c-d-e", false)]
    [TestCase("my distill bot", false)]
    [TestCase("my_distill_bot\n", false)]
    [TestCase("bot/../x", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void The_bot_name_rule_accepts_only_letters_digits_and_underscores(string? name, bool valid)
    {
        BotUserNameRule.IsValid(name).ShouldBe(valid);
    }

    [Test]
    public void A_bot_name_of_thirty_two_characters_is_the_longest()
    {
        BotUserNameRule.IsValid(new string('a', 32)).ShouldBeTrue();
        BotUserNameRule.IsValid(new string('a', 33)).ShouldBeFalse();
    }
}
