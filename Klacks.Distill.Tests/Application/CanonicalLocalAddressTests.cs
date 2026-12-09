// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The one address Distill on this computer is opened under: in the local mode the first loopback address it listens on, when that
/// address has a fixed port, is not the name <c>localhost</c> itself and is a host the host filtering accepts; otherwise none (no
/// forwarding). Only the host name <c>localhost</c>, in any case, is forwarded there.
/// </summary>
[TestFixture]
public class CanonicalLocalAddressTests
{
    private const string Listening = "http://127.0.0.1:5080";

    private static readonly string[] ShippedHosts = ["localhost", "127.0.0.1"];

    [TestCase(Listening, Listening)]
    [TestCase("http://unix:/run/distill/api.sock;http://127.0.0.1:5080", Listening)]
    [TestCase("http://0.0.0.0:5080;http://127.0.0.1:5081", "http://127.0.0.1:5081")]
    [TestCase("http://127.0.0.1:0", null)]
    [TestCase("http://localhost:5080", null)]
    [TestCase("http://LocalHost:5080;http://127.0.0.1:5081", null)]
    [TestCase("http://[::1]:5080", null)]
    [TestCase("http://0.0.0.0:5080", null)]
    [TestCase("http://unix:/run/distill/api.sock", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void The_local_mode_forwards_to_the_listening_address_or_nowhere(string? urls, string? expected)
    {
        CanonicalLocalAddress.Of(new DeploymentOptions { ListeningUrls = urls }, ShippedHosts).ShouldBe(expected);
    }

    [Test]
    public void An_ipv6_listening_address_is_used_only_when_the_host_filtering_accepts_it()
    {
        var options = new DeploymentOptions { ListeningUrls = "http://[::1]:5080" };

        CanonicalLocalAddress.Of(options, ["localhost", "127.0.0.1", "[::1]"]).ShouldBe("http://[::1]:5080");
        CanonicalLocalAddress.Of(options, ["*"]).ShouldBe("http://[::1]:5080");
    }

    [Test]
    public void The_internet_mode_forwards_nowhere()
    {
        var internet = new DeploymentOptions
        {
            Mode = DeploymentMode.Internet, PublicOrigin = "https://distill.example.ch", ListeningUrls = Listening,
        };

        CanonicalLocalAddress.Of(internet, ShippedHosts).ShouldBeNull();
    }

    [TestCase("localhost", true)]
    [TestCase("LOCALHOST", true)]
    [TestCase("LocalHost", true)]
    [TestCase("127.0.0.1", false)]
    [TestCase("localhost.evil.example", false)]
    [TestCase("evil.localhost", false)]
    [TestCase("", false)]
    public void Only_the_name_localhost_is_forwarded(string host, bool forwarded)
    {
        CanonicalLocalAddress.IsForwardedHost(host).ShouldBe(forwarded);
    }
}
