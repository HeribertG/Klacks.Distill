// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class MastodonNotificationMapperTests
{
    private const string OwnId = "1001";
    private const string Host = "social.example";
    private const string HiddenMarker = "hidden-content-marker-4e5f";
    private const string BidiOverride = "‮";
    private const int LongNameLength = 500;

    [Test]
    public void A_mention_becomes_a_mention()
    {
        var item = Map(MastodonTestJson.Notification("77", statusId: "5001", acct: "bob@remote.example", displayName: "Bob", content: "<p>Hello</p>"));

        item.ShouldNotBeNull();
        item.Id.ShouldBe("77");
        item.ItemId.ShouldBe("5001");
        item.Kind.ShouldBe(NetworkNotificationKind.Mention);
        item.SenderName.ShouldBe("Bob");
        item.SenderAddress.ShouldBe("bob@remote.example");
        item.Text.ShouldBe("Hello");
        item.IsFromBot.ShouldBeFalse();
    }

    [Test]
    public void A_direct_visibility_mention_becomes_a_direct_message()
    {
        Map(MastodonTestJson.Notification("77", visibility: "direct"))!.Kind.ShouldBe(NetworkNotificationKind.DirectMessage);
    }

    [Test]
    public void A_mention_replying_to_the_owner_becomes_a_reply()
    {
        Map(MastodonTestJson.Notification("77", inReplyToAccountId: OwnId))!.Kind.ShouldBe(NetworkNotificationKind.Reply);
    }

    [Test]
    public void A_mention_replying_to_somebody_else_stays_a_mention()
    {
        Map(MastodonTestJson.Notification("77", inReplyToAccountId: "9999"))!.Kind.ShouldBe(NetworkNotificationKind.Mention);
    }

    [Test]
    public void Direct_wins_over_reply()
    {
        Map(MastodonTestJson.Notification("77", visibility: "direct", inReplyToAccountId: OwnId))!.Kind
            .ShouldBe(NetworkNotificationKind.DirectMessage);
    }

    [Test]
    public void A_mention_of_the_owner_by_himself_is_skipped()
    {
        var item = Map(MastodonTestJson.Notification("77", accountId: OwnId), out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeFalse();
    }

    [TestCase("favourite")]
    [TestCase("reblog")]
    [TestCase("follow")]
    [TestCase("follow_request")]
    [TestCase("poll")]
    [TestCase("status")]
    [TestCase("update")]
    [TestCase("quote")]
    [TestCase("quoted_update")]
    [TestCase("moderation_warning")]
    [TestCase("admin.sign_up")]
    [TestCase("admin.report")]
    [TestCase("severed_relationships")]
    [TestCase("added_to_collection")]
    [TestCase("x-unknown")]
    [TestCase("")]
    [TestCase("Mention")]
    public void Every_other_type_is_skipped_without_counting(string type)
    {
        var item = Map(MastodonTestJson.Notification("77", type: type), out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeFalse();
    }

    [Test]
    public void A_mention_without_a_status_is_skipped()
    {
        var item = Map(MastodonTestJson.Notification("77", statusId: null), out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeFalse();
    }

    [TestCase("abc", "5001", "2002")]
    [TestCase("77", "5x01", "2002")]
    [TestCase("77", "5001", "")]
    [TestCase("077", "5001", "2002")]
    [TestCase("77", "5001", "2002-1")]
    public void A_bad_notification_status_or_account_id_drops_the_item_and_counts_it(string id, string statusId, string accountId)
    {
        var item = Map(MastodonTestJson.Notification(id, statusId: statusId, accountId: accountId), out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeTrue();
    }

    [Test]
    public void An_item_that_is_not_an_object_is_dropped()
    {
        var item = MastodonNotificationMapper.Map(MastodonTestJson.Parse("\"text\""), OwnId, Host, out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeTrue();
    }

    [Test]
    public void A_content_warning_replaces_the_text_and_hides_the_content()
    {
        var item = Map(MastodonTestJson.Notification("77", content: $"<p>{HiddenMarker}</p>", spoilerText: "Politics"))!;

        item.Text.ShouldBe("Politics");
        string.Join("|", item.Text, item.SenderName, item.SenderAddress, item.Id, item.ItemId).ShouldNotContain(HiddenMarker);
    }

    [Test]
    public void A_bot_account_sets_the_bot_flag()
    {
        Map(MastodonTestJson.Notification("77", bot: true))!.IsFromBot.ShouldBeTrue();
    }

    [Test]
    public void A_local_acct_gets_the_instance_host_and_a_remote_one_keeps_its_own()
    {
        Map(MastodonTestJson.Notification("77", acct: "bob"))!.SenderAddress.ShouldBe($"bob@{Host}");
        Map(MastodonTestJson.Notification("77", acct: "bob@remote.example"))!.SenderAddress.ShouldBe("bob@remote.example");
    }

    [Test]
    public void A_created_at_without_a_zone_is_read_as_utc()
    {
        var item = Map(MastodonTestJson.Notification("77", created: "2026-12-01T10:30:00"))!;

        item.CreatedUtc.ShouldBe(new DateTime(2026, 12, 1, 10, 30, 0, DateTimeKind.Utc));
        item.CreatedUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Test]
    public void With_an_offset_it_is_converted_to_utc()
    {
        var item = Map(MastodonTestJson.Notification("77", created: "2026-12-01T10:30:00+02:00"))!;

        item.CreatedUtc.ShouldBe(new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc));
        item.CreatedUtc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [TestCase("not a date")]
    [TestCase("")]
    public void An_unparsable_created_at_drops_the_item(string created)
    {
        var item = Map(MastodonTestJson.Notification("77", created: created), out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeTrue();
    }

    [Test]
    public void Names_are_cleaned_and_capped()
    {
        var name = $"{BidiOverride}Bo\u0007b{new string('x', LongNameLength)}";

        var item = Map(MastodonTestJson.Notification("77", displayName: name))!;

        item.SenderName.ShouldNotContain(BidiOverride);
        item.SenderName.ShouldNotContain("\u0007");
        item.SenderName.Length.ShouldBeLessThanOrEqualTo(MastodonDefaults.MaxSenderNameChars);
        item.SenderName.ShouldStartWith("Bob");
    }

    [Test]
    public void An_empty_display_name_falls_back_to_the_acct()
    {
        Map(MastodonTestJson.Notification("77", displayName: "  ", acct: "bob@remote.example"))!.SenderName.ShouldBe("bob@remote.example");
    }

    [Test]
    public void An_item_without_any_acct_is_dropped()
    {
        var item = Map(MastodonTestJson.Notification("77", acct: string.Empty), out var dropped);

        item.ShouldBeNull();
        dropped.ShouldBeTrue();
    }

    [Test]
    public void The_acct_is_capped_at_the_host_length()
    {
        var item = Map(MastodonTestJson.Notification("77", acct: new string('a', LongNameLength) + "@remote.example"))!;

        item.SenderAddress.Length.ShouldBeLessThanOrEqualTo(FieldLimits.HostLength);
    }

    [Test]
    public void The_text_of_a_post_without_content_is_empty()
    {
        Map(MastodonTestJson.Notification("77", content: string.Empty))!.Text.ShouldBeEmpty();
    }

    private static AddressedNotification? Map(string json) => Map(json, out _);

    private static AddressedNotification? Map(string json, out bool dropped) =>
        MastodonNotificationMapper.Map(JsonDocument.Parse(json).RootElement, OwnId, Host, out dropped);
}
