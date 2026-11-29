// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class LinkedDeviceMessageIdTests
{
    private const string Chat = "O7TBTSPXUPELZV7TGQG6QVAQKE";

    [Test]
    public void A_whatsapp_id_is_the_chat_key_a_colon_and_the_message_id()
    {
        var id = LinkedDeviceMessageId.BuildWhatsApp(Chat, "3EB0A1B2C3D4E5F6");

        id.ShouldBe("O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0A1B2C3D4E5F6");
        LinkedDeviceMessageId.IsValid(HelperNetwork.WhatsApp, id).ShouldBeTrue();
        LinkedDeviceMessageId.IsValid(HelperNetwork.Signal, id).ShouldBeFalse();
    }

    [Test]
    public void A_signal_id_is_the_sender_key_a_colon_and_the_sent_milliseconds()
    {
        var id = LinkedDeviceMessageId.BuildSignal(Chat, 1764316800123);

        id.ShouldBe("O7TBTSPXUPELZV7TGQG6QVAQKE:1764316800123");
        LinkedDeviceMessageId.IsValid(HelperNetwork.Signal, id).ShouldBeTrue();
    }

    [Test]
    public void The_longest_id_fits_the_external_id_column()
    {
        LinkedDeviceMessageId.BuildWhatsApp(Chat, new string('A', LinkedDeviceMessageId.MaxWhatsAppMessageIdLength)).Length
            .ShouldBeLessThanOrEqualTo(FieldLimits.ExternalIdLength);
        LinkedDeviceMessageId.KeyLength.ShouldBeLessThanOrEqualTo(FieldLimits.ChatIdLength);
    }

    [TestCase("O7TBTSPXUPELZV7TGQG6QVAQK")]
    [TestCase("O7TBTSPXUPELZV7TGQG6QVAQKEX")]
    [TestCase("o7tbtspxupelzv7tgqg6qvaqke")]
    [TestCase("O7TBTSPXUPELZV7TGQG6QVAQK1")]
    [TestCase("O7TBTSPXUPELZV7TGQG6QVAQK=")]
    [TestCase("")]
    [TestCase(null)]
    public void A_key_is_exactly_26_upper_case_base32_characters(string? key)
    {
        LinkedDeviceMessageId.IsKey(key).ShouldBeFalse();
    }

    [TestCase(HelperNetwork.WhatsApp, "4915112345678@s.whatsapp.net:3EB0")]
    [TestCase(HelperNetwork.WhatsApp, "O7TBTSPXUPELZV7TGQG6QVAQKE:")]
    [TestCase(HelperNetwork.WhatsApp, "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0-A1")]
    [TestCase(HelperNetwork.WhatsApp, "O7TBTSPXUPELZV7TGQG6QVAQKE:3EB0:A1")]
    [TestCase(HelperNetwork.WhatsApp, "O7TBTSPXUPELZV7TGQG6QVAQKE:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase(HelperNetwork.Signal, "O7TBTSPXUPELZV7TGQG6QVAQKE:0123")]
    [TestCase(HelperNetwork.Signal, "O7TBTSPXUPELZV7TGQG6QVAQKE:12a")]
    [TestCase(HelperNetwork.Signal, "O7TBTSPXUPELZV7TGQG6QVAQKE:99999999999999999999")]
    [TestCase(HelperNetwork.Signal, "O7TBTSPXUPELZV7TGQG6QVAQKE:0")]
    [TestCase(HelperNetwork.Signal, null)]
    public void A_malformed_external_id_is_refused(HelperNetwork network, string? externalId)
    {
        LinkedDeviceMessageId.IsValid(network, externalId).ShouldBeFalse();
    }

    [Test]
    public void Building_from_a_malformed_part_throws()
    {
        Should.Throw<ArgumentException>(() => LinkedDeviceMessageId.BuildWhatsApp("short", "A1"));
        Should.Throw<ArgumentException>(() => LinkedDeviceMessageId.BuildWhatsApp(Chat, "A-1"));
        Should.Throw<ArgumentOutOfRangeException>(() => LinkedDeviceMessageId.BuildSignal(Chat, 0));
    }
}
