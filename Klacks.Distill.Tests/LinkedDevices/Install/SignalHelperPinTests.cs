// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.LinkedDevices.Install;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.LinkedDevices.Install;

[TestFixture]
public sealed class SignalHelperPinTests
{
    private const string A = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string B = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string C = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";

    [Test]
    public void A_complete_pin_is_read()
    {
        SignalHelperPin.Parse($"tag distill-sm-v2026.12.2\nsha256 {A}\nsums-sha256 {B}\nnotices-sha256 {C}\nbuilt 2026-12-07\n")
            .ShouldBe(new SignalHelperPin("distill-sm-v2026.12.2", A, B, C));
    }

    [TestCase("sha256 " + A + "\nsums-sha256 " + B + "\nnotices-sha256 " + C)]
    [TestCase("tag distill-sm-v2026.12.2\nsha256 " + A + "\nnotices-sha256 " + C)]
    [TestCase("tag ../evil\nsha256 " + A + "\nsums-sha256 " + B + "\nnotices-sha256 " + C)]
    [TestCase("tag distill-sm-v2026.12.2\nsha256 " + A + "\nsums-sha256 XYZ\nnotices-sha256 " + C)]
    [TestCase("tag distill-sm-v2026.12.2\ntag distill-sm-v2026.12.3\nsha256 " + A + "\nsums-sha256 " + B + "\nnotices-sha256 " + C)]
    public void A_pin_with_a_missing_repeated_or_malformed_value_is_refused(string text)
    {
        SignalHelperPin.Parse(text).ShouldBeNull();
    }

    [Test]
    public void The_built_in_pin_is_the_file_deploy_distill_sm_pin()
    {
        var file = File.ReadAllText(Path.Combine(Path.GetDirectoryName(RepositoryPaths.ApiRoot())!, "deploy", "distill-sm.pin"));
        SignalHelperPin.Embedded().ShouldBe(SignalHelperPin.Parse(file));
    }
}
