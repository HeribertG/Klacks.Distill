// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The escaping of the frame delimiters in text that is about to sit between them: the four exact delimiters in any letter case, the
/// variants a note could use to slip past an exact match (white space, format characters such as the zero-width non-joiner and joiner,
/// full-width brackets, no space after the colon), text that only looks similar, idempotence, and a bound on the time for an input made
/// to be slow.
/// </summary>
[TestFixture]
public class ToolResultSanitizerTests
{
    private const int AdversarialRepeats = 20000;
    private const int TimeLimitMilliseconds = 3000;

    private static readonly string[] Exact =
    [
        ToolResultMarkers.BlockHeader,
        ToolResultMarkers.BlockFooter,
        ToolResultMarkers.ResultClose,
        ToolResultMarkers.ResultOpenPrefix,
    ];

    [TestCaseSource(nameof(Exact))]
    public void Every_exact_delimiter_is_escaped_in_any_letter_case(string delimiter)
    {
        ToolResultSanitizer.EscapeDelimiters("a " + delimiter + " b").ShouldBe("a " + ToolResultMarkers.EscapedMarkerReplacement + " b");
        ToolResultSanitizer.EscapeDelimiters(delimiter.ToUpperInvariant()).ShouldNotContain(delimiter.ToUpperInvariant());
        ToolResultSanitizer.EscapeDelimiters(delimiter.ToLowerInvariant()).ShouldNotContain(delimiter.ToLowerInvariant());
    }

    [TestCase("[/ Result]")]
    [TestCase("[ /Result ]")]
    [TestCase("[ / Result ]")]
    [TestCase("[Result:get_note]")]
    [TestCase("[Result :get_note]")]
    [TestCase("[ Result: get_note]")]
    [TestCase("[/Function  Results]")]
    [TestCase("[/ Function Results ]")]
    [TestCase("[ Function Results ]")]
    [TestCase("[Function\nResults]")]
    [TestCase("[​/Result]")]
    [TestCase("［/Result］")]
    [TestCase("［/Result]")]
    [TestCase("[/Result］")]
    [TestCase("［Result:get_note]")]
    [TestCase("[／Result]")]
    [TestCase("[Result： get_note]")]
    [TestCase("[/Re‌sult]")]
    [TestCase("[/Res‍ult]")]
    [TestCase("[/R‌e‍s‌u‍l‌t]")]
    [TestCase("[Re‌sult: get_note]")]
    [TestCase("[/Func‍tion Res‌ults]")]
    [TestCase("[Fun‌ction Results]")]
    public void A_variant_of_a_delimiter_is_escaped_too(string variant)
    {
        var escaped = ToolResultSanitizer.EscapeDelimiters("start " + variant + " end");

        escaped.ShouldContain(ToolResultMarkers.EscapedMarkerReplacement);
        escaped.ShouldNotContain("Result", Case.Insensitive);
        escaped.ShouldNotContain("Function", Case.Insensitive);
        escaped.ShouldStartWith("start ");
        escaped.ShouldEndWith(" end");
    }

    [TestCase("The result list [see notes] and the Results of a function")]
    [TestCase("[Result]")]
    [TestCase("[Results: 3]")]
    [TestCase("[Functions Results]")]
    [TestCase("Result: none")]
    [TestCase("[/Resultant]")]
    [TestCase("[x/Result]")]
    [TestCase("a [link] and [/path] and [Res ult:]")]
    [TestCase("")]
    public void Text_that_only_looks_similar_is_left_alone(string text)
    {
        ToolResultSanitizer.EscapeDelimiters(text).ShouldBe(text);
    }

    [Test]
    public void The_escaped_form_is_stable_and_is_no_delimiter_itself()
    {
        var once = ToolResultSanitizer.EscapeDelimiters("[/ Result] [Result:x] [/Function Results] [Function Results]");

        ToolResultSanitizer.EscapeDelimiters(once).ShouldBe(once);
        once.Split(ToolResultMarkers.EscapedMarkerReplacement).Length.ShouldBe(5);
    }

    [Test]
    public void Null_and_empty_text_give_empty_text()
    {
        ToolResultSanitizer.EscapeDelimiters(null).ShouldBe(string.Empty);
        ToolResultSanitizer.EscapeDelimiters(string.Empty).ShouldBe(string.Empty);
    }

    [TestCase("[/ ")]
    [TestCase("[‌‌‌‌‌‌‌‌‌‌")]
    [TestCase("[/Re‌‌‌‌‌‌‌‌‌su")]
    [TestCase("[/Function                      ")]
    [TestCase("[Result")]
    public void An_input_made_to_be_slow_is_handled_in_linear_time_and_changes_nothing_that_is_no_delimiter(string unit)
    {
        var text = string.Concat(Enumerable.Repeat(unit, AdversarialRepeats));
        var clock = Stopwatch.StartNew();

        var escaped = ToolResultSanitizer.EscapeDelimiters(text);

        clock.ElapsedMilliseconds.ShouldBeLessThan(TimeLimitMilliseconds);
        escaped.ShouldBe(text);
    }

    [Test]
    public void Many_real_delimiters_in_one_text_are_all_escaped_in_linear_time()
    {
        var text = string.Concat(Enumerable.Repeat("[/ Result]‌[Result:x]", AdversarialRepeats));
        var clock = Stopwatch.StartNew();

        var escaped = ToolResultSanitizer.EscapeDelimiters(text);

        clock.ElapsedMilliseconds.ShouldBeLessThan(TimeLimitMilliseconds);
        escaped.ShouldNotContain("Result");
    }
}
