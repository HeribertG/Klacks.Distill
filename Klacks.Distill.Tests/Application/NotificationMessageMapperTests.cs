// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NotificationMessageMapperTests
{
    private const string ExternalId = "100:200";
    private const string Subject = "social.example";
    private const string MarkerText = "SECRET-BODY-MARKER";
    private const string MarkerName = "SECRET-NAME-MARKER";

    private static readonly DateTime Created = new(2026, 12, 1, 7, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime EarlierBoundary = Created.AddHours(-1);
    private static readonly DateTime LaterBoundary = Created.AddHours(1);

    [Test]
    public void Text_mode_carries_the_cleaned_text()
    {
        var message = Map(Notification("Hello  there"), NotificationReadMode.Text);

        message.BodyText.ShouldBe("Hello  there");
        message.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void Preview_mode_carries_only_the_preview_of_at_most_280_characters()
    {
        var message = Map(Notification(new string('x', 1000)), NotificationReadMode.Preview);

        message.BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        message.BodyText.ShouldNotBeEmpty();
        message.ContentLabel.ShouldBeNull();
    }

    [Test]
    public void None_mode_carries_no_text_at_all()
    {
        var message = Map(Notification("Hello"), NotificationReadMode.None);

        message.BodyText.ShouldBeEmpty();
        message.ContentLabel.ShouldBeNull();
    }

    [TestCase(NotificationReadMode.Text)]
    [TestCase(NotificationReadMode.Preview)]
    public void An_empty_text_in_text_or_preview_mode_gets_the_other_label(NotificationReadMode mode)
    {
        var message = Map(Notification(string.Empty), mode);

        message.BodyText.ShouldBeEmpty();
        message.ContentLabel.ShouldBe(NotifyPreviewLabels.Other);
    }

    [Test]
    public void An_empty_text_with_a_label_of_the_notification_keeps_that_label()
    {
        var message = Map(Notification(string.Empty) with { ContentLabel = NotifyPreviewLabels.Photo }, NotificationReadMode.Text);

        message.ContentLabel.ShouldBe(NotifyPreviewLabels.Photo);
    }

    [Test]
    public void An_empty_text_without_a_text_request_gets_no_label()
    {
        Map(Notification(string.Empty), NotificationReadMode.None).ContentLabel.ShouldBeNull();
    }

    [Test]
    public void A_message_from_before_the_boundary_is_marked_backlog_and_one_after_is_not()
    {
        Map(Notification("a"), NotificationReadMode.Text, LaterBoundary).IsChatBacklog.ShouldBeTrue();
        Map(Notification("a"), NotificationReadMode.Text, EarlierBoundary).IsChatBacklog.ShouldBeFalse();
    }

    [Test]
    public void Context_is_null_and_uid_is_zero_and_thread_is_null()
    {
        var message = Map(Notification("a"), NotificationReadMode.Text);

        message.Context.ShouldBeNull();
        message.Uid.ShouldBe(0);
        message.ThreadTs.ShouldBeNull();
        message.IsBulk.ShouldBeFalse();
        message.InternetMessageId.ShouldBeNull();
        message.Authentication.ShouldBeNull();
    }

    [Test]
    public void The_arguments_and_the_notification_fields_reach_the_message()
    {
        var message = Map(Notification("a", isFromBot: true), NotificationReadMode.Text);

        message.ExternalId.ShouldBe(ExternalId);
        message.Subject.ShouldBe(Subject);
        message.Platform.ShouldBe(MessagePlatform.Mastodon);
        message.SenderName.ShouldBe(MarkerName);
        message.SenderAddress.ShouldBe("sender@social.example");
        message.ReceivedUtc.ShouldBe(Created);
        message.IsFromBot.ShouldBeTrue();
    }

    [TestCase(NetworkNotificationKind.Mention, ChatContext.Mention)]
    [TestCase(NetworkNotificationKind.Reply, ChatContext.Reply)]
    [TestCase(NetworkNotificationKind.DirectMessage, ChatContext.DirectMessage)]
    public void The_kind_maps_to_the_chat_context(NetworkNotificationKind kind, ChatContext expected)
    {
        NotificationMessageMapper.ContextOf(kind).ShouldBe(expected);
        Map(Notification("a") with { Kind = kind }, NotificationReadMode.Text).ChatContext.ShouldBe(expected);
    }

    [Test]
    public void The_string_form_of_the_message_shows_no_text()
    {
        var text = Map(Notification(MarkerText), NotificationReadMode.Text).ToString();

        text.ShouldNotContain(MarkerText);
        text.ShouldNotContain(MarkerName);
    }

    [Test]
    public void The_mapper_does_not_change_the_text_it_is_given()
    {
        const string Raw = "  <b>raw</b>\t text ‮ ";

        Map(Notification(Raw), NotificationReadMode.Text).BodyText.ShouldBe(Raw);
    }

    [Test]
    public void The_mapper_is_provider_neutral()
    {
        var path = RepositoryPaths.ApiSourceFiles().Single(file => Path.GetFileName(file) == "NotificationMessageMapper.cs");

        File.ReadAllText(path).ShouldNotContain("Mastodon", Case.Insensitive);
    }

    private static SourceMessage Map(AddressedNotification notification, NotificationReadMode mode, DateTime? boundary = null) =>
        NotificationMessageMapper.ToMessage(
            notification, MessagePlatform.Mastodon, ExternalId, Subject, mode, boundary ?? EarlierBoundary);

    private static AddressedNotification Notification(string text, bool isFromBot = false) =>
        new("100", "200", NetworkNotificationKind.Mention, MarkerName, "sender@social.example", text, Created, isFromBot, null);
}
