// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class MastodonHtmlTextTests
{
    private const int NestedSpanCount = 10000;
    private const int TimeLimitSeconds = 2;
    private const string InvisiblePrefix = "<span class=\"invisible\">https://</span>";
    private const string VisibleLinkPart = "<span class=\"ellipsis\">example.com/long/pa</span>";
    private const string InvisibleTail = "<span class=\"invisible\">th/more</span>";

    [Test]
    public void Paragraphs_and_breaks_become_line_breaks()
    {
        MastodonHtmlText.ToPlainText("<p>First<br>second</p><p>Third</p>").ShouldBe("First\nsecond\n\nThird");
    }

    [Test]
    public void Invisible_spans_are_dropped_and_visible_link_text_stays()
    {
        var html = $"<p>See <a href=\"https://example.com/long/path/more\" rel=\"nofollow noopener\" target=\"_blank\">{InvisiblePrefix}{VisibleLinkPart}{InvisibleTail}</a></p>";

        MastodonHtmlText.ToPlainText(html).ShouldBe("See example.com/long/pa");
    }

    [Test]
    public void A_nested_span_inside_an_invisible_span_stays_hidden_and_the_text_after_it_returns()
    {
        MastodonHtmlText.ToPlainText("<p>a<span class=\"invisible\">x<span>y</span>z</span>b</p>").ShouldBe("ab");
    }

    [Test]
    public void A_mention_link_keeps_the_at_name()
    {
        var html = "<p><span class=\"h-card\"><a href=\"https://social.example/@owner\" class=\"u-url mention\">@<span>owner</span></a></span> hello</p>";

        MastodonHtmlText.ToPlainText(html).ShouldBe("@owner hello");
    }

    [Test]
    public void Script_and_style_are_dropped()
    {
        MastodonHtmlText.ToPlainText("<p>a</p><script>alert('hidden-marker')</script><style>p{color:red}</style><p>b</p>")
            .ShouldBe("a\n\nb");
    }

    [Test]
    public void Character_references_are_decoded()
    {
        MastodonHtmlText.ToPlainText("<p>Tom &amp; Jerry &lt;3 &#233;</p>").ShouldBe("Tom & Jerry <3 é");
    }

    [Test]
    public void Input_over_20000_characters_is_cut_before_parsing()
    {
        var html = "<p>" + new string('a', MastodonDefaults.MaxHtmlChars) + "</p><p>tail-marker</p>";

        MastodonHtmlText.ToPlainText(html).ShouldNotContain("tail-marker");
    }

    [Test]
    public void Output_is_capped_at_3000_characters()
    {
        var html = "<p>" + new string('a', MastodonDefaults.MaxBodyChars + 1) + "</p>";

        MastodonHtmlText.ToPlainText(html).Length.ShouldBe(MastodonDefaults.MaxBodyChars);
    }

    [Test]
    public void Hostile_markup_produces_text_only()
    {
        var nested = string.Concat(Enumerable.Repeat("<span class=\"invisible\">", NestedSpanCount));
        var stopwatch = Stopwatch.StartNew();

        var plain = MastodonHtmlText.ToPlainText("<img src=x onerror=alert(1)><p>visible<b><i><unclosed" + nested);

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(TimeLimitSeconds));
        plain.ShouldContain("visible");
        plain.ShouldNotContain("onerror");
        plain.ShouldNotContain("<");
    }

    [Test]
    public void Empty_or_null_html_gives_empty_text()
    {
        MastodonHtmlText.ToPlainText(string.Empty).ShouldBeEmpty();
        MastodonHtmlText.ToPlainText(null).ShouldBeEmpty();
    }
}
