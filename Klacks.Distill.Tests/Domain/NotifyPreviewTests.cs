// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class NotifyPreviewTests
{
    private const string Ellipsis = "…";

    [TestCase("abc‮def", "abcdef")]
    [TestCase("a​b⁠c﻿d", "abcd")]
    [TestCase("tag\U000E0041\U000E007Fend", "tagend")]
    [TestCase("‪left‬ ⁦iso⁩", "left iso")]
    public void Format_characters_are_removed_from_the_preview(string text, string expected)
    {
        NotifyPreview.Build(text).ShouldBe(expected);
    }

    [Test]
    public void A_persian_word_keeps_its_zero_width_non_joiner_and_joiner()
    {
        const string Persian = "می‌خواهم ب‍ا";

        NotifyPreview.Build(Persian).ShouldBe(Persian);
    }
    private const char Emoji1 = '\uD83D';
    private const char Emoji2 = '\uDE00';

    [TestCase(null, "")]
    [TestCase("", "")]
    [TestCase("   \r\n\t ", "")]
    [TestCase("Kurz.", "Kurz.")]
    [TestCase("  Hallo\r\n\r\nWelt \t und mehr  ", "Hallo Welt und mehr")]
    [TestCase("Link: https://example.org/a?b=c", "Link: https://example.org/a?b=c")]
    public void Short_text_is_only_normalised(string? text, string expected)
    {
        NotifyPreview.Build(text).ShouldBe(expected);
    }

    [Test]
    public void A_text_of_exactly_the_limit_is_kept_whole()
    {
        var text = new string('a', FieldLimits.NotifyPreviewMaxLength);

        NotifyPreview.Build(text).ShouldBe(text);
    }

    [Test]
    public void A_longer_text_is_cut_at_a_word_boundary_in_the_last_forty_characters_with_an_ellipsis()
    {
        var words = string.Join(' ', Enumerable.Repeat("wort", 80));

        var preview = NotifyPreview.Build(words);

        preview.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        preview.ShouldEndWith("wort" + Ellipsis);
        preview.ShouldNotContain(" " + Ellipsis);
        preview.Length.ShouldBeGreaterThan(FieldLimits.NotifyPreviewMaxLength - FieldLimits.NotifyPreviewWordWindow - 1);
    }

    [Test]
    public void Without_a_space_in_the_last_forty_characters_the_cut_is_hard()
    {
        var text = "a " + new string('b', 400);

        var preview = NotifyPreview.Build(text);

        preview.Length.ShouldBe(FieldLimits.NotifyPreviewMaxLength);
        preview.ShouldEndWith("b" + Ellipsis);
    }

    [Test]
    public void A_surrogate_pair_is_never_split()
    {
        var limitWithoutEllipsis = FieldLimits.NotifyPreviewMaxLength - Ellipsis.Length;
        var text = new string('x', limitWithoutEllipsis - 1) + Emoji1 + Emoji2 + new string('y', 50);

        var preview = NotifyPreview.Build(text);

        preview.ShouldEndWith(Ellipsis);
        var body = preview[..^Ellipsis.Length];
        char.IsHighSurrogate(body[^1]).ShouldBeFalse();
        preview.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
    }

    [Test]
    public void A_label_key_passes_unchanged()
    {
        NotifyPreview.Build(NotifyPreviewLabels.Photo).ShouldBe("preview.photo");
    }
}
