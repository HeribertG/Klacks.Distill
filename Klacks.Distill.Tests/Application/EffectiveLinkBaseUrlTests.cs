// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The link address of the messages: in the internet mode always the public origin, whatever was stored (a stranger's host stays
/// without effect, also after a reset); in the local mode the owner's own address.
/// </summary>
[TestFixture]
public class EffectiveLinkBaseUrlTests
{
    private const string Stored = "https://stranger.example";

    [Test]
    public void The_internet_mode_links_to_the_public_origin_and_ignores_a_stored_address()
    {
        var internet = new DeploymentOptions { Mode = DeploymentMode.Internet, PublicOrigin = "https://Distill.Example.ch" };

        EffectiveLinkBaseUrl.IsFixed(internet).ShouldBeTrue();
        EffectiveLinkBaseUrl.Of(Stored, internet).ShouldBe("https://distill.example.ch");
        EffectiveLinkBaseUrl.Of(null, internet).ShouldBe("https://distill.example.ch");
    }

    [Test]
    public void The_local_mode_links_to_the_stored_address()
    {
        var local = new DeploymentOptions();

        EffectiveLinkBaseUrl.IsFixed(local).ShouldBeFalse();
        EffectiveLinkBaseUrl.Of(Stored, local).ShouldBe(Stored);
        EffectiveLinkBaseUrl.Of(null, local).ShouldBeNull();
    }
}
