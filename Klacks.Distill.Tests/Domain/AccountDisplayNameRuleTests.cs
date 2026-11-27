// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The display name of an account is cleaned like a chat name: control and format characters go, the zero-width non-joiner and
/// joiner inside a word stay, line breaks become one space, the result is trimmed and capped.
/// </summary>
[TestFixture]
public class AccountDisplayNameRuleTests
{
    private const int ZeroWidthNonJoiner = 0x200C;
    private const int ZeroWidthJoiner = 0x200D;
    private const int RightToLeftOverride = 0x202E;
    private const int PopDirectionalIsolate = 0x2069;
    private const int ByteOrderMark = 0xFEFF;

    [Test]
    public void Format_characters_go_and_the_joiners_inside_a_word_stay()
    {
        var persian = "می" + Text(ZeroWidthNonJoiner) + "خواهم";
        var family = "👨" + Text(ZeroWidthJoiner) + "👩";

        AccountDisplayNameRule.Normalize(" " + Text(RightToLeftOverride) + persian + " " + family + Text(PopDirectionalIsolate) + Text(ByteOrderMark) + " ")
            .ShouldBe(persian + " " + family);
    }

    [Test]
    public void Line_breaks_become_one_space_and_the_result_is_trimmed_and_capped()
    {
        AccountDisplayNameRule.Normalize("  Work\r\n\tMail  ").ShouldBe("Work Mail");
        AccountDisplayNameRule.Normalize(new string('a', FieldLimits.NameLength + 10)).Length.ShouldBe(FieldLimits.NameLength);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Nothing_usable_gives_an_empty_name(string? name)
    {
        AccountDisplayNameRule.Normalize(name).ShouldBeEmpty();
        AccountDisplayNameRule.Normalize(Text(RightToLeftOverride) + Text(ByteOrderMark)).ShouldBeEmpty();
    }

    private static string Text(int codePoint) => char.ConvertFromUtf32(codePoint);
}
