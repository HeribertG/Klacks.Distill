// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The link address of the messages: in the internet mode always the public origin; in the local mode the first loopback address
/// Distill listens on, or none. Nothing stored and nothing sent ever changes it.
/// </summary>
[TestFixture]
public class EffectiveLinkBaseUrlTests
{
    private const string Listening = "http://127.0.0.1:5080";

    [Test]
    public void The_internet_mode_links_to_the_public_origin_and_ignores_the_listening_address()
    {
        var internet = new DeploymentOptions { Mode = DeploymentMode.Internet, PublicOrigin = "https://Distill.Example.ch", ListeningUrls = Listening };

        EffectiveLinkBaseUrl.Of(internet).ShouldBe("https://distill.example.ch");
    }

    [TestCase(Listening, Listening)]
    [TestCase("http://localhost:5080;http://[::1]:5080", "http://localhost:5080")]
    [TestCase("http://0.0.0.0:5080;http://127.0.0.1:5081", "http://127.0.0.1:5081")]
    [TestCase("http://unix:/run/distill/api.sock;http://127.0.0.1:5080", Listening)]
    [TestCase("http://0.0.0.0:5080", null)]
    [TestCase("http://192.168.1.20:5080", null)]
    [TestCase("http://unix:/run/distill/api.sock", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void The_local_mode_links_to_the_first_address_on_this_computer_or_to_none(string? urls, string? expected)
    {
        EffectiveLinkBaseUrl.Of(new DeploymentOptions { ListeningUrls = urls }).ShouldBe(expected);
    }
}