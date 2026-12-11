// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The held list the connect guard asks: an approved network allows exactly its range, a port narrows an entry to that port, an
/// address of the server itself (loopback or one of its own interfaces) needs an entry with the port, and an address that can
/// never be approved stays refused even inside an approved network.
/// </summary>
[TestFixture]
public class ApprovedPrivateDestinationsTests
{
    private const int ImapsPort = 993;
    private const int OllamaPort = 11434;
    private const int PostgresPort = 5432;
    private const string OwnLanAddress = "192.168.1.5";

    [Test]
    public void Nothing_is_approved_while_the_list_is_empty()
    {
        var approvals = Approvals();

        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Loopback, OllamaPort).ShouldBeFalse();
    }

    [TestCase("192.168.1.0", true)]
    [TestCase("192.168.1.20", true)]
    [TestCase("192.168.1.255", true)]
    [TestCase("192.168.0.255", false)]
    [TestCase("192.168.2.0", false)]
    [TestCase("10.0.0.5", false)]
    [TestCase("::ffff:192.168.1.20", true)]
    [TestCase("::ffff:192.168.2.20", false)]
    public void An_approved_network_allows_exactly_its_range(string address, bool expected)
    {
        var approvals = Approvals(Entry("192.168.1.0/24"));

        approvals.IsApproved(IPAddress.Parse(address), ImapsPort).ShouldBe(expected);
    }

    [TestCase("fd12:3456:789a::1", true)]
    [TestCase("fd12:3456:789a:ffff::9", true)]
    [TestCase("fd12:3456:789b::1", false)]
    public void An_approved_ipv6_network_allows_exactly_its_range(string address, bool expected)
    {
        var approvals = Approvals(Entry("fd12:3456:789a::/48"));

        approvals.IsApproved(IPAddress.Parse(address), ImapsPort).ShouldBe(expected);
    }

    [Test]
    public void A_single_approved_address_allows_no_neighbour()
    {
        var approvals = Approvals(Entry("192.168.1.20/32"));

        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeTrue();
        approvals.IsApproved(IPAddress.Parse("192.168.1.21"), ImapsPort).ShouldBeFalse();
    }

    [Test]
    public void An_entry_with_a_port_allows_that_port_only()
    {
        var approvals = Approvals(Entry("192.168.1.20/32", ImapsPort));

        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeTrue();
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), PostgresPort).ShouldBeFalse();
    }

    [Test]
    public void Loopback_is_allowed_for_the_approved_port_only_and_never_by_an_entry_without_a_port()
    {
        var withPort = Approvals(Entry("127.0.0.1/32", OllamaPort));
        var withoutPort = Approvals(Entry("127.0.0.1/32"));

        withPort.IsApproved(IPAddress.Loopback, OllamaPort).ShouldBeTrue();
        withPort.IsApproved(IPAddress.Loopback, PostgresPort).ShouldBeFalse();
        withPort.IsApproved(IPAddress.Parse("127.0.0.2"), OllamaPort).ShouldBeFalse();
        withPort.IsApproved(IPAddress.IPv6Loopback, OllamaPort).ShouldBeFalse();
        withoutPort.IsApproved(IPAddress.Loopback, OllamaPort).ShouldBeFalse();
    }

    [Test]
    public void An_own_address_of_the_server_is_not_opened_by_a_network_without_a_port()
    {
        var approvals = Approvals(Entry("192.168.1.0/24"));

        approvals.IsApproved(IPAddress.Parse(OwnLanAddress), PostgresPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("192.168.1.6"), PostgresPort).ShouldBeTrue();
    }

    [Test]
    public void An_own_address_of_the_server_is_allowed_by_an_entry_for_that_address_with_the_port()
    {
        var approvals = Approvals(Entry("192.168.1.0/24"), Entry("192.168.1.5/32", OllamaPort));

        approvals.IsApproved(IPAddress.Parse(OwnLanAddress), OllamaPort).ShouldBeTrue();
        approvals.IsApproved(IPAddress.Parse(OwnLanAddress), PostgresPort).ShouldBeFalse();
    }

    [Test]
    public void An_own_address_of_the_server_is_not_opened_by_a_network_with_a_port()
    {
        var approvals = Approvals(Entry("192.168.1.0/24", PostgresPort));

        approvals.IsApproved(IPAddress.Parse(OwnLanAddress), PostgresPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("192.168.1.6"), PostgresPort).ShouldBeTrue();
        approvals.IsApproved(IPAddress.Parse("192.168.1.6"), ImapsPort).ShouldBeFalse();
    }

    [Test]
    public void An_own_ipv6_address_written_with_a_scope_is_still_an_own_address()
    {
        var approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource("fd12:3456:789a::5"));
        approvals.Replace([Entry("fd12:3456:789a::/48")]);

        approvals.IsApproved(IPAddress.Parse("fd12:3456:789a::5%2"), PostgresPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("fd12:3456:789a::6%2"), PostgresPort).ShouldBeTrue();
    }

    [TestCase("100.64.0.0/10", "100.100.100.200")]
    [TestCase("fd00::/8", "fd00:ec2::254")]
    [TestCase("fd00::/8", "fd20:ce::254")]
    [TestCase("fd00::/8", "fd00:c1::a9fe:a9fe")]
    public void A_service_address_inside_an_approved_network_stays_refused(string network, string address)
    {
        var approvals = Approvals(Entry(network));

        approvals.IsApproved(IPAddress.Parse(address), ImapsPort).ShouldBeFalse();
    }

    [TestCase("169.254.169.254/32")]
    [TestCase("169.254.0.0/16")]
    [TestCase("0.0.0.0/0")]
    [TestCase("fe80::/10")]
    public void A_stored_row_that_can_never_be_approved_allows_nothing(string network)
    {
        var approvals = Approvals(Entry(network));

        approvals.IsApproved(IPAddress.Parse("169.254.169.254"), ImapsPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("fe80::a9fe:a9fe"), ImapsPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("8.8.8.8"), ImapsPort).ShouldBeFalse();
    }

    [Test]
    public void Replacing_the_list_takes_effect_at_the_next_question_and_an_unreadable_row_is_left_out()
    {
        var approvals = Approvals(Entry("192.168.1.20/32"));
        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeTrue();

        approvals.Replace([Entry("mail.example.org"), Entry("10.0.0.5/32")]);

        approvals.IsApproved(IPAddress.Parse("192.168.1.20"), ImapsPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("10.0.0.5"), ImapsPort).ShouldBeTrue();
    }

    [Test]
    public void A_public_address_of_an_own_interface_needs_an_entry_for_that_address_with_the_port_and_no_other_public_address_does()
    {
        var own = IPAddress.Parse("203.0.113.40");
        var approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource("203.0.113.40"));

        approvals.IsOwnPublicAddress(own).ShouldBeTrue();
        approvals.IsOwnPublicAddress(IPAddress.Parse("::ffff:203.0.113.40")).ShouldBeTrue();
        approvals.IsOwnPublicAddress(IPAddress.Parse("203.0.113.41")).ShouldBeFalse();
        approvals.IsApproved(own, ImapsPort).ShouldBeFalse();
        approvals.ClassOf(Network("203.0.113.40")).ShouldBe(PrivateDestinationClass.ApprovableWithPort);
        approvals.ClassOf(Network("203.0.113.41")).ShouldBe(PrivateDestinationClass.NotPrivate);
        approvals.ClassOf(Network("203.0.113.0/24")).ShouldBe(PrivateDestinationClass.NotPrivate);

        approvals.Replace([Entry("203.0.113.40"), Entry("203.0.113.40", OllamaPort)]);

        approvals.IsApproved(own, OllamaPort).ShouldBeTrue();
        approvals.IsApproved(own, ImapsPort).ShouldBeFalse();
        approvals.IsApproved(IPAddress.Parse("203.0.113.41"), OllamaPort).ShouldBeFalse();
    }

    [Test]
    public void A_public_address_that_counts_as_own_without_being_on_an_interface_is_an_ordinary_public_address()
    {
        var local = new FixedLocalAddressSource();
        local.OwnButNotOnAnInterface.Add(IPAddress.Parse("8.8.8.8"));
        var approvals = new ApprovedPrivateDestinations(local);

        approvals.IsOwnPublicAddress(IPAddress.Parse("8.8.8.8")).ShouldBeFalse();
        approvals.ClassOf(Network("8.8.8.8")).ShouldBe(PrivateDestinationClass.NotPrivate);

        approvals.Replace([Entry("8.8.8.8", OllamaPort)]);

        approvals.IsApproved(IPAddress.Parse("8.8.8.8"), OllamaPort).ShouldBeFalse();
    }

    [Test]
    public void An_own_private_address_is_not_an_own_public_address()
    {
        var approvals = Approvals();

        approvals.IsOwnPublicAddress(IPAddress.Parse(OwnLanAddress)).ShouldBeFalse();
        approvals.IsOwnPublicAddress(IPAddress.Loopback).ShouldBeFalse();
    }

    [Test]
    public void A_network_whose_first_and_last_address_belong_to_the_server_itself_cannot_be_approved()
    {
        var approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource("172.20.0.0", "172.20.0.5", "172.20.0.63"));

        approvals.ClassOf(Network("172.20.0.0/26")).ShouldBe(PrivateDestinationClass.NeverApprovable);
        approvals.ClassOf(Network("172.20.0.0/24")).ShouldBe(PrivateDestinationClass.Approvable);
        approvals.ClassOf(Network("172.20.0.5")).ShouldBe(PrivateDestinationClass.ApprovableWithPort);
        approvals.ClassOf(Network("172.20.1.0/26")).ShouldBe(PrivateDestinationClass.Approvable);
    }

    [Test]
    public void A_single_own_address_needs_a_port_like_loopback_and_a_network_around_it_does_not()
    {
        var approvals = Approvals();

        approvals.ClassOf(Network(OwnLanAddress)).ShouldBe(PrivateDestinationClass.ApprovableWithPort);
        approvals.ClassOf(Network("192.168.1.6")).ShouldBe(PrivateDestinationClass.Approvable);
        approvals.ClassOf(Network("192.168.1.0/24")).ShouldBe(PrivateDestinationClass.Approvable);
        approvals.ClassOf(Network("127.0.0.1")).ShouldBe(PrivateDestinationClass.ApprovableWithPort);
        approvals.ClassOf(Network("169.254.169.254")).ShouldBe(PrivateDestinationClass.NeverApprovable);
        approvals.ClassOf(Network("8.8.8.8")).ShouldBe(PrivateDestinationClass.NotPrivate);
    }

    private static ApprovedPrivateDestinations Approvals(params ApprovedPrivateDestination[] rows)
    {
        var approvals = new ApprovedPrivateDestinations(new FixedLocalAddressSource(OwnLanAddress));
        approvals.Replace(rows);
        return approvals;
    }

    private static ApprovedPrivateDestination Entry(string network, int? port = null) =>
        new() { Id = Guid.NewGuid(), Network = network, Port = port };

    private static IPNetwork Network(string text)
    {
        PrivateDestinationRule.TryParse(text, out var network).ShouldBeTrue();
        return network;
    }
}
