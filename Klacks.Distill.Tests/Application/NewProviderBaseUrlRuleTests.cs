// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NewProviderBaseUrlRuleTests
{
    [TestCase("https://api.groq.com/openai/v1/", "https://api.groq.com/openai/v1/")]
    [TestCase("https://api.groq.com/openai/v1", "https://api.groq.com/openai/v1/")]
    [TestCase("  https://llm.example.org  ", "https://llm.example.org/")]
    [TestCase("http://localhost:11434/v1", "http://localhost:11434/v1/")]
    [TestCase("http://127.0.0.1:11434/v1/", "http://127.0.0.1:11434/v1/")]
    [TestCase("http://[::1]:11434/v1/", "http://[::1]:11434/v1/")]
    public void An_allowed_url_is_returned_with_a_trailing_slash(string baseUrl, string expected)
    {
        NewProviderBaseUrlRule.Normalize(baseUrl).ShouldBe(expected);
    }

    [TestCase("http://llm.example.org/v1/")]
    [TestCase("http://192.168.1.20:11434/v1/")]
    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("https://user:pass@llm.example.org/v1/")]
    [TestCase("https://llm.example.org/v1/#part")]
    [TestCase("https://llm.example.org/v1/?key=abc")]
    [TestCase("/relative/v1/")]
    [TestCase("")]
    [TestCase("   ")]
    public void A_refused_url_gives_null(string baseUrl)
    {
        NewProviderBaseUrlRule.Normalize(baseUrl).ShouldBeNull();
    }

    [Test]
    public void A_url_longer_than_the_column_after_the_slash_is_added_gives_null()
    {
        const string prefix = "https://llm.example.org/";
        var exactlyFitting = prefix + new string('a', FieldLimits.UrlLength - prefix.Length - 1);
        var tooLongOnceSlashed = prefix + new string('a', FieldLimits.UrlLength - prefix.Length);

        NewProviderBaseUrlRule.Normalize(exactlyFitting).ShouldBe(exactlyFitting + "/");
        NewProviderBaseUrlRule.Normalize(tooLongOnceSlashed).ShouldBeNull();
    }
}
