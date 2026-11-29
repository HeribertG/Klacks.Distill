// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class LinkedDeviceKindTests
{
    [Test]
    public void The_stored_numbers_are_appended_and_never_renumbered()
    {
        ((int)SourceKind.WhatsApp).ShouldBe(3);
        ((int)SourceKind.Signal).ShouldBe(4);
        ((int)SourceAuthKind.LinkedDevice).ShouldBe(4);
        ((int)MessagePlatform.WhatsApp).ShouldBe(5);
        ((int)MessagePlatform.Signal).ShouldBe(6);
        ((int)SourceConnectionTestKind.HelperMissing).ShouldBe(13);
        ((int)SourceConnectionTestKind.DeviceKeysInUse).ShouldBe(19);
        ((int)NoteNotice.DisappearingOrViewOnce).ShouldBe(3);
    }

    [TestCase(SourceKind.WhatsApp, HelperNetwork.WhatsApp, MessagePlatform.WhatsApp)]
    [TestCase(SourceKind.Signal, HelperNetwork.Signal, MessagePlatform.Signal)]
    public void A_linked_device_account_is_neither_chat_nor_mailbox_and_has_its_network_and_platform(
        SourceKind kind, HelperNetwork network, MessagePlatform platform)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = SourceAuthKind.LinkedDevice };

        SourceAccountKinds.IsValidPair(kind, SourceAuthKind.LinkedDevice).ShouldBeTrue();
        SourceAccountKinds.IsLinkedDevice(account).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeFalse();
        SourceAccountKinds.IsMailbox(account).ShouldBeFalse();
        SourceAccountKinds.NetworkOf(account).ShouldBe(network);
        SourceAccountKinds.PlatformsOf(account).ShouldBe(new HashSet<MessagePlatform> { platform });
        LinkedDeviceNetworks.KindOf(network).ShouldBe(kind);
        LinkedDeviceNetworks.PlatformOf(network).ShouldBe(platform);
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public void A_linked_device_kind_is_in_the_one_list_of_chat_kinds_but_no_chat_pass_reads_it(SourceKind kind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = SourceAuthKind.LinkedDevice };

        SourceAccountKinds.ChatKinds.ShouldContain(kind);
        SourceAccountKinds.IsChatKind(kind).ShouldBeTrue();
        SourceAccountKinds.IsChat(account).ShouldBeFalse();
    }

    [Test]
    public void The_device_name_is_the_one_english_name_of_every_network()
    {
        LinkedDeviceDefaults.DeviceName.ShouldBe(TelegramDefaults.DeviceModel);
        LinkedDeviceDefaults.DeviceName.ShouldBe("Klacks Distill (read-only)");
    }

    [TestCase(SourceKind.WhatsApp, SourceAuthKind.Password)]
    [TestCase(SourceKind.WhatsApp, SourceAuthKind.TelegramSession)]
    [TestCase(SourceKind.Signal, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.LinkedDevice)]
    [TestCase(SourceKind.Imap, SourceAuthKind.LinkedDevice)]
    [TestCase((SourceKind)99, SourceAuthKind.LinkedDevice)]
    public void Every_other_pair_with_a_linked_device_part_is_routed_nowhere(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };

        SourceAccountKinds.IsValidPair(kind, authKind).ShouldBeFalse();
        SourceAccountKinds.IsLinkedDevice(account).ShouldBeFalse();
        SourceAccountKinds.NetworkOf(account).ShouldBeNull();
        SourceAccountKinds.PlatformsOf(account).ShouldBeNull();
    }

    [TestCase("whatsapp", HelperNetwork.WhatsApp)]
    [TestCase("signal", HelperNetwork.Signal)]
    public void The_wire_names_round_trip(string wire, HelperNetwork network)
    {
        LinkedDeviceNetworks.WireName(network).ShouldBe(wire);
        LinkedDeviceNetworks.TryParseWire(wire, out var parsed).ShouldBeTrue();
        parsed.ShouldBe(network);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("WhatsApp")]
    [TestCase("telegram")]
    [TestCase("signal ")]
    public void An_unknown_wire_name_is_refused(string? wire)
    {
        LinkedDeviceNetworks.TryParseWire(wire, out _).ShouldBeFalse();
    }
}
