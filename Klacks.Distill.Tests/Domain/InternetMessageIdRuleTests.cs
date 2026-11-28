// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The Message-ID of a mail is kept only in one normal form, "&lt;left@right&gt;", with a bounded alphabet and a length cap. A literal
/// right part still allows characters with a meaning in a query language, so only the stricter Gmail alphabet is safe in a Gmail
/// query, and any other query must escape the value itself. A broken header gives no id, never an error (decisions D1, D2).
/// </summary>
[TestFixture]
public class InternetMessageIdRuleTests
{
    [TestCase("abc.123@mail.example.org", "<abc.123@mail.example.org>")]
    [TestCase("<abc.123@mail.example.org>", "<abc.123@mail.example.org>")]
    [TestCase("  <A+b=c$d_e@[192.168.0.1]>  ", "<A+b=c$d_e@[192.168.0.1]>")]
    [TestCase("o'brien@example.org", "<o'brien@example.org>")]
    [TestCase("CAF=x_y-z{1}|~@mail.gmail.com", "<CAF=x_y-z{1}|~@mail.gmail.com>")]
    public void A_valid_id_gets_the_bracket_form(string raw, string expected)
    {
        InternetMessageIdRule.Normalize(raw).ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("no-at-sign")]
    [TestCase("two@at@signs")]
    [TestCase("with space@example.org")]
    [TestCase("<a@b> trailing")]
    [TestCase("a@b (comment)")]
    [TestCase(".lead@example.org")]
    [TestCase("trail.@example.org")]
    [TestCase("dou..ble@example.org")]
    [TestCase("quote\"x@example.org")]
    [TestCase("back\\slash@example.org")]
    [TestCase("ümlaut@example.org")]
    [TestCase("a@b\r\nX-Injected: 1")]
    [TestCase("<<a@b>>")]
    [TestCase("@example.org")]
    [TestCase("a@")]
    [TestCase("a@[x]y]")]
    [TestCase("nul\0byte@example.org")]
    public void A_malformed_id_is_dropped(string? raw)
    {
        InternetMessageIdRule.Normalize(raw).ShouldBeNull();
    }

    [Test]
    public void The_bracket_form_may_have_at_most_the_field_limit()
    {
        var fits = InternetMessageIdRule.Normalize(new string('a', 246) + "@b");

        fits.ShouldNotBeNull();
        fits.Length.ShouldBe(FieldLimits.InternetMessageIdLength);
        InternetMessageIdRule.Normalize(new string('a', 247) + "@b").ShouldBeNull();
    }

    [Test]
    public void A_very_long_header_is_dropped()
    {
        InternetMessageIdRule.Normalize(new string('a', 100_000) + "@b").ShouldBeNull();
    }

    [Test]
    public void A_literal_right_part_may_hold_an_at_sign_a_quote_parentheses_and_a_percent_sign_and_is_never_gmail_safe()
    {
        var normalized = InternetMessageIdRule.Normalize("id@[a@b\"c(d)%e<f>]");

        normalized.ShouldBe("<id@[a@b\"c(d)%e<f>]>");
        InternetMessageIdRule.IsGmailSearchSafe(normalized!).ShouldBeFalse();
    }

    [Test]
    public void Without_brackets_gives_the_bare_id()
    {
        InternetMessageIdRule.WithoutBrackets("<abc@example.org>").ShouldBe("abc@example.org");
    }

    [TestCase("<abc.123@mail.example.org>", true)]
    [TestCase("<a+b=c$d%e_f-g@example.org>", true)]
    [TestCase("<a{b}@example.org>", false)]
    [TestCase("<a'b@example.org>", false)]
    [TestCase("<a|b@example.org>", false)]
    [TestCase("<a@[1.2.3.4]>", false)]
    public void Only_a_plain_id_is_safe_in_a_gmail_search(string normalized, bool safe)
    {
        InternetMessageIdRule.IsGmailSearchSafe(normalized).ShouldBe(safe);
    }
}
