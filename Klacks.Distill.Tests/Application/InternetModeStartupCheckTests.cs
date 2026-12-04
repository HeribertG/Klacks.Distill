// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The configuration part of the start check of the internet mode: every single condition fails on its own, everything in order lets
/// the installation start, and the local mode is never checked. Also the rule for the public origin and its normalised form.
/// </summary>
[TestFixture]
public class InternetModeStartupCheckTests
{
    private const string PublicOrigin = "https://distill.klacks-software.ch";
    private const string PublicHost = "distill.klacks-software.ch";
    private const string ProxyNetwork = "172.30.0.0/24";

    [Test]
    public void A_complete_internet_configuration_has_no_problem()
    {
        InternetModeStartupCheck.FindProblems(Internet(), DeploymentDefaults.LocalAllowedHosts).ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(Internet(), null).ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(Internet(), PublicHost).ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(Internet(), "DISTILL.Klacks-Software.ch").ShouldBeEmpty();
    }

    [Test]
    public void The_local_mode_is_never_checked()
    {
        var local = new DeploymentOptions { Mode = DeploymentMode.Local, PublicOrigin = "http://anything", TrustedProxyNetwork = "x" };

        InternetModeStartupCheck.FindProblems(local, "example.org").ShouldBeEmpty();
        InternetModeStartupCheck.FindProblems(new DeploymentOptions(), null).ShouldBeEmpty();
    }

    [Test]
    public void An_undefined_mode_number_stops_the_start()
    {
        var options = new DeploymentOptions { Mode = (DeploymentMode)7 };

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.UnknownModeProblem]);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("http://distill.klacks-software.ch")]
    [TestCase("https://distill.klacks-software.ch/app")]
    [TestCase("https://distill.klacks-software.ch/?x=1")]
    [TestCase("https://distill.klacks-software.ch/#top")]
    [TestCase("https://user:pw@distill.klacks-software.ch")]
    [TestCase("https://5.222.34.170")]
    [TestCase("https://[2a01:4f9::1]")]
    [TestCase("distill.klacks-software.ch")]
    [TestCase("ftp://distill.klacks-software.ch")]
    [TestCase("https://localhost")]
    [TestCase("https://distill")]
    [TestCase("https://distill.localhost")]
    [TestCase("https://distill.klacks-software.ch.")]
    public void A_missing_or_wrong_public_origin_stops_the_start(string? origin)
    {
        var options = Internet();
        options.PublicOrigin = origin;

        InternetModeStartupCheck.FindProblems(options, null).ShouldContain(InternetModeStartupCheck.PublicOriginProblem);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("172.30.0.1")]
    [TestCase("not-a-network")]
    [TestCase("172.30.0.0/33")]
    public void A_missing_or_unreadable_proxy_network_stops_the_start(string? network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkMissingProblem]);
    }

    [TestCase("0.0.0.0/0")]
    [TestCase("10.0.0.0/8")]
    [TestCase("172.16.0.0/12")]
    [TestCase("::/0")]
    [TestCase("fd00::/8")]
    public void A_proxy_network_wider_than_a_docker_network_stops_the_start(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkTooWideProblem]);
    }

    [TestCase("172.17.0.0/16")]
    [TestCase("172.30.0.0/24")]
    [TestCase("10.20.0.0/24")]
    [TestCase("192.168.50.0/24")]
    [TestCase("fd12:3456:789a::/64")]
    public void A_private_docker_sized_proxy_network_is_accepted(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBeEmpty();
    }

    [TestCase("127.0.0.1/32")]
    [TestCase("127.0.0.0/16")]
    [TestCase("8.8.8.0/24")]
    [TestCase("172.32.0.0/16")]
    [TestCase("192.169.0.0/24")]
    [TestCase("2001:db8::/64")]
    [TestCase("::1/128")]
    public void A_proxy_network_outside_the_private_ranges_stops_the_start(string network)
    {
        var options = Internet();
        options.TrustedProxyNetwork = network;

        InternetModeStartupCheck.FindProblems(options, null).ShouldBe([InternetModeStartupCheck.TrustedProxyNetworkNotPrivateProblem]);
    }

    [TestCase("*")]
    [TestCase("evil.example")]
    [TestCase("distill.klacks-software.ch;evil.example")]
    [TestCase("localhost")]
    public void An_allowed_hosts_value_that_differs_from_the_public_host_stops_the_start(string allowedHosts)
    {
        InternetModeStartupCheck.FindProblems(Internet(), allowedHosts).ShouldBe([InternetModeStartupCheck.AllowedHostsProblem]);
    }

    [Test]
    public void Every_problem_is_named_at_once()
    {
        var options = new DeploymentOptions { Mode = DeploymentMode.Internet };

        InternetModeStartupCheck.FindProblems(options, "*").ShouldBe(
        [
            InternetModeStartupCheck.PublicOriginProblem,
            InternetModeStartupCheck.TrustedProxyNetworkMissingProblem,
            InternetModeStartupCheck.AllowedHostsProblem,
        ]);
    }

    [TestCase("https://distill.klacks-software.ch", "https://distill.klacks-software.ch")]
    [TestCase("https://Distill.Klacks-Software.CH/", "https://distill.klacks-software.ch")]
    [TestCase(" https://distill.klacks-software.ch ", "https://distill.klacks-software.ch")]
    [TestCase("https://distill.klacks-software.ch:443", "https://distill.klacks-software.ch")]
    [TestCase("https://distill.klacks-software.ch:8443", "https://distill.klacks-software.ch:8443")]
    public void The_public_origin_is_normalised_as_a_browser_writes_it(string configured, string expected)
    {
        PublicOriginRule.Normalize(configured).ShouldBe(expected);
        PublicOriginRule.HostOf(configured).ShouldBe(PublicHost);
    }

    [Test]
    public void The_setup_code_file_lies_next_to_the_key_ring_folder_unless_configured()
    {
        var keyRing = Path.Combine(Path.GetTempPath(), "distill-data", "keyring");
        var configured = Path.Combine(Path.GetTempPath(), "elsewhere", "code.txt");

        new DeploymentOptions().ResolveSetupCodePath(keyRing)
            .ShouldBe(Path.Combine(Path.GetTempPath(), "distill-data", SetupCodeRules.FileName));
        new DeploymentOptions { SetupCodePath = configured }.ResolveSetupCodePath(keyRing).ShouldBe(configured);
    }

    private static DeploymentOptions Internet() => new()
    {
        Mode = DeploymentMode.Internet,
        PublicOrigin = PublicOrigin,
        TrustedProxyNetwork = ProxyNetwork,
    };
}
