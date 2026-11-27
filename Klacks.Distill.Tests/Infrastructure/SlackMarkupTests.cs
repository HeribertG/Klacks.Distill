// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SlackMarkupTests
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.Ordinal) { ["U0ANNA01"] = "Anna Example" };

    [TestCase("hi <@U0ANNA01>!", "hi @Anna Example!")]
    [TestCase("hi <@U0BOBB01>", "hi @someone")]
    [TestCase("hi <@W0BOBB01|bob>", "hi @someone")]
    [TestCase("see <#C0CHAN01|ops-team>", "see #ops-team")]
    [TestCase("see <#C0CHAN01>", "see #channel")]
    [TestCase("see <#C0CHAN01|>", "see #channel")]
    [TestCase("<!here> <!channel> <!everyone>", "@here @channel @everyone")]
    [TestCase("<!here|here> now", "@here now")]
    [TestCase("<!subteam^S0TEAM01|@dev-team> please", "@dev-team please")]
    [TestCase("<!subteam^S0TEAM01> please", "@group please")]
    [TestCase("<https://example.org/a?b=1|the doc>", "the doc (https://example.org/a?b=1)")]
    [TestCase("<https://example.org/a>", "https://example.org/a")]
    [TestCase("<mailto:anna@example.org|Anna>", "Anna (mailto:anna@example.org)")]
    [TestCase("plain text without markup", "plain text without markup")]
    [TestCase("<U0RAW001>", "")]
    public void Slack_markup_becomes_readable_text_without_raw_ids(string text, string expected)
    {
        SlackMarkup.Render(text, id => Names.GetValueOrDefault(id)).ShouldBe(expected);
    }

    [Test]
    public void A_channel_label_from_the_text_is_cleaned()
    {
        SlackMarkup.Render("<#C0CHAN01|o‮ps>", _ => null).ShouldBe("#ops");
    }
}
