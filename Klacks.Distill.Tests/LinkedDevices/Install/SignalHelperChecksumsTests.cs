// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Shouldly;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

[TestFixture]
public sealed class SignalHelperChecksumsTests
{
    private const string PublishedChecksums =
        "f7f3db3bdbaf0992de0861895bcbbc721f1115c94789f4ccf453d20014771d67  distill-sm-linux-amd64\n"
        + "1815c035afd1ed638c9f193b1f847504a4523b74142938477df75e008547f04f  distill-sm-linux-arm64\n"
        + "5cb9a5814839794bf107b44939e511bce04fb67f69e5f70f818f6deaf9b701f9  distill-sm-windows-amd64.exe\n"
        + "c6d84a6b7670654352ecf25a6753029ffaa74a8c59ad5962a03de19a13d06e89  distill-sm-windows-arm64.exe\n";

    private readonly FakeSignalRelease _release = new();

    [Test]
    public void The_built_in_pin_vouches_for_every_target_of_the_published_release()
    {
        var pin = SignalHelperPin.Embedded();
        var checksums = Encoding.UTF8.GetBytes(PublishedChecksums);
        SignalHelperChecksums.ExpectedSha256(checksums, pin, "distill-sm-windows-arm64.exe")
            .ShouldBe("c6d84a6b7670654352ecf25a6753029ffaa74a8c59ad5962a03de19a13d06e89");
        SignalHelperChecksums.ExpectedSha256(checksums, pin, "distill-sm-linux-amd64").ShouldBe(pin.LinuxAmd64Sha256);
    }

    [Test]
    public void The_line_of_the_asked_asset_is_answered()
    {
        SignalHelperChecksums.ExpectedSha256(_release.Checksums, _release.Pin, FakeSignalRelease.Asset)
            .ShouldBe(FakeSignalRelease.Hash(_release.Binary));
    }

    [Test]
    public void A_checksums_file_other_than_the_pinned_one_is_refused()
    {
        var changed = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(_release.Checksums).Replace("windows", "windowz"));
        SignalHelperChecksums.ExpectedSha256(changed, _release.Pin, FakeSignalRelease.Asset).ShouldBeNull();
    }

    [Test]
    public void An_asset_the_file_does_not_name_is_refused()
    {
        SignalHelperChecksums.ExpectedSha256(_release.Checksums, _release.Pin, "distill-sm-windows-arm64.exe").ShouldBeNull();
    }

    [Test]
    public void A_pinned_file_whose_linux_line_disagrees_with_the_pinned_binary_hash_is_refused()
    {
        var pin = _release.Pin with { LinuxAmd64Sha256 = new string('0', 64) };
        SignalHelperChecksums.ExpectedSha256(_release.Checksums, pin, FakeSignalRelease.Asset).ShouldBeNull();
    }

    [TestCase(true, false, System.Runtime.InteropServices.Architecture.X64, "distill-sm-windows-amd64.exe")]
    [TestCase(true, false, System.Runtime.InteropServices.Architecture.Arm64, "distill-sm-windows-arm64.exe")]
    [TestCase(false, true, System.Runtime.InteropServices.Architecture.X64, "distill-sm-linux-amd64")]
    [TestCase(false, true, System.Runtime.InteropServices.Architecture.Arm64, "distill-sm-linux-arm64")]
    [TestCase(false, false, System.Runtime.InteropServices.Architecture.Arm64, null)]
    [TestCase(false, true, System.Runtime.InteropServices.Architecture.X86, null)]
    public void Each_machine_gets_its_asset_and_others_none(bool windows, bool linux, System.Runtime.InteropServices.Architecture architecture, string? asset)
    {
        SignalHelperAssets.For(windows, linux, architecture).ShouldBe(asset);
    }
}
