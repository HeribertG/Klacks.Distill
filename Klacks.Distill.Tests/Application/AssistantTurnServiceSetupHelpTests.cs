// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The turn as setup help (the free AI steps in where a playbook ends): only with a pending fallback, with read and navigation skills
/// only, with Distill's brief in the volatile prompt and counted once; without a model the fallback stays pending; an action skill
/// the model calls anyway does not run, and a setup-help turn confirms no open action. A typed question during a run stays a normal
/// turn.
/// </summary>
[TestFixture]
public class AssistantTurnServiceSetupHelpTests
{
    private const string Gmail = "mail-gmail";
    private const string UnexplainedError = "Something.New";
    private const string ActionSkillName = "do_one";
    private const string SwitchAiOff = "{\"tokens\":0}";
    private const string SetupLine = "Setup state: connected channels: none.";

    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private static SetupPlaybookRun StuckRun()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(UnexplainedError, explained: false);
        return run;
    }

    private static GetSetupPlaybookSkill PlaybookSkill() => new(
        new SetupPlaybookRunReader(new SetupPlaybookRunStore(TimeProvider.System), Catalogue, Options.Create(new MicrosoftSignInOptions())),
        Catalogue);

    private static AssistantTurnHarness HarnessWithOneReadAndOneActionSkill(RoundScriptProvider provider) =>
        new(provider, null, PlaybookSkill(), new ConfigurableActionSkill(ActionSkillName));

    private static AssistantTurnHarness HarnessWithARealAction(RoundScriptProvider provider, ActionTestWorld world) =>
        new(provider, null, PlaybookSkill(), new SetDailyTokenLimitSkill(world.Proposer())) { Actions = world };

    [Test]
    public async Task A_normal_turn_carries_the_setup_line_in_every_round_and_never_stores_it()
    {
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.GetSetupPlaybook, "{}")], ["Next: the channels."]);
        var harness = HarnessWithOneReadAndOneActionSkill(provider);
        harness.SetupState.ReadLineAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>(SetupLine));

        (await harness.RunAsync("weiter")).ShouldBeNull();

        provider.Requests.Count.ShouldBe(2);
        provider.Requests.ShouldAllBe(request => request.VolatileSystemPrompt!.EndsWith(AssistantSystemPrompt.TurnContextSeparator + SetupLine));
        harness.History.Stored.ShouldAllBe(message => !message.Content.Contains(SetupLine));
        await harness.SetupState.Received(1).ReadLineAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_setup_line_that_cannot_be_read_leaves_the_turn_answered_without_it()
    {
        var provider = new RoundScriptProvider(["Next: the channels."]);
        var harness = HarnessWithOneReadAndOneActionSkill(provider);
        harness.SetupState.ReadLineAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<string?>(new InvalidOperationException("db down")));

        (await harness.RunAsync("weiter")).ShouldBeNull();

        provider.Requests.ShouldHaveSingleItem().VolatileSystemPrompt.ShouldBe("Today's date: 2026-12-01.");
        harness.Sink.Names[^1].ShouldBe(AssistantSseEvents.Done);
        harness.Logs.Entries.ShouldContain(entry => entry.Message.Contains(nameof(InvalidOperationException)) && !entry.Message.Contains("db down"));
    }

    [Test]
    public async Task A_setup_help_turn_carries_its_brief_and_not_the_setup_line()
    {
        var provider = new RoundScriptProvider(["Here is what to do."]);
        var harness = HarnessWithOneReadAndOneActionSkill(provider);
        harness.SetupState.ReadLineAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>(SetupLine));
        harness.SetupRuns.Start(StuckRun());

        (await harness.AskSetupHelpAsync()).ShouldBeNull();

        provider.Requests.ShouldHaveSingleItem().VolatileSystemPrompt!.ShouldNotContain(SetupLine);
    }

    [Test]
    public async Task Without_a_model_a_setup_help_turn_is_refused_as_no_model_and_the_trigger_stays_pending()
    {
        var provider = new RoundScriptProvider(["x"]);
        var harness = new AssistantTurnHarness(provider);
        harness.NoModel();
        harness.SetupRuns.Start(StuckRun());

        var code = await harness.AskSetupHelpAsync();

        code.ShouldBe(AssistantErrorCode.NoModel);
        provider.Requests.ShouldBeEmpty();
        harness.SetupRuns.Read(run => run!.PendingFallback).ShouldBe(SetupFallbackReason.MissingExplanation);
        harness.FallbackUses.Calls.ShouldBeEmpty();
        harness.Gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public async Task A_setup_help_turn_offers_no_action_skill_carries_the_brief_and_is_counted_once()
    {
        var provider = new RoundScriptProvider(["Here is what to do."]);
        var harness = HarnessWithOneReadAndOneActionSkill(provider);
        harness.SetupRuns.Start(StuckRun());

        var code = await harness.AskSetupHelpAsync();

        code.ShouldBeNull();
        var request = provider.Requests.ShouldHaveSingleItem();
        request.FunctionNames.ShouldBe([AssistantSkillNames.GetSetupPlaybook]);
        request.VolatileSystemPrompt.ShouldNotBeNull();
        request.VolatileSystemPrompt.ShouldContain(Gmail);
        request.VolatileSystemPrompt.ShouldContain(UnexplainedError);
        request.SystemPrompt.ShouldBe(AssistantSystemPrompt.Text);
        request.Message.ShouldNotContain(Gmail);
        harness.SetupRuns.Read(run => run!.PendingFallback).ShouldBeNull();
        harness.FallbackUses.Calls.ShouldBe([(SourceKind.Imap, Gmail, UnexplainedError, SetupFallbackReason.MissingExplanation)]);
    }

    [Test]
    public async Task The_brief_goes_with_every_round_of_a_setup_help_turn_and_is_never_stored()
    {
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.GetSetupPlaybook, "{}")], ["Here is what to do."]);
        var harness = HarnessWithOneReadAndOneActionSkill(provider);
        harness.SetupRuns.Start(StuckRun());

        (await harness.AskSetupHelpAsync()).ShouldBeNull();

        provider.Requests.Count.ShouldBe(2);
        provider.Requests.ShouldAllBe(request => request.VolatileSystemPrompt!.Contains(UnexplainedError));
        provider.Requests.ShouldAllBe(request => !request.FunctionNames.Contains(ActionSkillName));
        harness.History.Stored.ShouldAllBe(message => !message.Content.Contains(UnexplainedError) && !message.Content.Contains(Gmail));
        harness.FallbackUses.Calls.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_setup_help_turn_without_a_trigger_is_an_invalid_request_and_calls_no_model()
    {
        var provider = new RoundScriptProvider(["x"]);
        var harness = new AssistantTurnHarness(provider);

        var code = await harness.AskSetupHelpAsync();

        code.ShouldBe(AssistantErrorCode.InvalidRequest);
        provider.Requests.ShouldBeEmpty();
        harness.Sink.Began.ShouldBeFalse();
        harness.Gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public async Task An_action_skill_the_model_calls_anyway_in_a_setup_help_turn_neither_runs_nor_opens_a_card()
    {
        var world = new ActionTestWorld();
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.SetDailyTokenLimit, SwitchAiOff)], ["I cannot change that here."]);
        var harness = HarnessWithARealAction(provider, world);
        harness.SetupRuns.Start(StuckRun());

        (await harness.AskSetupHelpAsync()).ShouldBeNull();

        world.Store.Current().ShouldBeNull();
        world.Commands.ShouldBeEmpty();
        world.Audit.Entries.ShouldBeEmpty();
        harness.Sink.Names.ShouldNotContain(AssistantSseEvents.ActionProposed);
        harness.Sink.Names.ShouldNotContain(AssistantSseEvents.ActionResult);
        harness.Sink.Names.ShouldNotContain(AssistantSseEvents.FunctionCall);
        provider.Requests.Count.ShouldBe(2);
    }

    [Test]
    public async Task The_same_call_in_a_normal_turn_opens_the_card()
    {
        var world = new ActionTestWorld();
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.SetDailyTokenLimit, SwitchAiOff)], ["unused"]);
        var harness = HarnessWithARealAction(provider, world);
        harness.SetupRuns.Start(StuckRun());

        await harness.RunAsync("Switch the AI off");

        world.Store.Current().ShouldNotBeNull();
    }

    [Test]
    public async Task A_setup_help_turn_never_confirms_an_open_action_even_with_its_id_and_a_yes()
    {
        var world = new ActionTestWorld();
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.SetDailyTokenLimit, SwitchAiOff)], ["Here is what to do."]);
        var harness = HarnessWithARealAction(provider, world);
        await harness.RunAsync("Switch the AI off");
        var pending = world.Store.Current()!.Id;
        harness.SetupRuns.Start(StuckRun());

        (await harness.AskSetupHelpAsync(pending, "yes")).ShouldBeNull();

        world.Commands.ShouldBeEmpty();
        world.Audit.Entries.ShouldBeEmpty();
        world.SettingRow!.DailyTokenBudget.ShouldBe(40_000);
        provider.Requests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_refused_setup_help_turn_leaves_the_open_action_card_open()
    {
        var world = new ActionTestWorld();
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.SetDailyTokenLimit, SwitchAiOff)], ["unused"]);
        var harness = HarnessWithARealAction(provider, world);
        await harness.RunAsync("Switch the AI off");
        var pending = world.Store.Current()!.Id;

        var code = await harness.AskSetupHelpAsync();

        code.ShouldBe(AssistantErrorCode.InvalidRequest);
        world.Store.Current()!.Id.ShouldBe(pending);
        harness.Gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public async Task A_turn_without_a_usable_model_leaves_the_open_action_card_open()
    {
        var world = new ActionTestWorld();
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.SetDailyTokenLimit, SwitchAiOff)], ["unused"]);
        var harness = HarnessWithARealAction(provider, world);
        await harness.RunAsync("Switch the AI off");
        var pending = world.Store.Current()!.Id;
        harness.SetupRuns.Start(StuckRun());
        harness.NoModel();

        (await harness.AskSetupHelpAsync()).ShouldBe(AssistantErrorCode.NoModel);
        (await harness.RunAsync("And now?")).ShouldBe(AssistantErrorCode.NoModel);

        world.Store.Current()!.Id.ShouldBe(pending);
    }

    [Test]
    public async Task A_setup_help_turn_that_fails_at_the_provider_has_used_the_trigger_and_is_counted_once()
    {
        var provider = new RoundScriptProvider([new InvalidOperationException("provider down")]);
        var harness = new AssistantTurnHarness(provider);
        harness.SetupRuns.Start(StuckRun());

        (await harness.AskSetupHelpAsync()).ShouldBeNull();

        harness.Sink.ErrorCode.ShouldBe(nameof(AssistantErrorCode.ProviderFailed));
        harness.SetupRuns.Read(run => run!.PendingFallback).ShouldBeNull();
        harness.FallbackUses.Calls.Count.ShouldBe(1);
        (await harness.AskSetupHelpAsync()).ShouldBe(AssistantErrorCode.InvalidRequest);
    }

    [Test]
    public async Task A_typed_question_during_a_run_keeps_every_skill_has_no_brief_and_leaves_the_trigger()
    {
        var provider = new RoundScriptProvider(["x"]);
        var harness = HarnessWithOneReadAndOneActionSkill(provider);
        harness.SetupRuns.Start(StuckRun());

        await harness.RunAsync("What is an app password?");

        var request = provider.Requests.ShouldHaveSingleItem();
        request.FunctionNames.ShouldBe([AssistantSkillNames.GetSetupPlaybook, ActionSkillName], ignoreOrder: true);
        request.VolatileSystemPrompt!.ShouldNotContain(Gmail);
        harness.SetupRuns.Read(run => run!.PendingFallback).ShouldBe(SetupFallbackReason.MissingExplanation);
        harness.FallbackUses.Calls.ShouldBe([(SourceKind.Imap, Gmail, UnexplainedError, SetupFallbackReason.Question)]);
    }

    [Test]
    public async Task A_confirmation_during_a_run_is_not_counted_as_a_question()
    {
        var world = new ActionTestWorld();
        var provider = new RoundScriptProvider([ToolCall(AssistantSkillNames.SetDailyTokenLimit, SwitchAiOff)], ["unused"]);
        var harness = HarnessWithARealAction(provider, world);
        harness.SetupRuns.Start(StuckRun());
        await harness.RunAsync("Switch the AI off");
        var pending = world.Store.Current()!.Id;
        harness.FallbackUses.Calls.Clear();

        await harness.RunAsync("yes", pending);

        harness.FallbackUses.Calls.ShouldBeEmpty();
        world.SettingRow!.DailyTokenBudget.ShouldBe(0);
    }
}
