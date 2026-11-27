// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Application.Validation;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class SearchTermsTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("\t\n")]
    public void A_missing_or_blank_text_gives_no_word(string? search)
    {
        SearchTerms.Split(search).ShouldBeEmpty();
    }

    [Test]
    public void The_text_is_trimmed_and_split_on_any_white_space()
    {
        SearchTerms.Split("  Anna \t offer\n50%  ").ShouldBe(["Anna", "offer", "50%"]);
    }

    [TestCase(null, true)]
    [TestCase("", true)]
    [TestCase("one two three four five", true)]
    [TestCase("one two three four five six", false)]
    public void The_attribute_allows_at_most_five_words(string? search, bool valid)
    {
        new SearchTextAttribute().IsValid(search).ShouldBe(valid);
    }

    [Test]
    public void The_attribute_counts_the_length_after_trimming()
    {
        var longest = new string('a', SearchLimits.MaxLength);

        new SearchTextAttribute().IsValid("   " + longest + "   ").ShouldBeTrue();
        new SearchTextAttribute().IsValid(longest + "a").ShouldBeFalse();
    }

    [Test]
    public void The_error_text_names_the_field_and_the_rule_only()
    {
        new SearchTextAttribute().FormatErrorMessage("Search")
            .ShouldBe("The field Search must have at most 100 characters and at most 5 words.");
    }
}
