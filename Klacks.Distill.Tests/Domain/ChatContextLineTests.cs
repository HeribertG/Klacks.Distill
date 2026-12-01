// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The send time of a context line: its own time when it carries one (Telegram), else the time inside a Slack id, else none, so a line
/// whose age cannot be told is never used.
/// </summary>
[TestFixture]
public class ChatContextLineTests
{
    private static readonly DateTime Sent = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_line_with_its_own_send_time_gives_it()
    {
        new ChatContextLine("u2000:7", "Anna", "hi", SentUtc: Sent).TryGetSentUtc(out var sent).ShouldBeTrue();

        sent.ShouldBe(Sent);
    }

    [Test]
    public void A_line_without_a_send_time_takes_it_from_a_slack_id()
    {
        new ChatContextLine("D0DM00001:1795766400.000001", "Anna", "hi").TryGetSentUtc(out var sent).ShouldBeTrue();

        sent.ShouldBe(DateTimeOffset.FromUnixTimeSeconds(1795766400).UtcDateTime);
    }

    [Test]
    public void A_line_whose_id_carries_no_time_and_that_has_none_gives_none()
    {
        new ChatContextLine("u2000:7", "Anna", "hi").TryGetSentUtc(out _).ShouldBeFalse();
    }
}
