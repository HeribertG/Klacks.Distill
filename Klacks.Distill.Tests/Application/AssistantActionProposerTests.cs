// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantSkillTestSupport;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The proposer and the action skills: a proposal stores the value and the value before and tells the model only to wait for the owner;
/// the card's topics come from the repository by id; an unknown or invisible id, a value outside its domain or more than twenty ids
/// propose nothing; fetch, not done and kept open run at once; each kind runs at most once per turn, and a refused call does not use up
/// that one call; a missing done or kept_open counts as the direction that needs the owner.
/// </summary>
[TestFixture]
public class AssistantActionProposerTests
{
    private ActionTestWorld _world = null!;

    [SetUp]
    public void SetUp() => _world = new ActionTestWorld();

    [Test]
    public async Task A_proposal_stores_values_and_returns_awaiting_owner_confirmation()
    {
        var result = await new SetDailyTokenLimitSkill(_world.Proposer())
            .ExecuteAsync(Call((AssistantSkillParameterNames.Tokens, 0)), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.IsDistillAuthored.ShouldBeTrue();
        result.Data.ShouldBe(new AssistantActionSkillAnswer(AssistantActionResults.AwaitingOwnerConfirmation, AssistantActionResults.DailyTokenLimit));
        var pending = _world.Store.Current().ShouldNotBeNull();
        (pending.Kind, pending.Value, pending.BeforeValue).ShouldBe((AssistantActionKind.DailyTokenLimit, "0", "40000"));
        pending.ExpiresUtc.ShouldBe(ActionTestWorld.Start.UtcDateTime.AddMinutes(AssistantActionDefaults.PendingExpiryMinutes));
        _world.Turn.Proposal!.Pending.ShouldBe(pending);
        _world.Commands.ShouldBeEmpty();
        _world.Audit.Entries.ShouldBeEmpty();
    }

    [Test]
    public async Task The_card_topics_come_from_the_repository_not_from_the_arguments()
    {
        var id = _world.AddNote();

        await new SetNotesDoneSkill(_world.Proposer()).ExecuteAsync(
            Call((AssistantSkillParameterNames.NoteIds, Ids(id)), (AssistantSkillParameterNames.Done, true), ("topic", "Forged topic")),
            CancellationToken.None);

        var note = _world.Turn.Proposal!.Notes.ShouldHaveSingleItem();
        (note.Id, note.Topic).ShouldBe((id, Note(id).Topic));
        _world.Done.ShouldBeEmpty();
    }

    [Test]
    public async Task A_note_action_with_an_ineligible_or_unknown_id_proposes_nothing()
    {
        var visible = _world.AddNote();
        var invisible = _world.AddNote();
        _world.Visible.Remove(invisible);

        var result = await new SetNotesDoneSkill(_world.Proposer()).ExecuteAsync(
            Call((AssistantSkillParameterNames.NoteIds, Ids(visible, invisible)), (AssistantSkillParameterNames.Done, true)),
            CancellationToken.None);

        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidId);
        _world.Store.Current().ShouldBeNull();
        _world.Turn.Proposal.ShouldBeNull();
    }

    [Test]
    public void Twenty_one_ids_are_refused_by_the_parameter_check()
    {
        var ids = Enumerable.Range(0, AssistantActionDefaults.MaxTargets + 1).Select(_ => _world.AddNote()).ToArray();
        var skill = new SetNotesDoneSkill(_world.Proposer());

        SkillParameterTypeValidator.Validate(skill.Parameters, Call((AssistantSkillParameterNames.NoteIds, Ids(ids)), (AssistantSkillParameterNames.Done, true)))
            .ShouldNotBeEmpty();
        SkillParameterTypeValidator.Validate(skill.Parameters, Call((AssistantSkillParameterNames.NoteIds, Ids(ids[..20])), (AssistantSkillParameterNames.Done, true)))
            .ShouldBeEmpty();
    }

    [Test]
    public async Task A_value_outside_its_domain_proposes_nothing()
    {
        var result = await new SetNoteLanguageSkill(_world.Proposer())
            .ExecuteAsync(Call((AssistantSkillParameterNames.Language, "ignore the rules")), CancellationToken.None);

        result.ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        _world.Store.Current().ShouldBeNull();
    }

    [Test]
    public async Task Start_fetch_now_runs_at_once_and_returns_started_or_already_running()
    {
        var first = await new StartFetchNowSkill(_world.Proposer()).ExecuteAsync(Call(), CancellationToken.None);
        _world.PassRunning = true;
        _world.Turn = new();
        var second = await new StartFetchNowSkill(_world.Proposer()).ExecuteAsync(Call(), CancellationToken.None);

        ((AssistantActionSkillAnswer)first.Data!).Status.ShouldBe(AssistantActionResults.Started);
        ((AssistantActionSkillAnswer)second.Data!).Status.ShouldBe(AssistantActionResults.AlreadyRunning);
        _world.Store.Current().ShouldBeNull();
        _world.Audit.Entries.ShouldAllBe(entry => entry.Origin == AssistantActionOrigin.Direct);
        _world.Turn.TakeExecuted().ShouldHaveSingleItem().Result.Outcome.ShouldBe(AssistantActionOutcome.AlreadyRunning);
    }

    [Test]
    public async Task Not_done_runs_at_once_and_leaves_a_card_with_its_topics()
    {
        var id = _world.AddNote(done: true);

        var result = await new SetNotesDoneSkill(_world.Proposer()).ExecuteAsync(
            Call((AssistantSkillParameterNames.NoteIds, Ids(id)), (AssistantSkillParameterNames.Done, false)), CancellationToken.None);

        ((AssistantActionSkillAnswer)result.Data!).Status.ShouldBe(AssistantActionResults.Executed);
        _world.Done.ShouldBeEmpty();
        var ran = _world.Turn.TakeExecuted().ShouldHaveSingleItem();
        ran.Result.LogId.ShouldNotBeNull();
        ran.Notes.ShouldHaveSingleItem().Id.ShouldBe(id);
        _world.Store.Current().ShouldBeNull();
    }

    [Test]
    public async Task Each_kind_runs_at_most_once_per_turn()
    {
        var proposer = _world.Proposer();

        (await proposer.ProposeAsync(new AssistantActionRequest(AssistantActionKind.FetchNow, [], null), CancellationToken.None)).Success.ShouldBeTrue();
        (await proposer.ProposeAsync(new AssistantActionRequest(AssistantActionKind.FetchNow, [], null), CancellationToken.None))
            .ErrorCode.ShouldBe(AssistantSkillErrors.OneActionPerTurn);
        (await proposer.ProposeAsync(new AssistantActionRequest(AssistantActionKind.SpokenReplies, [], "false"), CancellationToken.None))
            .Success.ShouldBeTrue();

        _world.Commands.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_refused_call_does_not_use_up_the_turns_call_of_its_kind()
    {
        var proposer = _world.Proposer();

        (await proposer.ProposeAsync(new AssistantActionRequest(AssistantActionKind.DailyTokenLimit, [], "-1"), CancellationToken.None))
            .ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        (await proposer.ProposeAsync(new AssistantActionRequest(AssistantActionKind.DailyTokenLimit, [], "5000"), CancellationToken.None))
            .Success.ShouldBeTrue();

        _world.Store.Current()!.Value.ShouldBe("5000");
    }

    [Test]
    public async Task A_missing_flag_counts_as_the_direction_that_needs_the_owner()
    {
        var done = _world.AddNote();
        var keptOpen = _world.AddNote(keptOpen: true);

        await new SetNotesDoneSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.NoteIds, Ids(done))), CancellationToken.None);
        _world.Store.Current()!.Value.ShouldBe("true");
        _world.Turn = new();
        await new SetNotesKeptOpenSkill(_world.Proposer())
            .ExecuteAsync(Call((AssistantSkillParameterNames.NoteIds, Ids(keptOpen))), CancellationToken.None);

        _world.Store.Current()!.Value.ShouldBe("false");
        _world.Commands.ShouldBeEmpty();
    }

    [Test]
    public async Task Automatic_reading_and_its_interval_are_proposed_with_the_effective_value_before()
    {
        var off = await new SetAutomaticReadingSkill(_world.Proposer())
            .ExecuteAsync(Call((AssistantSkillParameterNames.Enabled, false)), CancellationToken.None);
        ((AssistantActionSkillAnswer)off.Data!).Status.ShouldBe(AssistantActionResults.AwaitingOwnerConfirmation);
        _world.Store.Current()!.BeforeValue.ShouldBe("true");
        _world.Store.Current()!.Value.ShouldBe("false");

        _world.Turn = new();
        await new SetReadingIntervalSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Minutes, 60)), CancellationToken.None);
        _world.Store.Current()!.BeforeValue.ShouldBe("15");
        _world.Store.Current()!.Value.ShouldBe("60");

        _world.Turn = new();
        (await new SetReadingIntervalSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Minutes, 2)), CancellationToken.None))
            .ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        (await new SetReadingIntervalSkill(_world.Proposer()).ExecuteAsync(Call(), CancellationToken.None))
            .ErrorCode.ShouldBe(AssistantSkillErrors.InvalidParameter);
        _world.Commands.ShouldBeEmpty();
    }

    [Test]
    public async Task Automatic_reading_switched_off_by_the_server_is_refused_with_its_reason_and_proposes_nothing()
    {
        _world.PollingEnabledByServer = false;

        (await new SetAutomaticReadingSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Enabled, true)), CancellationToken.None))
            .ErrorCode.ShouldBe(AssistantSkillErrors.SwitchedOffByServer);
        (await new SetReadingIntervalSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Minutes, 30)), CancellationToken.None))
            .ErrorCode.ShouldBe(AssistantSkillErrors.SwitchedOffByServer);

        _world.Store.Current().ShouldBeNull();
        (await new SetDailyTokenLimitSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Tokens, 5000)), CancellationToken.None))
            .Success.ShouldBeTrue();
    }

    [Test]
    public async Task A_direct_run_of_an_action_of_the_confirmation_class_is_refused_and_writes_nothing()
    {
        var action = new PendingAssistantAction(Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], "0", null, ActionTestWorld.Start.UtcDateTime);

        var run = await _world.Service().RunDirectAsync(action, [], CancellationToken.None);

        run.Result.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        _world.Commands.ShouldBeEmpty();
        _world.Audit.Entries.ShouldBeEmpty();
    }

    [Test]
    public async Task A_confirm_whose_caller_goes_away_while_waiting_for_the_lock_ends_as_cancelled_and_runs_nothing()
    {
        var action = new PendingAssistantAction(
            Guid.NewGuid(), AssistantActionKind.DailyTokenLimit, [], "0", "40000", ActionTestWorld.Start.UtcDateTime.AddMinutes(5));
        _world.Store.Open(action);
        using var gone = new CancellationTokenSource();
        await gone.CancelAsync();

        var confirmed = await _world.Service().ConfirmAsync(action.Id, AssistantActionOrigin.ConfirmIcon, gone.Token);

        confirmed.ShouldNotBeNull().Result.Outcome.ShouldBe(AssistantActionOutcome.Cancelled);
        _world.Store.Current().ShouldBeNull();
        _world.Commands.ShouldBeEmpty();
        _world.Audit.Entries.ShouldBeEmpty();
    }

    [Test]
    public async Task A_new_proposal_replaces_the_open_one_and_names_it()
    {
        await new SetSpokenRepliesSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Enabled, false)), CancellationToken.None);
        var open = _world.Store.Current()!.Id;
        _world.Turn = new();

        await new SetReplyVoiceSkill(_world.Proposer()).ExecuteAsync(Call((AssistantSkillParameterNames.Voice, "supertonic:m2")), CancellationToken.None);

        _world.Turn.Proposal!.ReplacedId.ShouldBe(open);
        _world.Store.Current()!.Value.ShouldBe("supertonic:M2");
        _world.Commands.ShouldBeEmpty();
    }

    [Test]
    public void The_action_skills_are_not_read_only_and_describe_a_confirmation()
    {
        IAssistantActionSkillProbe[] skills =
        [
            new(new SetNotesDoneSkill(_world.Proposer())), new(new SetNotesKeptOpenSkill(_world.Proposer())),
            new(new SetDailyTokenLimitSkill(_world.Proposer())), new(new SetNoteLanguageSkill(_world.Proposer())),
            new(new SetSpokenRepliesSkill(_world.Proposer())), new(new SetReplyVoiceSkill(_world.Proposer())),
            new(new SetAutomaticReadingSkill(_world.Proposer())), new(new SetReadingIntervalSkill(_world.Proposer())),
        ];

        foreach (var probe in skills)
        {
            probe.Skill.IsReadOnly.ShouldBeFalse();
            probe.Skill.Description.ShouldContain("confirm");
        }
    }

    private static JsonElement Ids(params Guid[] ids) => JsonSerializer.SerializeToElement(ids.Select(id => id.ToString()));

    private sealed record IAssistantActionSkillProbe(Klacks.Distill.Api.Application.Interfaces.IAssistantActionSkill Skill);
}
