// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class AddressedNotificationTests
{
    private const string MarkerText = "SECRET-BODY-MARKER";
    private const string MarkerName = "SECRET-NAME-MARKER";
    private const string MarkerAddress = "marker@secret.example";

    [Test]
    public void Its_string_form_shows_the_kind_but_never_an_id_a_text_or_names()
    {
        var notification = new AddressedNotification(
            "4711", "9000", NetworkNotificationKind.Reply, MarkerName, MarkerAddress, MarkerText,
            new DateTime(2026, 12, 1, 7, 0, 0, DateTimeKind.Utc), false, "label");

        var text = notification.ToString();

        text.ShouldContain("Reply");
        text.ShouldNotContain("4711");
        text.ShouldNotContain(MarkerText);
        text.ShouldNotContain(MarkerName);
        text.ShouldNotContain(MarkerAddress);
        text.ShouldNotContain("9000");
        text.ShouldNotContain("label");
    }

    [Test]
    public void The_kinds_have_fixed_numbers()
    {
        ((int)NetworkNotificationKind.Mention).ShouldBe(0);
        ((int)NetworkNotificationKind.Reply).ShouldBe(1);
        ((int)NetworkNotificationKind.DirectMessage).ShouldBe(2);
        ((int)NotificationReadMode.Text).ShouldBe(0);
        ((int)NotificationReadMode.Preview).ShouldBe(1);
        ((int)NotificationReadMode.None).ShouldBe(2);
    }
}
