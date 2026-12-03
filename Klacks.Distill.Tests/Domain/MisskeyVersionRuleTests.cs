// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class MisskeyVersionRuleTests
{
    [TestCase("13.13.2")]
    [TestCase("13.13.99")]
    [TestCase("13.0.0")]
    [TestCase("12.119.0")]
    [TestCase("11.0.0")]
    [TestCase("0.0.0")]
    [TestCase("13.13.2-beta.1")]
    [TestCase("13.13.2+build.5")]
    public void A_version_below_13_14_0_is_too_old(string version)
    {
        MisskeyVersionRule.IsTooOld(version).ShouldBeTrue();
    }

    [TestCase("13.14.0")]
    [TestCase("13.14.1")]
    [TestCase("13.15.0")]
    [TestCase("14.0.0")]
    [TestCase("2025.4.0")]
    [TestCase("2026.12.0")]
    [TestCase("2025.4.0-beta.1")]
    [TestCase("13.14.0-rc.1")]
    [TestCase("2025.4.0+fork.2")]
    public void A_version_at_or_above_13_14_0_is_not_too_old(string version)
    {
        MisskeyVersionRule.IsTooOld(version).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase(" ")]
    [TestCase("unknown")]
    [TestCase("2025.x")]
    [TestCase("2025.4")]
    [TestCase("13")]
    [TestCase("13.13.2.1")]
    [TestCase("13..2")]
    [TestCase("-1.0.0")]
    [TestCase("+13.13.2")]
    [TestCase("13.+13.2")]
    [TestCase(" 13.13.2")]
    [TestCase("13.13.2 ")]
    [TestCase("v13.13.2")]
    [TestCase("13.13.２")]
    [TestCase("99999999999.0.0")]
    [TestCase("13.13.99999999999")]
    public void A_version_that_is_not_x_y_z_is_not_called_too_old_because_forks_use_their_own_numbers(string? version)
    {
        MisskeyVersionRule.IsTooOld(version!).ShouldBeFalse();
    }

    [Test]
    public void The_minimum_of_the_rule_is_the_one_the_defaults_name()
    {
        MisskeyDefaults.MinBearerVersion.ShouldBe(MisskeyVersionRule.MinimumBearerVersion);
        MisskeyDefaults.MinBearerVersion.ShouldBe("13.14.0");
        MisskeyVersionRule.IsTooOld(MisskeyDefaults.MinBearerVersion).ShouldBeFalse();
    }
}
