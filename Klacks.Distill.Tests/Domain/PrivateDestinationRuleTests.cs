// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Security;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// What can be approved as a private destination of the internet mode: private ranges and a single loopback address (with a
/// port), never link-local and cloud service addresses, never the unspecified, multicast, broadcast or reserved ranges, and a
/// public address needs no approval. The rule and the connect guard must agree on what is private at all.
/// </summary>
[TestFixture]
public class PrivateDestinationRuleTests
{
    [TestCase("10.0.0.5")]
    [TestCase("172.16.4.1")]
    [TestCase("172.31.255.254")]
    [TestCase("192.168.1.20")]
    [TestCase("100.64.0.1")]
    [TestCase("100.127.255.254")]
    [TestCase("fd00::1")]
    [TestCase("fc00::1")]
    [TestCase("::ffff:192.168.1.20")]
    public void An_address_in_a_private_range_is_approvable(string address) =>
        PrivateDestinationRule.Classify(IPAddress.Parse(address)).ShouldBe(PrivateDestinationClass.Approvable);

    [TestCase("127.0.0.1")]
    [TestCase("127.8.9.10")]
    [TestCase("::1")]
    [TestCase("::ffff:127.0.0.1")]
    public void A_loopback_address_is_approvable_with_a_port_only(string address) =>
        PrivateDestinationRule.Classify(IPAddress.Parse(address)).ShouldBe(PrivateDestinationClass.ApprovableWithPort);

    [TestCase("169.254.169.254")]
    [TestCase("169.254.170.2")]
    [TestCase("169.254.0.23")]
    [TestCase("::ffff:169.254.169.254")]
    [TestCase("fe80::a9fe:a9fe")]
    [TestCase("fe80::1")]
    [TestCase("fd00:ec2::254")]
    [TestCase("fd00:ec2::23")]
    [TestCase("fd20:ce::254")]
    [TestCase("fd00:c1::a9fe:a9fe")]
    [TestCase("100.100.100.200")]
    [TestCase("0.0.0.0")]
    [TestCase("0.1.2.3")]
    [TestCase("::")]
    [TestCase("224.0.0.1")]
    [TestCase("239.255.255.250")]
    [TestCase("255.255.255.255")]
    [TestCase("240.0.0.1")]
    [TestCase("ff02::1")]
    [TestCase("fec0::1")]
    [TestCase("192.0.0.8")]
    [TestCase("198.18.0.1")]
    [TestCase("64:ff9b::a00:5")]
    [TestCase("2002:a00:5::1")]
    [TestCase("::10.0.0.5")]
    public void A_link_local_service_unspecified_multicast_broadcast_or_reserved_address_is_never_approvable(string address) =>
        PrivateDestinationRule.Classify(IPAddress.Parse(address)).ShouldBe(PrivateDestinationClass.NeverApprovable);

    [TestCase("8.8.8.8")]
    [TestCase("203.0.113.9")]
    [TestCase("100.63.255.255")]
    [TestCase("100.128.0.1")]
    [TestCase("172.32.0.1")]
    [TestCase("192.169.0.1")]
    [TestCase("2a01:4f8::1")]
    public void A_public_address_needs_no_approval(string address) =>
        PrivateDestinationRule.Classify(IPAddress.Parse(address)).ShouldBe(PrivateDestinationClass.NotPrivate);

    [TestCase("192.168.1.0/24", PrivateDestinationClass.Approvable)]
    [TestCase("10.0.0.0/8", PrivateDestinationClass.Approvable)]
    [TestCase("100.64.0.0/10", PrivateDestinationClass.Approvable)]
    [TestCase("fd00::/8", PrivateDestinationClass.Approvable)]
    [TestCase("fd12:3456::/32", PrivateDestinationClass.Approvable)]
    [TestCase("127.0.0.1/32", PrivateDestinationClass.ApprovableWithPort)]
    [TestCase("::1/128", PrivateDestinationClass.ApprovableWithPort)]
    [TestCase("127.0.0.0/8", PrivateDestinationClass.NeverApprovable)]
    [TestCase("127.0.0.0/31", PrivateDestinationClass.NeverApprovable)]
    [TestCase("169.254.0.0/16", PrivateDestinationClass.NeverApprovable)]
    [TestCase("169.254.169.254/32", PrivateDestinationClass.NeverApprovable)]
    [TestCase("fe80::/10", PrivateDestinationClass.NeverApprovable)]
    [TestCase("fd00:ec2::/32", PrivateDestinationClass.NeverApprovable)]
    [TestCase("fd00:ec2::/64", PrivateDestinationClass.NeverApprovable)]
    [TestCase("100.100.100.200/32", PrivateDestinationClass.NeverApprovable)]
    [TestCase("0.0.0.0/0", PrivateDestinationClass.NeverApprovable)]
    [TestCase("::/0", PrivateDestinationClass.NeverApprovable)]
    [TestCase("10.0.0.0/7", PrivateDestinationClass.NeverApprovable)]
    [TestCase("192.0.0.0/8", PrivateDestinationClass.NeverApprovable)]
    [TestCase("224.0.0.0/4", PrivateDestinationClass.NeverApprovable)]
    [TestCase("8.8.8.0/24", PrivateDestinationClass.NotPrivate)]
    [TestCase("2a01:4f8::/32", PrivateDestinationClass.NotPrivate)]
    public void A_network_is_approvable_only_when_it_lies_wholly_in_one_private_range(string text, PrivateDestinationClass expected)
    {
        PrivateDestinationRule.TryParse(text, out var network).ShouldBeTrue();

        PrivateDestinationRule.Classify(network).ShouldBe(expected);
    }

    [TestCase("192.168.1.20", "192.168.1.20/32", "192.168.1.20")]
    [TestCase(" 192.168.1.20 ", "192.168.1.20/32", "192.168.1.20")]
    [TestCase("192.168.1.0/24", "192.168.1.0/24", "192.168.1.0/24")]
    [TestCase("192.168.1.77/24", "192.168.1.0/24", "192.168.1.0/24")]
    [TestCase("10.1.2.3/8", "10.0.0.0/8", "10.0.0.0/8")]
    [TestCase("172.16.5.9/12", "172.16.0.0/12", "172.16.0.0/12")]
    [TestCase("192.168.1.20/32", "192.168.1.20/32", "192.168.1.20")]
    [TestCase("FD00:0:0:0:0:0:0:1", "fd00::1/128", "fd00::1")]
    [TestCase("fd12:3456:789a::1/48", "fd12:3456:789a::/48", "fd12:3456:789a::/48")]
    [TestCase("::1", "::1/128", "::1")]
    [TestCase("::ffff:192.168.1.20", "192.168.1.20/32", "192.168.1.20")]
    [TestCase("::ffff:192.168.1.20/120", "192.168.1.0/24", "192.168.1.0/24")]
    public void An_address_or_network_is_read_into_its_canonical_form(string text, string canonical, string shown)
    {
        PrivateDestinationRule.TryParse(text, out var network).ShouldBeTrue();

        network.ToString().ShouldBe(canonical);
        PrivateDestinationRule.Display(network).ShouldBe(shown);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("mail.example.org")]
    [TestCase("localhost")]
    [TestCase("192.168.1")]
    [TestCase("192.168.1.256")]
    [TestCase("010.0.0.5")]
    [TestCase("0x0a.0.0.5")]
    [TestCase("167772165")]
    [TestCase("192.168.1.0/33")]
    [TestCase("192.168.1.0/-1")]
    [TestCase("192.168.1.0/")]
    [TestCase("192.168.1.0/2 4")]
    [TestCase("192.168.1.0/24/1")]
    [TestCase("fd00::1/129")]
    [TestCase("fe80::1%eth0")]
    [TestCase("[fd00::5]:993")]
    [TestCase("[fd00::5]")]
    [TestCase("[fd00::5]/64")]
    [TestCase("::ffff:192.168.1.20/64")]
    [TestCase("192.168.1.20:993")]
    public void A_text_that_is_no_address_or_network_is_not_read(string? text) =>
        PrivateDestinationRule.TryParse(text, out _).ShouldBeFalse();

    [Test]
    public void A_text_longer_than_the_limit_is_not_read() =>
        PrivateDestinationRule.TryParse(new string('1', 300), out _).ShouldBeFalse();

    [TestCase("10.0.0.5")]
    [TestCase("172.16.4.1")]
    [TestCase("192.168.1.20")]
    [TestCase("100.64.0.1")]
    [TestCase("fd00::1")]
    [TestCase("127.0.0.1")]
    [TestCase("::1")]
    [TestCase("169.254.169.254")]
    [TestCase("fe80::1")]
    [TestCase("fd00:ec2::254")]
    [TestCase("100.100.100.200")]
    [TestCase("0.0.0.0")]
    [TestCase("::")]
    [TestCase("224.0.0.1")]
    [TestCase("255.255.255.255")]
    [TestCase("ff02::1")]
    [TestCase("fec0::1")]
    [TestCase("192.0.0.8")]
    [TestCase("198.18.0.1")]
    [TestCase("64:ff9b::a00:5")]
    [TestCase("2002:a00:5::1")]
    [TestCase("::ffff:10.0.0.5")]
    [TestCase("8.8.8.8")]
    [TestCase("203.0.113.9")]
    [TestCase("100.128.0.1")]
    [TestCase("172.32.0.1")]
    [TestCase("2a01:4f8::1")]
    public void The_rule_and_the_connect_guard_agree_on_what_is_private(string text)
    {
        var address = IPAddress.Parse(text);

        var blocked = PrivateNetworkHostClassifier.IsBlockedForOutboundRequest(address);

        (PrivateDestinationRule.Classify(address) != PrivateDestinationClass.NotPrivate).ShouldBe(blocked);
    }

    [TestCase("172.20.0.0/26", "172.20.0.63")]
    [TestCase("10.0.0.0/8", "10.255.255.255")]
    [TestCase("192.168.1.20/32", "192.168.1.20")]
    [TestCase("192.168.1.128/25", "192.168.1.255")]
    [TestCase("fd12:3456:789a::/48", "fd12:3456:789a:ffff:ffff:ffff:ffff:ffff")]
    [TestCase("fd12:3456:789a::5/128", "fd12:3456:789a::5")]
    public void The_last_address_of_a_network_has_every_bit_behind_the_prefix_set(string text, string expected)
    {
        PrivateDestinationRule.TryParse(text, out var network).ShouldBeTrue();

        PrivateDestinationRule.LastAddress(network).ShouldBe(IPAddress.Parse(expected));
    }

    [TestCase("fd12:3456:789a::5%2", "fd12:3456:789a::5")]
    [TestCase("::ffff:10.0.0.5", "10.0.0.5")]
    [TestCase("10.0.0.5", "10.0.0.5")]
    public void An_address_is_compared_without_its_scope_and_as_ipv4_when_it_is_mapped(string text, string expected) =>
        PrivateDestinationRule.Normalise(IPAddress.Parse(text)).ShouldBe(IPAddress.Parse(expected));

    [TestCase("64:ff9b::808:808")]
    [TestCase("2002:808:808::1")]
    public void An_ipv6_form_that_carries_a_public_ipv4_address_is_not_blocked_and_still_cannot_be_approved(string text)
    {
        var address = IPAddress.Parse(text);

        PrivateNetworkHostClassifier.IsBlockedForOutboundRequest(address).ShouldBeFalse();
        PrivateDestinationRule.Classify(address).ShouldBe(PrivateDestinationClass.NeverApprovable);
    }
}
