// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class LinkedDeviceHelperOptionsTests
{
    [TestCase(15, 15)]
    [TestCase(5, 5)]
    [TestCase(60, 60)]
    [TestCase(4, LinkedDeviceDefaults.WhatsAppDrainMinutes)]
    [TestCase(61, LinkedDeviceDefaults.WhatsAppDrainMinutes)]
    [TestCase(0, LinkedDeviceDefaults.WhatsAppDrainMinutes)]
    public void The_drain_interval_is_5_to_60_minutes_and_anything_else_is_15(int configured, int effective)
    {
        new LinkedDeviceHelperOptions { WhatsAppDrainMinutes = configured }.EffectiveWhatsAppDrainMinutes.ShouldBe(effective);
    }

    [Test]
    public void The_default_data_path_is_the_helpers_folder_next_to_the_key_ring()
    {
        var keyRing = Path.Combine(Path.GetTempPath(), "distill", "keyring");

        LinkedDeviceHelperOptions.ResolveDataPath(null, keyRing).ShouldBe(Path.Combine(Path.GetTempPath(), "distill", "helpers"));
        LinkedDeviceHelperOptions.ResolveDataPath("/srv/helpers", keyRing).ShouldBe("/srv/helpers");
    }
}
