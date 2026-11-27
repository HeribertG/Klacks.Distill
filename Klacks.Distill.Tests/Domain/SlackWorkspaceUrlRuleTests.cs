// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class SlackWorkspaceUrlRuleTests
{
    [TestCase("https://example.slack.com/", "https://example.slack.com/")]
    [TestCase("https://Example-Team.slack.com", "https://example-team.slack.com/")]
    [TestCase("https://acme.enterprise.slack.com/", "https://acme.enterprise.slack.com/")]
    public void A_slack_workspace_address_is_accepted(string url, string expected)
    {
        SlackWorkspaceUrlRule.Normalize(url).ShouldBe(expected);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("http://example.slack.com/")]
    [TestCase("https://example.slack.com.evil.test/")]
    [TestCase("https://slack.com.evil.example/")]
    [TestCase("https://evilslack.com/")]
    [TestCase("https://example.evilslack.com/")]
    [TestCase("https://user:secret@example.slack.com/")]
    [TestCase("https://evil.test/")]
    [TestCase("https://slack.com/")]
    [TestCase("https://a.b.slack.com/")]
    [TestCase("https://user@example.slack.com/")]
    [TestCase("https://example.slack.com:8443/")]
    [TestCase("https://example.slack.com/archives")]
    [TestCase("https://example.slack.com/?x=1")]
    [TestCase("javascript:alert(1)")]
    public void Anything_else_is_refused(string? url)
    {
        SlackWorkspaceUrlRule.Normalize(url).ShouldBeNull();
    }
}
