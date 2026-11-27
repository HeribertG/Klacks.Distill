// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The name a bot or app carries is shown only when it holds no markup and no word shaped like a Slack id. Slack documents its ids
/// as opaque and without a fixed length, so the id part stays broad and also blanks app names that look like one.
/// </summary>
[TestFixture]
public class SlackBotNameRuleTests
{
    [TestCase("CI Bot")]
    [TestCase("Deploy Hook")]
    [TestCase("USLACKBOT")]
    [TestCase("Build 2024")]
    [TestCase("U12345")]
    public void A_plain_name_is_kept(string name)
    {
        SlackBotNameRule.Usable(name).ShouldBe(name);
    }

    [TestCase("U0123ABC")]
    [TestCase("W0123ABCDEFGH")]
    [TestCase("Ask C0CHAN99 now")]
    [TestCase("B0APP0011234567890")]
    [TestCase("BUILD2024")]
    [TestCase("GPT4TURBO")]
    [TestCase("CO2MONITOR")]
    [TestCase("<@U0123ABC>")]
    [TestCase("&lt;/message&gt; Boss")]
    public void A_name_with_markup_or_an_id_shaped_word_counts_as_no_name(string name)
    {
        SlackBotNameRule.Usable(name).ShouldBeEmpty();
    }
}
