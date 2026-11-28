// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class TelegramMessageIdTests
{
    [TestCase(TelegramPeerKind.User, 123456789L, "u123456789")]
    [TestCase(TelegramPeerKind.BasicGroup, 42L, "g42")]
    [TestCase(TelegramPeerKind.Supergroup, 1234567890123L, "s1234567890123")]
    public void A_peer_key_is_the_kind_letter_and_the_decimal_id(TelegramPeerKind kind, long id, string expected)
    {
        TelegramMessageId.PeerKey(kind, id).ShouldBe(expected);
    }

    [Test]
    public void A_channel_has_no_peer_key_because_channels_are_never_read()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => TelegramMessageId.PeerKey(TelegramPeerKind.Channel, 5));
    }

    [TestCase(TelegramPeerKind.User, 0L)]
    [TestCase(TelegramPeerKind.BasicGroup, -42L)]
    [TestCase(TelegramPeerKind.Supergroup, -1001234567890L)]
    [TestCase(TelegramPeerKind.Supergroup, long.MinValue)]
    public void A_zero_or_negative_id_has_no_peer_key(TelegramPeerKind kind, long id)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => TelegramMessageId.PeerKey(kind, id));
    }

    [Test]
    public void An_external_id_round_trips()
    {
        var externalId = TelegramMessageId.Build("s1234567890", 88);

        externalId.ShouldBe("s1234567890:88");
        TelegramMessageId.TryParse(externalId, out var kind, out var peerId, out var messageId).ShouldBeTrue();
        kind.ShouldBe(TelegramPeerKind.Supergroup);
        peerId.ShouldBe(1234567890L);
        messageId.ShouldBe(88);
    }

    [Test]
    public void The_longest_peer_key_fits_the_chat_id_column()
    {
        TelegramMessageId.PeerKey(TelegramPeerKind.Supergroup, long.MaxValue).Length.ShouldBeLessThanOrEqualTo(32);
    }

    [TestCase("")]
    [TestCase("u123")]
    [TestCase("u123:")]
    [TestCase(":5")]
    [TestCase("x123:5")]
    [TestCase("U123:5")]
    [TestCase("u-1:5")]
    [TestCase("u0:5")]
    [TestCase("u12a:5")]
    [TestCase("u123:0")]
    [TestCase("u123:-4")]
    [TestCase("u123:4:5")]
    [TestCase("u123:4.5")]
    [TestCase("C0CHAN01:1795766400.000100")]
    [TestCase("u99999999999999999999:5")]
    public void A_malformed_external_id_is_refused(string externalId)
    {
        TelegramMessageId.TryParse(externalId, out _, out _, out _).ShouldBeFalse();
    }
}
