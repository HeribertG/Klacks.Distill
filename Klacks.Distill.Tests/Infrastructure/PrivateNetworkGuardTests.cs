// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using Klacks.Distill.Api.Infrastructure.Security;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class PrivateNetworkGuardTests
{
    [TestCase("127.0.0.1")]
    [TestCase("10.1.2.3")]
    [TestCase("172.16.0.1")]
    [TestCase("172.31.255.255")]
    [TestCase("192.168.1.20")]
    [TestCase("169.254.169.254")]
    [TestCase("100.64.0.1")]
    [TestCase("0.0.0.0")]
    [TestCase("224.0.0.1")]
    [TestCase("255.255.255.255")]
    [TestCase("::1")]
    [TestCase("fe80::1")]
    [TestCase("fd00::1")]
    [TestCase("::ffff:192.168.1.1")]
    [TestCase("64:ff9b::a00:1")]
    [TestCase("2002:a00:1::")]
    public void A_private_loopback_link_local_or_reserved_address_is_blocked(string address)
    {
        PrivateNetworkHostClassifier.IsBlockedForOutboundRequest(IPAddress.Parse(address)).ShouldBeTrue();
    }

    [TestCase("8.8.8.8")]
    [TestCase("172.32.0.1")]
    [TestCase("104.18.2.161")]
    [TestCase("2606:4700::6810:84e5")]
    public void A_public_address_is_not_blocked(string address)
    {
        PrivateNetworkHostClassifier.IsBlockedForOutboundRequest(IPAddress.Parse(address)).ShouldBeFalse();
    }

    [Test]
    public async Task A_host_name_that_resolves_to_a_private_address_among_others_is_refused_before_a_socket_is_opened()
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync("api.example.org", Arg.Any<CancellationToken>())
            .Returns([IPAddress.Parse("8.8.8.8"), IPAddress.Parse("10.0.0.5")]);
        var callback = new PrivateNetworkBlockingConnectCallback(resolver);

        await Should.ThrowAsync<PrivateNetworkAccessBlockedException>(
            async () => await callback.ConnectAsync("api.example.org", 443, CancellationToken.None));
    }

    [Test]
    public async Task A_host_name_that_resolves_to_nothing_is_not_found()
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync("gone.example.org", Arg.Any<CancellationToken>()).Returns(Array.Empty<IPAddress>());
        var callback = new PrivateNetworkBlockingConnectCallback(resolver);

        var refused = await Should.ThrowAsync<SocketException>(
            async () => await callback.ConnectAsync("gone.example.org", 443, CancellationToken.None));
        refused.SocketErrorCode.ShouldBe(SocketError.HostNotFound);
    }
}
