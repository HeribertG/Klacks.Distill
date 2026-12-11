// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Infrastructure.Security;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// What counts as the installation itself: the addresses of the own interfaces and, in a container only, the private networks
/// those interfaces are attached to (the neighbouring containers and the host as gateway). Until the interfaces were read, every
/// address counts, so a network entry opens nothing in the meantime.
/// </summary>
[TestFixture]
public class NetworkInterfaceLocalAddressSourceTests
{
    private static readonly (IPAddress Address, int PrefixLength)[] Interfaces =
    [
        (IPAddress.Parse("127.0.0.1"), 8),
        (IPAddress.Parse("172.20.0.5"), 26),
        (IPAddress.Parse("fd12:3456:789a::5%3"), 64),
        (IPAddress.Parse("203.0.113.40"), 24),
    ];

    [TestCase("172.20.0.5", true)]
    [TestCase("fd12:3456:789a::5", true)]
    [TestCase("fd12:3456:789a::5%7", true)]
    [TestCase("::ffff:172.20.0.5", true)]
    [TestCase("203.0.113.40", true)]
    [TestCase("172.20.0.6", false)]
    [TestCase("172.20.0.1", false)]
    [TestCase("fd12:3456:789a::6", false)]
    [TestCase("192.168.1.20", false)]
    public void On_a_plain_machine_only_the_addresses_of_the_own_interfaces_count(string address, bool expected) =>
        NetworkInterfaceLocalAddressSource.IsOwn(Snapshot(inContainer: false), IPAddress.Parse(address)).ShouldBe(expected);

    [TestCase("172.20.0.5", true)]
    [TestCase("172.20.0.6", true)]
    [TestCase("172.20.0.1", true)]
    [TestCase("172.20.0.63", true)]
    [TestCase("172.20.0.64", false)]
    [TestCase("fd12:3456:789a::6", true)]
    [TestCase("fd12:3456:789a:1::6", false)]
    [TestCase("192.168.1.20", false)]
    [TestCase("203.0.113.41", false)]
    [TestCase("127.0.0.2", false)]
    public void In_a_container_the_private_networks_of_the_own_interfaces_count_too(string address, bool expected) =>
        NetworkInterfaceLocalAddressSource.IsOwn(Snapshot(inContainer: true), IPAddress.Parse(address)).ShouldBe(expected);

    [TestCase("192.168.1.20")]
    [TestCase("10.0.0.5")]
    [TestCase("fd00::1")]
    public void Until_the_interfaces_were_read_every_address_counts(string address)
    {
        var unknown = new LocalAddressSnapshot(new HashSet<IPAddress>(), [], false, DateTimeOffset.MinValue);

        NetworkInterfaceLocalAddressSource.IsOwn(unknown, IPAddress.Parse(address)).ShouldBeTrue();
    }

    [TestCase("172.20.0.5", true)]
    [TestCase("203.0.113.40", true)]
    [TestCase("::ffff:203.0.113.40", true)]
    [TestCase("fd12:3456:789a::5%7", true)]
    [TestCase("172.20.0.6", false)]
    [TestCase("203.0.113.41", false)]
    public void Only_an_address_of_an_own_interface_is_on_an_interface_also_in_a_container(string address, bool expected) =>
        NetworkInterfaceLocalAddressSource.IsInterface(Snapshot(inContainer: true), IPAddress.Parse(address)).ShouldBe(expected);

    [TestCase("203.0.113.40")]
    [TestCase("8.8.8.8")]
    [TestCase("10.0.0.5")]
    public void Until_the_interfaces_were_read_no_address_is_on_an_interface(string address)
    {
        var unknown = new LocalAddressSnapshot(new HashSet<IPAddress>(), [], false, DateTimeOffset.MinValue);

        NetworkInterfaceLocalAddressSource.IsInterface(unknown, IPAddress.Parse(address)).ShouldBeFalse();
    }

    [TestCase("true", true)]
    [TestCase("True", true)]
    [TestCase(" true ", true)]
    [TestCase("1", true)]
    [TestCase("false", false)]
    [TestCase("0", false)]
    [TestCase("yes", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void The_container_flag_is_read_as_the_runtime_reads_it_and_anything_else_means_no_container(string? value, bool expected) =>
        NetworkInterfaceLocalAddressSource.InContainer(value).ShouldBe(expected);

    private static LocalAddressSnapshot Snapshot(bool inContainer) =>
        NetworkInterfaceLocalAddressSource.SnapshotOf(Interfaces, inContainer, DateTimeOffset.UnixEpoch);
}
