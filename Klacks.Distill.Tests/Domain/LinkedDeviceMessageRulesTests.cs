// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class LinkedDeviceMessageRulesTests
{
    [Test]
    public void A_direct_message_of_the_fixture_shape_is_valid()
    {
        LinkedDeviceMessageRules.Check(HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1)).ShouldBeNull();
        LinkedDeviceMessageRules.Check(HelperNetwork.WhatsApp, LinkedDeviceTestData.Mention(2)).ShouldBeNull();
        LinkedDeviceMessageRules.Check(HelperNetwork.Signal, LinkedDeviceTestData.SignalDirect(3)).ShouldBeNull();
    }

    [Test]
    public void Each_rule_has_its_own_fault_code()
    {
        var direct = LinkedDeviceTestData.Direct(1);
        var mention = LinkedDeviceTestData.Mention(2);
        var cases = new (LinkedDeviceMessage Message, string Code)[]
        {
            (direct with { FromMe = true }, HelperFaultCodes.FromMe),
            (direct with { Context = ChatContext.GroupMessage }, HelperFaultCodes.BadContext),
            (direct with { Context = ChatContext.ThreadReply }, HelperFaultCodes.BadContext),
            (direct with { Context = ChatContext.Mention }, HelperFaultCodes.BadContext),
            (mention with { Context = ChatContext.DirectMessage }, HelperFaultCodes.BadContext),
            (direct with { SenderKey = "4915112345678" }, HelperFaultCodes.BadKey),
            (direct with { ChatKey = "short" }, HelperFaultCodes.BadKey),
            (direct with { ExternalId = "4OIKWRQT5VUM4TUP62OFGBEEZO:3EB0" }, HelperFaultCodes.BadExternalId),
            (direct with { ExternalId = "O7TBTSPXUPELZV7TGQG6QVAQKE:3E-B0" }, HelperFaultCodes.BadExternalId),
            (direct with { PreviewText = new string('x', LinkedDeviceMessageRules.PreviewMaxCodePoints + 1) }, HelperFaultCodes.PreviewTooLong),
            (direct with { SenderName = new string('x', FieldLimits.NameLength + 1) }, HelperFaultCodes.NameTooLong),
            (direct with { ChatLabel = new string('x', FieldLimits.NameLength + 1) }, HelperFaultCodes.NameTooLong),
        };

        foreach (var (message, code) in cases)
        {
            LinkedDeviceMessageRules.Check(HelperNetwork.WhatsApp, message).ShouldBe(code);
        }
    }

    [Test]
    public void The_preview_limit_counts_code_points_not_utf16_units()
    {
        var emoji = string.Concat(Enumerable.Repeat("😀", LinkedDeviceMessageRules.PreviewMaxCodePoints));

        LinkedDeviceMessageRules.Check(HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1) with { PreviewText = emoji }).ShouldBeNull();
    }

    [TestCase(true, false, false, NoteNotice.DisappearingOrViewOnce)]
    [TestCase(false, true, false, NoteNotice.DisappearingOrViewOnce)]
    [TestCase(false, false, true, NoteNotice.PreviewRestrictedBySender)]
    [TestCase(false, false, false, NoteNotice.None)]
    public void A_flagged_message_loses_text_and_label_and_gets_its_notice(bool disappearing, bool viewOnce, bool restricted, NoteNotice notice)
    {
        var message = LinkedDeviceTestData.Direct(1) with
        {
            Disappearing = disappearing, ViewOnce = viewOnce, Restricted = restricted, ContentLabel = "preview.photo",
        };

        var cleaned = LinkedDeviceMessageRules.WithoutForbiddenPreview(message, out var stripped);

        LinkedDeviceMessageRules.NoticeOf(message).ShouldBe(notice);
        if (notice == NoteNotice.None)
        {
            cleaned.ShouldBe(message);
            stripped.ShouldBeFalse();
        }
        else
        {
            cleaned.PreviewText.ShouldBeNull();
            cleaned.ContentLabel.ShouldBeNull();
            stripped.ShouldBeTrue();
        }
    }

    [Test]
    public void A_sent_time_more_than_a_day_in_the_future_is_clamped_to_the_server_time()
    {
        var server = new DateTime(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

        LinkedDeviceMessageRules.ReceivedUtcOf(server.AddHours(2), server).ShouldBe(server.AddHours(2));
        LinkedDeviceMessageRules.ReceivedUtcOf(server.AddDays(2), server).ShouldBe(server);
    }

    [Test]
    public void The_string_form_never_shows_text_names_or_keys()
    {
        var text = LinkedDeviceTestData.Direct(1).ToString();

        text.ShouldNotContain(LinkedDeviceTestData.PreviewMarker);
        text.ShouldNotContain(LinkedDeviceTestData.AnnaName);
        text.ShouldNotContain(LinkedDeviceTestData.AnnaKey);
    }
}
