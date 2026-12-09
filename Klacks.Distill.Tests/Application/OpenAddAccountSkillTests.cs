// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open_add_account skill takes one exact kind of the channel catalogue, refuses any other value, a kind that cannot be connected
/// here and a second call in the same turn, records the kind for the turn and nothing else, and is read-only and hidden from MCP.
/// </summary>
[TestFixture]
public class OpenAddAccountSkillTests
{
    private IChannelAvailabilityReader _availability = null!;
    private AssistantNavigationTurnState _navigation = null!;

    [SetUp]
    public void SetUp()
    {
        _availability = TelegramAvailableAndWhatsAppNot();
        _navigation = new AssistantNavigationTurnState();
    }

    [Test]
    public async Task An_available_kind_is_requested_once_per_turn()
    {
        var skill = new OpenAddAccountSkill(_availability, _navigation);

        var first = await skill.ExecuteAsync(Call((AssistantSkillParameterNames.Kind, "Telegram")), CancellationToken.None);
        var second = await skill.ExecuteAsync(Call((AssistantSkillParameterNames.Kind, "Telegram")), CancellationToken.None);

        first.Success.ShouldBeTrue();
        first.IsDistillAuthored.ShouldBeTrue();
        first.ContainsExternalContent.ShouldBeFalse();
        first.Data.ShouldBeOfType<AssistantNavigationResult>().Kind.ShouldBe(SourceKind.Telegram);
        MemberNames(first).ShouldBe(["Kind", "Note"], ignoreOrder: true);
        second.Success.ShouldBeFalse();
        second.ErrorCode.ShouldBe(AssistantSkillErrors.OneNavigationPerTurn);
        _navigation.TakePending().ShouldBe(AssistantNavigationRequest.AddAccount(SourceKind.Telegram));
        _navigation.TakePending().ShouldBeNull();
    }

    [Test]
    public async Task An_unavailable_kind_is_refused_and_nothing_is_requested()
    {
        var result = await new OpenAddAccountSkill(_availability, _navigation)
            .ExecuteAsync(Call((AssistantSkillParameterNames.Kind, "WhatsApp")), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.ChannelUnavailable);
        _navigation.TakePending().ShouldBeNull();
    }

    [TestCase("Fax")]
    [TestCase("7")]
    [TestCase("Imap,Slack")]
    [TestCase("telegram")]
    [TestCase(" Telegram")]
    [TestCase("")]
    [TestCase(null)]
    public async Task A_value_that_is_no_kind_is_refused(string? value)
    {
        var result = await new OpenAddAccountSkill(_availability, _navigation)
            .ExecuteAsync(Call((AssistantSkillParameterNames.Kind, value)), CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        _navigation.TakePending().ShouldBeNull();
        await _availability.DidNotReceive().ReadAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public void The_skill_offers_exactly_the_catalogue_kinds_changes_no_data_and_is_hidden_from_mcp()
    {
        var skill = new OpenAddAccountSkill(_availability, _navigation);

        skill.Name.ShouldBe("open_add_account");
        var parameter = skill.Parameters.Single();
        parameter.Name.ShouldBe(AssistantSkillParameterNames.Kind);
        parameter.Required.ShouldBeTrue();
        parameter.Type.ShouldBe(SkillParameterType.Enum);
        parameter.EnumValues.ShouldBe(ChannelCatalogue.Entries.Select(entry => entry.Kind.ToString()));
        skill.IsReadOnly.ShouldBeTrue();
        skill.McpExposure.ShouldBe(McpExposure.Hidden);
    }

    private static IChannelAvailabilityReader TelegramAvailableAndWhatsAppNot()
    {
        var reader = Substitute.For<IChannelAvailabilityReader>();
        reader.ReadAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<SourceKind, ChannelAvailability>
        {
            [SourceKind.Telegram] = new(true, null, null),
            [SourceKind.WhatsApp] = new(false, ChannelUnavailableReason.HelperMissing, null),
        });
        return reader;
    }
}
