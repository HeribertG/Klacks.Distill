// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The fixed rules of the channel vault: the service keys an entry may carry, the one shape of an extension origin and the allowed range
/// of the key derivation.
/// </summary>
[TestFixture]
public sealed class VaultRulesTests
{
    private const string ValidOrigin = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private static readonly byte[] Salt16 = new byte[VaultDefaults.SaltBytes];

    [Test]
    public void The_service_keys_are_the_known_services_and_the_five_password_chat_kinds()
    {
        VaultServiceKeys.All.Count.ShouldBe(KnownServices.All.Count + 5);
        VaultServiceKeys.All.ShouldContain("instagram");
        VaultServiceKeys.All.ShouldContain("github");
        VaultServiceKeys.All.ShouldContain("slack");
        VaultServiceKeys.All.ShouldContain("hackernews");
        VaultServiceKeys.All.ShouldNotContain("telegram");
        VaultServiceKeys.All.ShouldNotContain("whatsapp");
        VaultServiceKeys.All.ShouldNotContain("signal");
        VaultServiceKeys.All.ShouldNotContain("imap");
        VaultServiceKeys.All.Distinct().Count().ShouldBe(VaultServiceKeys.All.Count);
        VaultServiceKeys.All.ShouldAllBe(key => key.Length <= VaultDefaults.ServiceKeyLength && key.All(char.IsAsciiLetterLower));
    }

    [Test]
    public void The_service_keys_are_exactly_the_seventeen_the_extension_knows_in_the_same_order()
    {
        VaultServiceKeys.All.ShouldBe(
        [
            "github", "facebook", "instagram", "linkedin", "reddit", "discord", "tiktok", "snapchat", "quora", "pinterest", "tumblr",
            "teams", "slack", "mastodon", "misskey", "hackernews", "discourse",
        ]);
    }

    [TestCase("instagram", true)]
    [TestCase("Instagram", false)]
    [TestCase("telegram", false)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void Only_a_listed_key_is_known(string? key, bool known) => VaultServiceKeys.IsKnown(key).ShouldBe(known);

    [TestCase(ValidOrigin, true)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmno", false)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmnopa", false)]
    [TestCase("chrome-extension://ABCDEFGHIJKLMNOPABCDEFGHIJKLMNOP", false)]
    [TestCase("chrome-extension://qbcdefghijklmnopabcdefghijklmnop", false)]
    [TestCase("chrome-extension://abcdefghijklmnopabcdefghijklmnop/", false)]
    [TestCase("moz-extension://abcdefghijklmnopabcdefghijklmnop", false)]
    [TestCase("https://evil.example", false)]
    [TestCase("null", false)]
    [TestCase(null, false)]
    public void Only_a_chrome_extension_origin_is_accepted(string? origin, bool accepted) =>
        ExtensionOriginRule.IsExtensionOrigin(origin).ShouldBe(accepted);

    [Test]
    public void An_origin_with_a_trailing_line_break_is_refused() =>
        ExtensionOriginRule.IsExtensionOrigin(ValidOrigin + "\n").ShouldBeFalse();

    [TestCase(VaultDefaults.MinKdfIterations, true)]
    [TestCase(VaultDefaults.MinKdfIterations - 1, false)]
    [TestCase(VaultDefaults.MaxKdfIterations, true)]
    [TestCase(VaultDefaults.MaxKdfIterations + 1, false)]
    public void The_iterations_must_lie_in_the_allowed_range(int iterations, bool allowed) =>
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, iterations, Salt16).ShouldBe(allowed);

    [Test]
    public void Another_algorithm_or_a_salt_of_another_length_is_refused()
    {
        VaultKdfRule.IsAllowed("PBKDF2-SHA512", VaultDefaults.MinKdfIterations, Salt16).ShouldBeFalse();
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, VaultDefaults.MinKdfIterations, new byte[VaultDefaults.SaltBytes - 1]).ShouldBeFalse();
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, VaultDefaults.MinKdfIterations, new byte[VaultDefaults.SaltBytes + 1]).ShouldBeFalse();
        VaultKdfRule.IsAllowed(VaultDefaults.KdfAlgorithm, VaultDefaults.MinKdfIterations, null).ShouldBeFalse();
    }
}
