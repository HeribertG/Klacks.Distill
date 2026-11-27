// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class TextSanitizerTests
{
    private const int Limit = 500;
    private const string Emoji = "\U0001F600";
    private const string Replacement = "�";

    [Test]
    public void Null_becomes_an_empty_string()
    {
        TextSanitizer.Clean(null, Limit, allowLineBreaks: false).ShouldBe(string.Empty);
    }

    [Test]
    public void A_nul_character_and_other_control_characters_are_removed_when_line_breaks_are_allowed()
    {
        TextSanitizer.Clean("a\0b\u0001c\u007Fd\u0085e", Limit, allowLineBreaks: true).ShouldBe("abcde");
    }

    [Test]
    public void A_nul_character_and_other_control_characters_are_removed_in_single_line_mode()
    {
        TextSanitizer.Clean("a\0b\u0001c\u007Fd\u0085e", Limit, allowLineBreaks: false).ShouldBe("abcd e");
    }

    [Test]
    public void Tab_line_feed_and_carriage_return_are_kept_where_line_breaks_are_allowed()
    {
        TextSanitizer.Clean("a\tb\r\nc", Limit, allowLineBreaks: true).ShouldBe("a\tb\r\nc");
    }

    [Test]
    public void Every_line_break_becomes_one_space_in_single_line_mode()
    {
        var cleaned = TextSanitizer.Clean("Anna\r\nSubject: forged\n\nline" + (char)0x2028 + "end\tx", Limit, allowLineBreaks: false);

        cleaned.ShouldBe("Anna Subject: forged line end x");
        cleaned.ShouldNotContain('\n');
        cleaned.ShouldNotContain('\r');
    }

    [Test]
    public void A_lone_surrogate_is_replaced_and_a_valid_pair_is_kept()
    {
        TextSanitizer.Clean("a\uD83Db\uDE00c" + Emoji, Limit, allowLineBreaks: false)
            .ShouldBe("a" + Replacement + "b" + Replacement + "c" + Emoji);
    }

    [Test]
    public void A_cut_never_splits_a_surrogate_pair()
    {
        var text = new string('x', Limit - 1) + Emoji + "tail";

        var cleaned = TextSanitizer.Clean(text, Limit, allowLineBreaks: false);

        cleaned.ShouldBe(new string('x', Limit - 1));
    }

    [Test]
    public void A_cut_never_splits_a_text_element()
    {
        var cleaned = TextSanitizer.Clean("aéz", 2, allowLineBreaks: false);

        cleaned.ShouldBe("a");
    }

    [Test]
    public void Text_within_the_limit_is_returned_unchanged()
    {
        TextSanitizer.Clean("Offer for the roof", Limit, allowLineBreaks: false).ShouldBe("Offer for the roof");
    }

    [Test]
    public void A_single_text_element_longer_than_the_limit_is_still_cut_to_the_limit()
    {
        var text = "e" + new string('́', 50);

        var cleaned = TextSanitizer.Clean(text, 10, allowLineBreaks: false);

        cleaned.Length.ShouldBe(10);
    }

    [Test]
    public void A_very_long_text_is_cut_to_the_limit()
    {
        TextSanitizer.Clean(new string('a', 50_000), Limit, allowLineBreaks: false).Length.ShouldBe(Limit);
    }

    [TestCase("‮")]
    [TestCase("‪")]
    [TestCase("‫")]
    [TestCase("‬")]
    [TestCase("‭")]
    [TestCase("⁦")]
    [TestCase("⁧")]
    [TestCase("⁨")]
    [TestCase("⁩")]
    [TestCase("​")]
    [TestCase("‎")]
    [TestCase("‏")]
    [TestCase("﻿")]
    [TestCase("\U000E0001")]
    [TestCase("⁠")]
    [TestCase("؜")]
    public void A_name_loses_every_bidirectional_and_other_format_character(string format)
    {
        TextSanitizer.CleanName($"Anna{format}gpj.exe", Limit).ShouldBe("Annagpj.exe");
    }

    [Test]
    public void A_persian_name_keeps_its_zero_width_non_joiner()
    {
        const string name = "مهر‌آسا نیک‌نام";

        TextSanitizer.CleanName(name, Limit).ShouldBe(name);
    }

    [Test]
    public void An_emoji_sequence_keeps_its_zero_width_joiner()
    {
        const string name = "Anna \U0001F469‍\U0001F4BB";

        TextSanitizer.CleanName(name, Limit).ShouldBe(name);
    }

    [Test]
    public void A_right_to_left_override_is_still_removed_next_to_a_kept_joiner()
    {
        TextSanitizer.CleanName("مهر‌آسا‮gpj.exe", Limit)
            .ShouldBe("مهر‌آساgpj.exe");
    }

    [Test]
    public void A_name_loses_control_characters_and_line_breaks_and_is_trimmed()
    {
        TextSanitizer.CleanName("  Anna\r\nInjected\u0001\u0085 ", Limit).ShouldBe("Anna Injected");
    }

    [Test]
    public void A_name_keeps_the_letters_of_every_script()
    {
        const string names = "Zoë Łukasz Ελένη Анна 李小龙 さくら 김민준 محمد דוד राम ไทย";

        TextSanitizer.CleanName(names, Limit).ShouldBe(names);
    }

    [Test]
    public void A_name_is_cut_to_its_limit_after_the_format_characters_are_gone()
    {
        TextSanitizer.CleanName(new string('‮', 10) + "abcdef", 3).ShouldBe("abc");
    }
}
