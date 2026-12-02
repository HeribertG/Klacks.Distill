// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Distill.Api.Infrastructure.HackerNews;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class HackerNewsHtmlTextTests
{
    private const int NestedCount = 5000;
    private const int TimeLimitSeconds = 2;

    [Test]
    public void A_bare_p_starts_a_new_paragraph() =>
        HackerNewsHtmlText.ToPlainText("Thanks for the compliments.<p>Tell you what").ShouldBe("Thanks for the compliments.\n\nTell you what");

    [Test]
    public void Links_keep_their_text_and_italics_lose_their_tags() =>
        HackerNewsHtmlText.ToPlainText("See <a href=\"https://example.org/x\" rel=\"nofollow\">example.org/x</a> and <i>this</i>")
            .ShouldBe("See example.org/x and this");

    [Test]
    public void Pre_code_keeps_its_line_breaks() =>
        HackerNewsHtmlText.ToPlainText("Code:<p><pre><code>  a = 1\n  b = 2\n</code></pre>").ShouldBe("Code:\n\n  a = 1\n  b = 2");

    [Test]
    public void Entities_are_decoded() =>
        HackerNewsHtmlText.ToPlainText("it&#x27;s &quot;fine&quot; &gt; ok").ShouldBe("it's \"fine\" > ok");

    [Test]
    public void Script_and_style_are_dropped() =>
        HackerNewsHtmlText.ToPlainText("a<script>alert(1)</script>b<style>p{}</style>c").ShouldBe("abc");

    [Test]
    public void Input_over_20000_is_cut_before_parsing_and_output_is_capped_at_3000()
    {
        HackerNewsHtmlText.ToPlainText(new string('a', 20000) + "<p>TAIL").ShouldNotContain("TAIL");
        HackerNewsHtmlText.ToPlainText(new string('a', 30000)).Length.ShouldBe(3000);
    }

    [Test]
    public void Empty_or_null_input_is_empty()
    {
        HackerNewsHtmlText.ToPlainText(null).ShouldBeEmpty();
        HackerNewsHtmlText.ToPlainText(string.Empty).ShouldBeEmpty();
    }

    [Test]
    public void Hostile_markup_produces_text_only_within_two_seconds()
    {
        var nested = string.Concat(Enumerable.Repeat("<span><i>", NestedCount));
        var stopwatch = Stopwatch.StartNew();

        var plain = HackerNewsHtmlText.ToPlainText("<img src=x onerror=alert(1)><p>visible<b><unclosed" + nested);

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(TimeLimitSeconds));
        plain.ShouldContain("visible");
        plain.ShouldNotContain("<");
        plain.ShouldNotContain("onerror");
    }
}
