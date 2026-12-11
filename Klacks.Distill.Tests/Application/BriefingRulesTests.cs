// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class BriefingRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 13, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 11);

    [Test]
    public void Without_a_mark_the_window_starts_24_hours_back_and_the_briefing_is_due()
    {
        BriefingWindowRule.SinceUtc(null, Now).ShouldBe(Now.AddHours(-24));
        BriefingWindowRule.IsDue(null, Now, BriefingDefaults.PauseHours).ShouldBeTrue();
    }

    [Test]
    public void A_mark_in_the_future_counts_as_no_mark_for_the_window()
    {
        BriefingWindowRule.SinceUtc(Now.AddHours(1), Now).ShouldBe(Now.AddHours(-24));
    }

    [Test]
    public void A_mark_older_than_seven_days_counts_as_seven_days_back()
    {
        BriefingWindowRule.SinceUtc(Now.AddDays(-30), Now).ShouldBe(Now.AddDays(-7));
    }

    [Test]
    public void The_window_starts_at_the_mark()
    {
        var mark = Now.AddHours(-5);

        BriefingWindowRule.SinceUtc(mark, Now).ShouldBe(mark);
    }

    [TestCase(-179, false)]
    [TestCase(-180, true)]
    [TestCase(-600, true)]
    public void The_briefing_is_due_once_the_pause_since_the_mark_is_over(int minutes, bool due)
    {
        BriefingWindowRule.IsDue(Now.AddMinutes(minutes), Now, 3).ShouldBe(due);
    }

    [Test]
    public void Seen_stores_the_end_of_the_shown_window_never_a_time_after_now()
    {
        var shown = new DateTimeOffset(Now.AddMinutes(-2));

        BriefingWindowRule.SeenUtc(shown, Now).ShouldBe(Now.AddMinutes(-2));
        BriefingWindowRule.SeenUtc(new DateTimeOffset(Now.AddDays(3)), Now).ShouldBe(Now);
        BriefingWindowRule.SeenUtc(null, Now).ShouldBe(Now);
    }

    [TestCase(null, BriefingDefaults.PauseHours)]
    [TestCase(0, BriefingDefaults.PauseHours)]
    [TestCase(25, BriefingDefaults.PauseHours)]
    [TestCase(1, 1)]
    [TestCase(24, 24)]
    public void The_pause_is_the_stored_one_inside_the_range_else_the_default(int? stored, int expected)
    {
        BriefingPauseRule.Resolve(stored).ShouldBe(expected);
    }

    [Test]
    public void Urgent_points_come_first_then_grouped_by_sender_and_the_topic_stands_in_for_a_missing_sentence()
    {
        var notes = new[]
        {
            Note("Zoe", 2, null, "Zoe sends the newsletter.", 1),
            Note("anna", 3, null, null, 2),
            Note("Bert", 5, null, "Bert needs the key today.", 3),
            Note("Anna", 2, Today, "Anna's invoice is due today.", 4),
            Note("Anna", 3, null, "Anna asks about Friday.", 5),
        };

        var points = BriefingPointOrder.Arrange(notes, Today);

        points.Select(point => point.Text).ShouldBe(
        [
            "Anna's invoice is due today.", "Bert needs the key today.", "Anna asks about Friday.", "Topic 2", "Zoe sends the newsletter.",
        ]);
        points.Select(point => point.Urgent).ShouldBe([true, true, false, false, false]);
        points.Single(point => point.Text == "Topic 2").FromSentence.ShouldBeFalse();
        points.First().FromSentence.ShouldBeTrue();
    }

    [Test]
    public void Sender_names_and_topics_lose_bidirectional_controls_and_a_long_name_is_cut()
    {
        var note = new BriefingNote(
            Guid.NewGuid(), Now, MessagePlatform.Mail, Guid.NewGuid(), "Mailbox", new string('x', 100) + "\u202E", "Top" + "\u202E" + "ic", null, 2, null);

        var point = BriefingPointOrder.Arrange([note], Today).Single();

        point.SenderName.Length.ShouldBe(BriefingDefaults.SenderChars);
        point.Text.ShouldBe("Topic");
    }

    private static BriefingNote Note(string sender, int importance, DateOnly? deadline, string? briefing, int minute) => new(
        Guid.NewGuid(), Now.AddMinutes(-60 + minute), MessagePlatform.Mail, Guid.NewGuid(), "Mailbox", sender, $"Topic {minute}", briefing, importance, deadline);
}
