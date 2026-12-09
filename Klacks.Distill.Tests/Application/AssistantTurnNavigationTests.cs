// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Navigation;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The turn and the navigation skill: a successful open_add_account sends exactly one navigate event that carries the fixed target and
/// the kind only, after the result of its call; a refused call sends none; the navigation of one turn neither leaks into the next turn
/// nor blocks a navigation there.
/// </summary>
[TestFixture]
public class AssistantTurnNavigationTests
{
    private const string Question = "Hilf mir, Telegram zu verbinden";
    private const string TelegramCall = "{\"kind\":\"Telegram\"}";

    [Test]
    public async Task A_successful_open_add_account_sends_one_navigate_event_with_the_kind_only()
    {
        var harness = Harness(new RoundScriptProvider(
            [ToolCall(AssistantSkillNames.OpenAddAccount, TelegramCall)], ["Der Dialog ist offen."]));

        (await harness.RunAsync(Question)).ShouldBeNull();

        var names = harness.Sink.Names.ToList();
        names.Count(name => name == AssistantSseEvents.Navigate).ShouldBe(1);
        names.IndexOf(AssistantSseEvents.Navigate).ShouldBeGreaterThan(names.IndexOf(AssistantSseEvents.FunctionResult));
        names[^1].ShouldBe(AssistantSseEvents.Done);
        var data = harness.Sink.Events.Single(entry => entry.Name == AssistantSseEvents.Navigate).Data;
        data.Count.ShouldBe(2);
        data[AssistantSseEvents.TargetField].ShouldBe(AssistantSseEvents.AddAccountTarget);
        data[AssistantSseEvents.KindField].ShouldBe(nameof(SourceKind.Telegram));
        AssistantSseEvents.TargetField.ShouldBe("target");
        AssistantSseEvents.AddAccountTarget.ShouldBe("add_account");
        AssistantSseEvents.Navigate.ShouldBe("navigate");
    }

    [Test]
    public async Task A_successful_open_channel_setup_sends_one_navigate_event_with_the_guide_target_only()
    {
        var navigation = new AssistantNavigationTurnState();
        var harness = new AssistantTurnHarness(
            new RoundScriptProvider([ToolCall(AssistantSkillNames.OpenChannelSetup, "{}")], ["Die Kanal-Führung ist offen."]),
            null,
            new OpenChannelSetupSkill(navigation)) { Navigation = navigation };

        (await harness.RunAsync("weiter")).ShouldBeNull();

        var data = harness.Sink.Events.Single(entry => entry.Name == AssistantSseEvents.Navigate).Data;
        data.Count.ShouldBe(1);
        data[AssistantSseEvents.TargetField].ShouldBe(AssistantSseEvents.ChannelSetupTarget);
        AssistantSseEvents.ChannelSetupTarget.ShouldBe("channel_setup");
    }

    [Test]
    public async Task A_refused_open_add_account_sends_no_navigate_event()
    {
        var harness = Harness(new RoundScriptProvider(
            [ToolCall(AssistantSkillNames.OpenAddAccount, "{\"kind\":\"WhatsApp\"}")], ["WhatsApp geht hier nicht."]));

        (await harness.RunAsync(Question)).ShouldBeNull();

        harness.Sink.Names.ShouldContain(AssistantSseEvents.FunctionResult);
        harness.Sink.Names.ShouldNotContain(AssistantSseEvents.Navigate);
    }

    [Test]
    public async Task A_second_open_add_account_in_a_later_round_of_the_same_turn_is_refused()
    {
        var harness = Harness(new RoundScriptProvider(
            [ToolCall(AssistantSkillNames.OpenAddAccount, TelegramCall)],
            [ToolCall(AssistantSkillNames.OpenAddAccount, TelegramCall)],
            ["Der Dialog ist offen."]));

        (await harness.RunAsync(Question)).ShouldBeNull();

        harness.Sink.Names.Count(name => name == AssistantSseEvents.Navigate).ShouldBe(1);
        harness.Sink.Events.Where(entry => entry.Name == AssistantSseEvents.FunctionResult)
            .Select(entry => (bool)entry.Data[AssistantSseEvents.SuccessField])
            .ShouldBe([true, false]);
    }

    [Test]
    public async Task The_navigation_of_one_turn_does_not_leak_into_the_next()
    {
        var harness = Harness(new RoundScriptProvider(
            [ToolCall(AssistantSkillNames.OpenAddAccount, TelegramCall)], ["Offen."],
            ["Nur eine Antwort."],
            [ToolCall(AssistantSkillNames.OpenAddAccount, TelegramCall)], ["Wieder offen."]));
        await harness.RunAsync(Question);
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Navigate);
        harness.Sink.Events.Clear();

        await harness.RunAsync("Danke");

        harness.Sink.Names.ShouldNotContain(AssistantSseEvents.Navigate);
        harness.Sink.Events.Clear();

        await harness.RunAsync(Question);

        harness.Sink.Names.Count(name => name == AssistantSseEvents.Navigate).ShouldBe(1);
    }

    private static AssistantTurnHarness Harness(ILLMProvider provider)
    {
        var navigation = new AssistantNavigationTurnState();
        return new AssistantTurnHarness(provider, null, new OpenAddAccountSkill(Availability(), navigation)) { Navigation = navigation };
    }

    private static IChannelAvailabilityReader Availability()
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
