// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The trust boundary of one Discourse notification list: which types are addressed, what is dropped, what is read from where, and
/// that the page is full only with a whole page before filtering.
/// </summary>
[TestFixture]
public class DiscourseNotificationMapperTests
{
    [Test]
    public void Types_1_2_3_6_map_to_mention_reply_mention_direct()
    {
        var page = Page(
            DiscourseTestJson.NotificationNode(11, type: 1, postId: 101),
            DiscourseTestJson.NotificationNode(12, type: 2, postId: 102),
            DiscourseTestJson.NotificationNode(13, type: 3, postId: 103),
            DiscourseTestJson.NotificationNode(14, type: 6, postId: 104));

        page.Items.Select(item => item.Kind).ShouldBe(
        [
            NetworkNotificationKind.Mention, NetworkNotificationKind.Reply, NetworkNotificationKind.Mention,
            NetworkNotificationKind.DirectMessage,
        ]);
        page.Items.Select(item => item.Id).ShouldBe(["11", "12", "13", "14"]);
        page.Items.Select(item => item.PostId).ShouldBe(["101", "102", "103", "104"]);
        page.Dropped.ShouldBe(0);
        page.Full.ShouldBeFalse();
    }

    [Test]
    public void Other_types_and_items_without_post_id_are_dropped()
    {
        var page = Page(
            DiscourseTestJson.NotificationNode(21, type: 5),
            DiscourseTestJson.NotificationNode(22, type: 7, postId: null),
            DiscourseTestJson.NotificationNode(23, type: 15),
            DiscourseTestJson.NotificationNode(24, type: 29),
            DiscourseTestJson.NotificationNode(25, type: 1, postId: null),
            DiscourseTestJson.NotificationNode(26, type: 2, postId: 0),
            DiscourseTestJson.NotificationNode(27, type: 1, postId: 301));

        page.Items.Select(item => item.Id).ShouldBe(["27"]);
        page.SeenIds.ShouldBe(["21", "22", "23", "24", "25", "26", "27"]);
        page.Dropped.ShouldBe(2);
    }

    [Test]
    public void The_display_username_is_never_used()
    {
        var page = Page(DiscourseTestJson.NotificationNode(31, type: 2, originalUserName: "bob", displayUserName: "3 replies"));

        page.Items.Single().OriginalUserName.ShouldBe("bob");
    }

    [Test]
    public void A_bad_date_id_or_type_drops_the_item()
    {
        var badType = DiscourseTestJson.NotificationNode(43);
        badType["notification_type"] = "1";
        var page = Page(
            DiscourseTestJson.NotificationNode(41, created: "yesterday"),
            DiscourseTestJson.NotificationNode(42, created: null),
            badType,
            DiscourseTestJson.NotificationNode(0),
            DiscourseTestJson.NotificationNode(-5),
            DiscourseTestJson.NotificationNode(44, originalUserName: null),
            JsonValue.Create("not an object"),
            DiscourseTestJson.NotificationNode(45, created: "2026-12-01T10:00:00+02:00"));

        page.Items.Select(item => item.Id).ShouldBe(["45"]);
        page.Items.Single().CreatedUtc.ShouldBe(new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc));
        page.Items.Single().CreatedUtc.Kind.ShouldBe(DateTimeKind.Utc);
        page.Dropped.ShouldBe(7);
        page.SeenIds.ShouldBe(["41", "42", "43", "44", "45"]);
    }

    [Test]
    public void Titles_and_names_are_cleaned_and_capped()
    {
        var page = Page(DiscourseTestJson.NotificationNode(
            51, originalUserName: "  bo​b\n" + new string('n', 100), topicTitle: "Ti\u0007tle " + new string('t', 300)));

        var item = page.Items.Single();
        item.OriginalUserName.Length.ShouldBeLessThanOrEqualTo(80);
        item.OriginalUserName.ShouldStartWith("bob");
        item.TopicTitle.Length.ShouldBeLessThanOrEqualTo(200);
        item.TopicTitle.ShouldStartWith("Title ");
        item.ToString().ShouldNotContain("bob");
        item.ToString().ShouldNotContain("51");
    }

    [Test]
    public void A_missing_title_is_kept_as_empty()
    {
        Page(DiscourseTestJson.NotificationNode(61, topicTitle: null)).Items.Single().TopicTitle.ShouldBeEmpty();
    }

    [Test]
    public void A_page_is_full_only_with_sixty_notifications_before_filtering()
    {
        var nodes = Enumerable.Range(1, 60).Select(n => (JsonNode)DiscourseTestJson.NotificationNode(n, type: n % 2 == 0 ? 1 : 5)).ToArray();

        var page = Page(nodes);

        page.Full.ShouldBeTrue();
        page.Items.Count.ShouldBe(30);
        Page(nodes[..59]).Full.ShouldBeFalse();
    }

    private static DiscourseNotificationPage Page(params JsonNode[] nodes)
    {
        using var document = JsonDocument.Parse(DiscourseTestJson.List(nodes));
        return DiscourseNotificationMapper.MapPage(document.RootElement)!;
    }
}
