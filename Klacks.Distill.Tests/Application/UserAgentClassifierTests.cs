// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class UserAgentClassifierTests
{
    [TestCase("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1",
        DevicePlatform.IPhone, DeviceBrowser.Safari)]
    [TestCase("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/131.0.6778.73 Mobile/15E148 Safari/604.1",
        DevicePlatform.IPhone, DeviceBrowser.Chrome)]
    [TestCase("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) FxiOS/133.0 Mobile/15E148 Safari/605.1.15",
        DevicePlatform.IPhone, DeviceBrowser.Firefox)]
    [TestCase("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) EdgiOS/131.0 Mobile/15E148 Safari/605.1.15",
        DevicePlatform.IPhone, DeviceBrowser.Edge)]
    [TestCase("Mozilla/5.0 (iPad; CPU OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1",
        DevicePlatform.IPad, DeviceBrowser.Safari)]
    [TestCase("Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.6778.81 Mobile Safari/537.36",
        DevicePlatform.Android, DeviceBrowser.Chrome)]
    [TestCase("Mozilla/5.0 (Linux; Android 15; Pixel 9) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36 EdgA/131.0.0.0",
        DevicePlatform.Android, DeviceBrowser.Edge)]
    [TestCase("Mozilla/5.0 (Android 15; Mobile; rv:133.0) Gecko/133.0 Firefox/133.0", DevicePlatform.Android, DeviceBrowser.Firefox)]
    [TestCase("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0",
        DevicePlatform.Windows, DeviceBrowser.Edge)]
    [TestCase("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        DevicePlatform.Windows, DeviceBrowser.Chrome)]
    [TestCase("Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0", DevicePlatform.Windows, DeviceBrowser.Firefox)]
    [TestCase("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15",
        DevicePlatform.MacOs, DeviceBrowser.Safari)]
    [TestCase("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        DevicePlatform.Linux, DeviceBrowser.Chrome)]
    [TestCase("curl/8.10.1", DevicePlatform.Unknown, DeviceBrowser.Other)]
    [TestCase("", DevicePlatform.Unknown, DeviceBrowser.Other)]
    [TestCase(null, DevicePlatform.Unknown, DeviceBrowser.Other)]
    public void A_user_agent_is_named_by_a_pair_from_the_closed_vocabulary(string? userAgent, DevicePlatform platform, DeviceBrowser browser)
    {
        UserAgentClassifier.Classify(userAgent).ShouldBe((platform, browser));
    }

    [Test]
    public void Only_the_first_characters_are_looked_at_so_a_marker_far_behind_names_nothing()
    {
        var padded = new string('x', OwnerSessionDefaults.UserAgentScanLength) + " (iPhone) Edg/1";

        UserAgentClassifier.Classify(padded).ShouldBe((DevicePlatform.Unknown, DeviceBrowser.Other));
    }
}
