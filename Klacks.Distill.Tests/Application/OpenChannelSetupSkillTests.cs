// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open_channel_setup skill opens the channel setup guide on the owner's screen: no parameter, one navigation per turn shared with
/// open_add_account, no data changed, read-only and hidden from MCP.
/// </summary>
[TestFixture]
public class OpenChannelSetupSkillTests
{
    [Test]
    public async Task The_guide_is_requested_once_per_turn()
    {
        var navigation = new AssistantNavigationTurnState();
        var skill = new OpenChannelSetupSkill(navigation);

        var first = await skill.ExecuteAsync(Call(), CancellationToken.None);
        var second = await skill.ExecuteAsync(Call(), CancellationToken.None);

        first.Success.ShouldBeTrue();
        first.IsDistillAuthored.ShouldBeTrue();
        first.Data.ShouldBeOfType<AssistantGuideOpenedResult>().Note.ShouldNotBeNullOrWhiteSpace();
        second.Success.ShouldBeFalse();
        second.ErrorCode.ShouldBe(AssistantSkillErrors.OneNavigationPerTurn);
        navigation.TakePending().ShouldBe(AssistantNavigationRequest.ChannelSetup);
        navigation.TakePending().ShouldBeNull();
    }

    [Test]
    public async Task An_add_dialog_already_opened_in_the_turn_refuses_the_guide()
    {
        var navigation = new AssistantNavigationTurnState();
        navigation.TryRequestAddAccount(SourceKind.Telegram).ShouldBeTrue();

        var result = await new OpenChannelSetupSkill(navigation).ExecuteAsync(Call(), CancellationToken.None);

        result.Success.ShouldBeFalse();
        navigation.TakePending().ShouldBe(AssistantNavigationRequest.AddAccount(SourceKind.Telegram));
    }

    [Test]
    public void The_skill_has_no_parameter_changes_no_data_and_is_hidden_from_mcp()
    {
        var skill = new OpenChannelSetupSkill(new AssistantNavigationTurnState());

        skill.Name.ShouldBe("open_channel_setup");
        skill.Parameters.ShouldBeEmpty();
        skill.IsReadOnly.ShouldBeTrue();
        skill.McpExposure.ShouldBe(McpExposure.Hidden);
    }
}
