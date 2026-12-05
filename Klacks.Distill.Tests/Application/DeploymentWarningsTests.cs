// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The start warnings: the internet mode always warns that it is not ready for the public; the local mode warns only for a wildcard
/// in <c>AllowedHosts</c> or a binding beyond this computer, and is quiet with the shipped settings.
/// </summary>
[TestFixture]
public class DeploymentWarningsTests
{
    private const string ShippedHosts = "localhost;127.0.0.1";
    private const string ShippedUrls = "http://127.0.0.1:5080";

    [Test]
    public void The_shipped_local_settings_give_no_warning()
    {
        DeploymentWarnings.Find(new DeploymentOptions(), ShippedHosts, ShippedUrls, null, null).ShouldBeEmpty();
        DeploymentWarnings.Find(new DeploymentOptions(), ShippedHosts, "http://localhost:5080;http://[::1]:5080", null, null).ShouldBeEmpty();
        DeploymentWarnings.Find(new DeploymentOptions(), null, null, null, null).ShouldBeEmpty();
    }

    [Test]
    public void The_internet_mode_always_warns_that_it_is_not_ready_for_the_public()
    {
        var internet = new DeploymentOptions { Mode = DeploymentMode.Internet };

        DeploymentWarnings.Find(internet, ShippedHosts, ShippedUrls, null, null).ShouldBe([DeploymentWarnings.InternetModeNotPublicWarning]);
    }

    [TestCase("*")]
    [TestCase("localhost;*")]
    [TestCase("*.example.org")]
    public void A_wildcard_host_warns_in_the_local_mode(string hosts)
    {
        DeploymentWarnings.Find(new DeploymentOptions(), hosts, ShippedUrls, null, null).ShouldBe([DeploymentWarnings.AllowedHostsWildcardWarning]);
    }

    [TestCase("http://0.0.0.0:5080")]
    [TestCase("http://*:5080")]
    [TestCase("http://+:5080")]
    [TestCase("http://192.168.1.20:5080")]
    [TestCase("http://127.0.0.1:5080;http://10.0.0.5:5080")]
    public void A_binding_beyond_this_computer_warns_in_the_local_mode(string urls)
    {
        DeploymentWarnings.Find(new DeploymentOptions(), ShippedHosts, urls, null, null).ShouldBe([DeploymentWarnings.NonLoopbackBindingWarning]);
    }

    [TestCase("http://unix:/run/distill/api.sock")]
    [TestCase("http://127.0.0.1:5080;http://unix:/run/distill/api.sock")]
    public void A_unix_socket_does_not_warn_in_the_local_mode_because_only_this_computer_can_open_it(string urls)
    {
        DeploymentWarnings.Find(new DeploymentOptions(), ShippedHosts, urls, null, null).ShouldBeEmpty();
    }

    [Test]
    public void The_port_settings_warn_because_they_listen_on_every_interface()
    {
        DeploymentWarnings.Find(new DeploymentOptions(), ShippedHosts, null, "8080", null).ShouldBe([DeploymentWarnings.NonLoopbackBindingWarning]);
        DeploymentWarnings.Find(new DeploymentOptions(), ShippedHosts, null, null, "8443").ShouldBe([DeploymentWarnings.NonLoopbackBindingWarning]);
    }
}
