// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Mcp;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Application;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The protocol smoke test for both eras on the application's own pipeline (no database): a client pinned to 2026-07-28, one that
/// probes <c>server/discover</c> and one that forces the legacy <c>initialize</c> handshake all connect, see the same tools and read
/// the same server instructions (the owner's text of decision D7); the server advertises tools and resources and no prompts.
/// </summary>
[TestFixture]
public class McpProtocolSmokeTests
{
    private const string ToolName = "list_people";

    private McpPipelineTestHost _host = null!;

    [SetUp]
    public async Task SetUp()
    {
        IAssistantSkill[] skills =
        [
            new ConfigurableAssistantSkill(ToolName, McpExposure.Read, (_, _) => Task.FromResult(SkillResult.Ok(new { }))),
            new ConfigurableActionSkill("action_skill"),
        ];
        _host = await McpPipelineTestHost.StartAsync(skills: skills);
        _host.Settings.Enabled = true;
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [TestCase(McpPipelineTestHost.ModernProtocolVersion)]
    [TestCase(McpPipelineTestHost.LegacyProtocolVersion)]
    [TestCase(null)]
    public async Task Each_client_sees_the_same_tools_instructions_and_capabilities(string? version)
    {
        await using var client = await _host.ConnectAsync(_host.Tokens.Add(_host.NowUtc).PlainKey, version);

        var tools = await client.ListToolsAsync();

        tools.Select(tool => tool.Name).ShouldBe([ToolName]);
        client.ServerInstructions.ShouldBe(McpServerTexts.Instructions);
        client.ServerInfo.Name.ShouldBe("klacks-distill");
        client.ServerCapabilities.Tools.ShouldNotBeNull();
        client.ServerCapabilities.Resources.ShouldNotBeNull();
        client.ServerCapabilities.Prompts.ShouldBeNull();
    }

    [Test]
    public void The_instructions_name_the_placeholders_void_them_after_a_renewal_or_a_pause_and_say_nothing_about_proposals()
    {
        McpServerTexts.Instructions.ShouldContain("NAME-0001");
        McpServerTexts.Instructions.ShouldContain("renewed, or after a pause of hours, every placeholder from earlier answers is void");
        McpServerTexts.Instructions.ToLowerInvariant().ShouldNotContain("propos");
    }
}
