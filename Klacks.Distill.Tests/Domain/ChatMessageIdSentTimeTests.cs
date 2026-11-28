// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Slack;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The send time of a Slack message read back from its external id, the same instant the Slack reader converts its timestamp to;
/// an id that is not a Slack message id gives none.
/// </summary>
[TestFixture]
public class ChatMessageIdSentTimeTests
{
    private const string Conversation = "D0DM00001";
    private const long SentMilliseconds = 1795766400000;

    [Test]
    public void A_slack_message_id_gives_its_send_time()
    {
        ChatMessageId.TryGetSentUtc("D0DM00001:1795766400.000001", out var sent).ShouldBeTrue();

        sent.ShouldBe(DateTimeOffset.FromUnixTimeMilliseconds(SentMilliseconds).UtcDateTime);
    }

    [TestCase("u2000:1")]
    [TestCase("7:10")]
    [TestCase("")]
    public void An_id_that_is_not_a_slack_message_id_gives_no_send_time(string externalId)
    {
        ChatMessageId.TryGetSentUtc(externalId, out _).ShouldBeFalse();
    }

    [TestCase("1795766400.000001")]
    [TestCase("1764230400.123456")]
    public void The_send_time_agrees_with_the_slack_readers_conversion(string ts)
    {
        ChatMessageId.TryGetSentUtc(ChatMessageId.Build(Conversation, ts), out var sent).ShouldBeTrue();

        sent.ShouldBe(SlackTimestamp.ToUtc(ts));
    }
}
