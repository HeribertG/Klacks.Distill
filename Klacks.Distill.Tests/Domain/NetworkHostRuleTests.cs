// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class NetworkHostRuleTests
{
    private static readonly string LongLabel = new('a', 64);
    private static readonly string LongHost = string.Join('.', new string('a', 63), new string('b', 63), new string('c', 63), new string('d', 63), "com");

    [TestCase("Social.Example", "social.example")]
    [TestCase("  social.example  ", "social.example")]
    [TestCase("mastodon.social", "mastodon.social")]
    [TestCase("bsky.social", "bsky.social")]
    [TestCase("a-b.c1.example", "a-b.c1.example")]
    public void A_plain_host_is_normalised_to_lower_case(string input, string expected) =>
        NetworkHostRule.Normalize(input).ShouldBe(expected);

    [TestCase("https://social.example", "social.example")]
    [TestCase("https://social.example/", "social.example")]
    [TestCase("HTTPS://Social.Example/", "social.example")]
    public void A_https_url_with_one_trailing_slash_gives_the_host(string input, string expected) =>
        NetworkHostRule.Normalize(input).ShouldBe(expected);

    [Test]
    public void An_idn_host_becomes_ascii() =>
        NetworkHostRule.Normalize("bücher.example").ShouldBe("xn--bcher-kva.example");

    [TestCase("http://social.example")]
    [TestCase("ftp://social.example")]
    [TestCase("social.example:8443")]
    [TestCase("https://social.example:443")]
    [TestCase("https://user@social.example")]
    [TestCase("https://social.example/path")]
    [TestCase("https://social.example//")]
    [TestCase("https://social.example/?a=1")]
    [TestCase("https://social.example/#x")]
    [TestCase("localhost")]
    [TestCase("127.0.0.1")]
    [TestCase("[::1]")]
    [TestCase("2130706433")]
    [TestCase("10.0.0.1")]
    [TestCase("intranet")]
    [TestCase("host.local")]
    [TestCase("host.localhost")]
    [TestCase("host.internal")]
    [TestCase("host.lan")]
    [TestCase("host.home.arpa")]
    [TestCase("host.test")]
    [TestCase("host.invalid")]
    [TestCase("-bad.example")]
    [TestCase("bad-.example")]
    [TestCase("a..example")]
    [TestCase(".example")]
    [TestCase("example.")]
    [TestCase("under_score.example")]
    [TestCase("social.example 8")]
    [TestCase("social .example")]
    [TestCase("host.1234")]
    [TestCase("host.c")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void A_refused_input_gives_null(string? input) => NetworkHostRule.Normalize(input).ShouldBeNull();

    [TestCase("münchen.example", "xn--mnchen-3ya.example")]
    [TestCase("MÜNCHEN.Example", "xn--mnchen-3ya.example")]
    [TestCase("social.xn--p1ai", "social.xn--p1ai")]
    [TestCase("пример.рф", "xn--e1afmkfd.xn--p1ai")]
    [TestCase("ｓｏｃｉａｌ．ｅｘａｍｐｌｅ", "social.example")]
    [TestCase("social。example", "social.example")]
    [TestCase("social｡example", "social.example")]
    [TestCase("SOCIAL.EXAMPLE", "social.example")]
    [TestCase("https://SOCIAL.EXAMPLE/", "social.example")]
    public void An_international_full_width_or_upper_case_host_is_accepted_only_in_its_normalised_ascii_form(string input, string expected) =>
        NetworkHostRule.Normalize(input).ShouldBe(expected);

    [TestCase("0x7f.0.0.1")]
    [TestCase("0177.0.0.1")]
    [TestCase("127.1")]
    [TestCase("127.0.1")]
    [TestCase("0x7f000001")]
    [TestCase("017700000001")]
    [TestCase("０x7f.0.0.1")]
    [TestCase("１２７.０.０.１")]
    [TestCase("127。0。0。1")]
    [TestCase("social.example.")]
    [TestCase("https://social.example./")]
    [TestCase("SOCIAL.EXAMPLE.")]
    [TestCase("social.xn--")]
    [TestCase("xn--.example")]
    public void An_ip_literal_in_any_notation_and_a_trailing_dot_are_refused(string input) =>
        NetworkHostRule.Normalize(input).ShouldBeNull();

    [TestCase("social.exam‍ple")]
    [TestCase("‮social.example")]
    [TestCase("social .example")]
    public void A_joiner_a_direction_override_and_a_no_break_space_are_refused(string input) =>
        NetworkHostRule.Normalize(input).ShouldBeNull();

    [TestCase("soc​ial.example")]
    [TestCase("social​.example")]
    [TestCase("social.example​")]
    public void A_zero_width_space_is_dropped_by_the_idn_mapping_and_only_the_plain_ascii_host_comes_out(string input) =>
        NetworkHostRule.Normalize(input).ShouldBe("social.example");

    [Test]
    public void A_label_of_64_characters_is_refused() => NetworkHostRule.Normalize($"{LongLabel}.example").ShouldBeNull();

    [Test]
    public void A_host_over_255_characters_is_refused() => NetworkHostRule.Normalize(LongHost).ShouldBeNull();

    [Test]
    public void A_host_with_a_control_character_is_refused() => NetworkHostRule.Normalize("social\u0000.example").ShouldBeNull();
}
