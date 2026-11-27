// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a Slack note is built only from ids Distill stored and a validated workspace host (decision D31). Any input
/// outside Slack's id and timestamp alphabet gives no link at all, never an altered one.
/// </summary>
[TestFixture]
public class SlackNoteLinkBuilderTests
{
    private const string Workspace = "https://example.slack.com/";

    private readonly SlackNoteLinkBuilder _builder = new();

    [Test]
    public void A_message_links_to_its_permalink_on_the_workspace_host()
    {
        _builder.Build(Source(Workspace, "C0CHAN01:1764230400.123456", null))
            .ShouldBe("https://example.slack.com/archives/C0CHAN01/p1764230400123456");
    }

    [Test]
    public void An_enterprise_workspace_is_accepted()
    {
        _builder.Build(Source("https://acme.enterprise.slack.com/", "D0CONV01:1.000001", null))
            .ShouldBe("https://acme.enterprise.slack.com/archives/D0CONV01/p1000001");
    }

    [Test]
    public void A_thread_reply_carries_the_thread_and_the_channel()
    {
        _builder.Build(Source(Workspace, "C0CHAN01:1764230500.000200", "1764230400.123456"))
            .ShouldBe("https://example.slack.com/archives/C0CHAN01/p1764230500000200?thread_ts=1764230400.123456&cid=C0CHAN01");
    }

    [Test]
    public void A_thread_parent_has_no_thread_suffix()
    {
        _builder.Build(Source(Workspace, "C0CHAN01:1764230400.123456", "1764230400.123456"))
            .ShouldBe("https://example.slack.com/archives/C0CHAN01/p1764230400123456");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("http://example.slack.com/")]
    [TestCase("https://evil.test/")]
    [TestCase("https://example.slack.com.evil.test/")]
    [TestCase("https://example.slack.com/archives/")]
    [TestCase("https://example.slack.com/?x=1")]
    [TestCase("https://example.slack.com/#top")]
    [TestCase("https://example.slack.com:8443/")]
    [TestCase("https://user@example.slack.com/")]
    [TestCase("https://slack.com/")]
    [TestCase("javascript:alert(1)")]
    public void Without_a_valid_workspace_url_there_is_no_link(string? workspaceUrl)
    {
        _builder.Build(Source(workspaceUrl, "C0CHAN01:1.000001", null)).ShouldBeNull();
    }

    [TestCase("c0lower1:1.000001", null)]
    [TestCase("C0/../x:1.000001", null)]
    [TestCase("C0CHAN01:1.0001&x=1", null)]
    [TestCase("C0CHAN01:1.0001#x", null)]
    [TestCase("C0CHAN01:1.0001/x", null)]
    [TestCase("C0CHAN01?x:1.000001", null)]
    [TestCase("C0CHAN01:1.000001:2", null)]
    [TestCase("C0CHAN01:.000001", null)]
    [TestCase("C0CHAN01:1.", null)]
    [TestCase("C0CHAN01:1.0000０1", null)]
    [TestCase(":1.000001", null)]
    [TestCase("7:42", null)]
    [TestCase("C0CHAN01:1.000002", "1.0001?x=1")]
    [TestCase("C0CHAN01:1.000002", "1.0001&cid=X")]
    [TestCase("C0CHAN01:1.000002", "javascript:1")]
    [TestCase("C0CHAN01:1.000002", "")]
    public void Ids_or_timestamps_outside_slacks_alphabet_give_no_link(string externalId, string? threadTs)
    {
        _builder.Build(Source(Workspace, externalId, threadTs)).ShouldBeNull();
    }

    [Test]
    public void A_built_link_never_has_more_than_the_expected_path_query_and_no_fragment()
    {
        var link = _builder.Build(Source(Workspace, "C0CHAN01:1764230500.000200", "1764230400.123456"))!;

        var uri = new Uri(link);
        uri.Host.ShouldBe("example.slack.com");
        uri.Segments.ShouldBe(["/", "archives/", "C0CHAN01/", "p1764230500000200"]);
        uri.Query.ShouldBe("?thread_ts=1764230400.123456&cid=C0CHAN01");
        uri.Fragment.ShouldBeEmpty();
    }

    [Test]
    public void The_builder_belongs_to_slack()
    {
        _builder.Kind.ShouldBe(SourceKind.Slack);
    }

    private static NoteLinkSource Source(string? workspaceUrl, string externalId, string? threadTs) =>
        new(SourceKind.Slack, workspaceUrl, externalId, threadTs);
}
