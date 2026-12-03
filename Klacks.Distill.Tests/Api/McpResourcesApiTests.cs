// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The knowledge texts as MCP resources, over the real protocol on the application's own pipeline (no database): the list holds one
/// entry per topic at <c>distill://knowledge/&lt;name&gt;</c> and nothing else; a read returns the unchanged text of the topic as
/// markdown; an unknown name, a foreign prefix and a path trick are the protocol error ResourceNotFound whose message never repeats the
/// requested address.
/// </summary>
[TestFixture]
public class McpResourcesApiTests
{
    private const string Foreign = "distill://knowledge/../secret-marker-7731";

    private readonly DistillKnowledgeCatalogue _knowledge = new();
    private McpPipelineTestHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        _host = await McpPipelineTestHost.StartAsync();
        _host.Settings.Enabled = true;
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task The_list_holds_one_resource_per_topic_and_nothing_else()
    {
        await using var client = await _host.ConnectAsync(_host.Tokens.Add(_host.NowUtc).PlainKey);

        var resources = await client.ListResourcesAsync();

        resources.Select(resource => resource.Uri).ShouldBe(
            Enum.GetValues<DistillKnowledgeTopic>().Select(topic => $"{McpDefaults.KnowledgeUriPrefix}{_knowledge.NameOf(topic)}"),
            ignoreOrder: true);
        resources.ShouldAllBe(resource => resource.MimeType == McpDefaults.KnowledgeMimeType);
    }

    [Test]
    public async Task A_read_returns_the_unchanged_text_of_the_topic()
    {
        await using var client = await _host.ConnectAsync(_host.Tokens.Add(_host.NowUtc).PlainKey);

        foreach (var topic in Enum.GetValues<DistillKnowledgeTopic>())
        {
            var read = await client.ReadResourceAsync($"{McpDefaults.KnowledgeUriPrefix}{_knowledge.NameOf(topic)}");

            read.Contents.Single().ShouldBeOfType<TextResourceContents>().Text.ShouldBe(_knowledge.Read(topic));
        }
    }

    [Test]
    public async Task An_unknown_name_and_a_foreign_address_are_resource_not_found_without_the_address()
    {
        await using var client = await _host.ConnectAsync(_host.Tokens.Add(_host.NowUtc).PlainKey);

        foreach (var uri in new[] { $"{McpDefaults.KnowledgeUriPrefix}no_such_topic", Foreign, "file:///etc/passwd", $"{McpDefaults.KnowledgeUriPrefix}" })
        {
            var refused = await Should.ThrowAsync<McpProtocolException>(async () => await client.ReadResourceAsync(uri));

            refused.ErrorCode.ShouldBe(McpErrorCode.ResourceNotFound);
            refused.Message.ShouldContain(McpServerTexts.ResourceNotFound);
            refused.Message.ShouldNotContain("secret-marker");
            refused.Message.ShouldNotContain("passwd");
            refused.Message.ShouldNotContain("no_such_topic");
        }
    }
}
