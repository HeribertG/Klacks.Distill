// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The trust boundary for the Hacker News answers: numbers are re-validated, names checked, text and titles cleaned, and the one rule
/// of what counts as a direct reply by someone else decides every kid.
/// </summary>
[TestFixture]
public class HackerNewsItemMapperTests
{
    private const string Owner = "owner";

    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Created = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    [Test]
    public void A_comment_by_someone_else_under_the_watched_item_is_a_reply()
    {
        var reply = HackerNewsItemMapper.ToReply(
            Item(HackerNewsTestJson.Comment(200, "anna", 100, Created, "Nice.<p>Second")), Parent(), Owner, Now);

        reply.ShouldNotBeNull();
        reply.Id.ShouldBe("200");
        reply.ItemId.ShouldBe("100");
        reply.Kind.ShouldBe(NetworkNotificationKind.Reply);
        reply.SenderName.ShouldBe("anna");
        reply.SenderAddress.ShouldBe("anna");
        reply.Text.ShouldBe("Nice.\n\nSecond");
        reply.CreatedUtc.ShouldBe(Created);
        reply.IsFromBot.ShouldBeFalse();
        reply.ContentLabel.ShouldBeNull();
    }

    [TestCase("own")]
    [TestCase("deleted")]
    [TestCase("dead")]
    [TestCase("story")]
    [TestCase("authorless")]
    public void Own_deleted_dead_non_comment_and_authorless_kids_are_noise(string shape)
    {
        var json = shape switch
        {
            "own" => HackerNewsTestJson.Comment(200, Owner, 100, Created, "mine"),
            "deleted" => "{\"deleted\":true,\"id\":200,\"parent\":100,\"time\":1314273417,\"type\":\"comment\"}",
            "dead" => "{\"by\":\"fitisolutions\",\"dead\":true,\"id\":200,\"parent\":100,\"text\":\"[dead]\",\"time\":1314273417,\"type\":\"comment\"}",
            "story" => HackerNewsTestJson.Item(200, "story", "anna", Created, [], parent: 100, title: "T"),
            _ => HackerNewsTestJson.Comment(200, null, 100, Created, "text"),
        };

        HackerNewsItemMapper.ToReply(Item(json), Parent(), Owner, Now).ShouldBeNull();
    }

    [Test]
    public void A_kid_whose_parent_is_another_item_is_noise() =>
        HackerNewsItemMapper.ToReply(Item(HackerNewsTestJson.Comment(200, "anna", 101, Created, "x")), Parent(), Owner, Now).ShouldBeNull();

    [Test]
    public void The_owner_comparison_is_case_sensitive() =>
        HackerNewsItemMapper.ToReply(Item(HackerNewsTestJson.Comment(200, "Owner", 100, Created, "x")), Parent(), Owner, Now)
            .ShouldNotBeNull();

    [Test]
    public void A_reply_dated_in_the_future_is_taken_with_now() =>
        HackerNewsItemMapper.ToReply(Item(HackerNewsTestJson.Comment(200, "anna", 100, Now.AddDays(1), "x")), Parent(), Owner, Now)!
            .CreatedUtc.ShouldBe(Now);

    [Test]
    public void Bad_numbers_in_kids_and_submitted_are_dropped()
    {
        var item = Item("{\"id\":100,\"type\":\"story\",\"kids\":[1,0,-5,\"7\",2.5,12345678901234567890,3,null]}");
        var user = HackerNewsItemMapper.MapUser(Json("{\"id\":\"owner\",\"submitted\":[9,0,\"8\",-1,4]}"));

        item.Kids.ShouldBe(["1", "3"]);
        user.ShouldNotBeNull();
        user.Submitted.ShouldBe(["9", "4"]);
    }

    [Test]
    public void More_than_2000_kids_are_cut()
    {
        var kids = string.Join(",", Enumerable.Range(1, 2500));

        Item("{\"id\":100,\"type\":\"story\",\"kids\":[" + kids + "]}").Kids.Count.ShouldBe(2000);
    }

    [TestCase("")]
    [TestCase(",\"time\":-1")]
    [TestCase(",\"time\":99999999999999")]
    [TestCase(",\"time\":\"1314273417\"")]
    public void A_missing_or_absurd_time_gives_no_reply(string time)
    {
        var item = Item("{\"id\":200,\"type\":\"comment\",\"by\":\"anna\",\"parent\":100,\"text\":\"x\"" + time + "}");

        item.CreatedUtc.ShouldBeNull();
        HackerNewsItemMapper.ToReply(item, Parent(), Owner, Now).ShouldBeNull();
    }

    [Test]
    public void Titles_are_decoded_cleaned_and_capped()
    {
        var title = "Ask HN: &quot;Why&quot; &amp; how?\u202E" + new string('x', 300);

        var mapped = Item(HackerNewsTestJson.Story(100, Owner, Created, title)).Title!;

        mapped.ShouldStartWith("Ask HN: \"Why\" & how?");
        mapped.ShouldNotContain("\u202E");
        mapped.Length.ShouldBeLessThanOrEqualTo(200);
    }

    [TestCase("ann\u202Ea")]
    [TestCase("anna\n")]
    [TestCase("anna bob")]
    [TestCase("")]
    public void Names_with_control_or_bidi_characters_are_cleaned(string by)
    {
        var item = Item(HackerNewsTestJson.Comment(200, by, 100, Created, "x"));

        item.By.ShouldBeNull();
        HackerNewsItemMapper.ToReply(item, Parent(), Owner, Now).ShouldBeNull();
    }

    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("\"x\"")]
    [TestCase("{\"type\":\"story\"}")]
    [TestCase("{\"id\":0,\"type\":\"story\"}")]
    [TestCase("{\"id\":\"100\",\"type\":\"story\"}")]
    public void An_answer_without_a_valid_id_maps_to_nothing(string json) => HackerNewsItemMapper.MapItem(Json(json)).ShouldBeNull();

    [Test]
    public void The_string_form_of_an_item_shows_only_its_id_and_type()
    {
        var item = Item(HackerNewsTestJson.Comment(200, "anna", 100, Created, "secret-text"));

        item.ToString().ShouldNotContain("anna");
        item.ToString().ShouldNotContain("secret-text");
        HackerNewsItemMapper.MapUser(Json(HackerNewsTestJson.User("owner", 1)))!.ToString().ShouldNotContain("owner");
    }

    private static HackerNewsItem Parent() => Item(HackerNewsTestJson.Story(100, Owner, Created, "Title", 200));

    private static HackerNewsItem Item(string json) => HackerNewsItemMapper.MapItem(Json(json)).ShouldNotBeNull();

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();
}
