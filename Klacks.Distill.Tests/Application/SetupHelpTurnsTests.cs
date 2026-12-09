// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What a turn of the assistant does with the run of a setup playbook before the model is asked: a setup-help turn takes the pending
/// fallback (once), gets a brief written by Distill and is counted with the reason of the fallback; without a pending fallback it is
/// refused; a typed question during a run is a normal turn counted as a question; a failing counter stops nothing.
/// </summary>
[TestFixture]
public class SetupHelpTurnsTests
{
    private const string Gmail = "mail-gmail";
    private const string UnexplainedError = "Something.New";

    private static readonly SetupPlaybookCatalogue Catalogue = new();

    private SetupPlaybookRunStore _store = null!;
    private RecordingFallbackUses _uses = null!;
    private SetupHelpTurns _turns = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new SetupPlaybookRunStore(TimeProvider.System);
        _uses = new RecordingFallbackUses();
        _turns = new SetupHelpTurns(
            _store, _uses, new MovableClock(new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc)), NullLogger<SetupHelpTurns>.Instance);
    }

    [Test]
    public async Task Without_a_pending_trigger_a_setup_help_turn_is_refused_and_nothing_is_counted()
    {
        _store.Start(new SetupPlaybookRun(Catalogue.Get(Gmail)));

        var preparation = await _turns.PrepareAsync(setupHelp: true, CancellationToken.None);

        preparation.Refused.ShouldBeTrue();
        _uses.Calls.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_a_run_a_setup_help_turn_is_refused()
    {
        (await _turns.PrepareAsync(setupHelp: true, CancellationToken.None)).Refused.ShouldBeTrue();
    }

    [Test]
    public async Task A_pending_trigger_gives_a_brief_is_consumed_and_counted_once()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Signal(SetupSignalKind.AccountSaved);
        run.Fail(UnexplainedError, explained: false);
        _store.Start(run);

        var first = await _turns.PrepareAsync(setupHelp: true, CancellationToken.None);
        var second = await _turns.PrepareAsync(setupHelp: true, CancellationToken.None);

        first.Refused.ShouldBeFalse();
        first.Brief.ShouldNotBeNull();
        first.Brief.ShouldContain(Gmail);
        first.Brief.ShouldContain("check");
        first.Brief.ShouldContain(nameof(SetupFallbackReason.MissingExplanation));
        first.Brief.ShouldContain(UnexplainedError);
        first.Brief.ShouldContain(AssistantSkillNames.GetSetupPlaybook);
        second.Refused.ShouldBeTrue();
        _uses.Calls.ShouldBe([(SourceKind.Imap, Gmail, UnexplainedError, SetupFallbackReason.MissingExplanation)]);
    }

    [Test]
    public async Task A_typed_question_during_a_run_is_a_normal_turn_counted_as_a_question()
    {
        var error = SetupErrorCodes.Of(SourceConnectionTestKind.ServerUnreachable);
        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Fail(error);
        _store.Start(run);

        var preparation = await _turns.PrepareAsync(setupHelp: false, CancellationToken.None);

        preparation.Refused.ShouldBeFalse();
        preparation.Brief.ShouldBeNull();
        _uses.Calls.ShouldBe([(SourceKind.Imap, Gmail, error, SetupFallbackReason.Question)]);
    }

    [Test]
    public async Task A_question_after_the_playbook_finished_is_not_counted()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Finish();
        _store.Start(run);

        var preparation = await _turns.PrepareAsync(setupHelp: false, CancellationToken.None);

        preparation.ShouldBe(SetupHelpPreparation.NormalTurn);
        _uses.Calls.ShouldBeEmpty();
    }

    [Test]
    public void Only_a_setup_help_turn_without_a_pending_trigger_has_nothing_to_take_and_asking_changes_nothing()
    {
        _turns.HasNothingToTake(setupHelp: true).ShouldBeTrue();
        _turns.HasNothingToTake(setupHelp: false).ShouldBeFalse();

        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Signal(SetupSignalKind.AccountSaved);
        _store.Start(run);
        _turns.HasNothingToTake(setupHelp: true).ShouldBeTrue();

        run.Fail(UnexplainedError, explained: false);
        _turns.HasNothingToTake(setupHelp: true).ShouldBeFalse();
        _turns.HasNothingToTake(setupHelp: false).ShouldBeFalse();
        run.PendingFallback.ShouldBe(SetupFallbackReason.MissingExplanation);
    }

    [Test]
    public async Task A_typed_question_leaves_a_pending_trigger_where_it_is()
    {
        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Fail(UnexplainedError, explained: false);
        _store.Start(run);

        await _turns.PrepareAsync(setupHelp: false, CancellationToken.None);

        _store.Read(current => current!.PendingFallback).ShouldBe(SetupFallbackReason.MissingExplanation);
    }

    [Test]
    public async Task A_question_without_an_error_is_counted_with_the_marker_none_and_a_turn_without_a_run_is_not_counted()
    {
        (await _turns.PrepareAsync(setupHelp: false, CancellationToken.None)).Refused.ShouldBeFalse();
        _uses.Calls.ShouldBeEmpty();

        var slack = Catalogue.DefaultOf(SourceKind.Slack);
        _store.Start(new SetupPlaybookRun(slack));
        await _turns.PrepareAsync(setupHelp: false, CancellationToken.None);

        _uses.Calls.ShouldBe([(SourceKind.Slack, slack.Key, SetupHelpBrief.NoError, SetupFallbackReason.Question)]);
    }

    [Test]
    public async Task A_counter_that_fails_does_not_stop_the_turn()
    {
        _uses.Throws = true;
        var run = new SetupPlaybookRun(Catalogue.Get(Gmail));
        run.Fail(UnexplainedError, explained: false);
        _store.Start(run);

        (await _turns.PrepareAsync(setupHelp: true, CancellationToken.None)).Brief.ShouldNotBeNull();
        (await _turns.PrepareAsync(setupHelp: false, CancellationToken.None)).Refused.ShouldBeFalse();
    }

    [Test]
    public void The_brief_names_state_and_error_codes_and_forbids_asking_for_a_credential()
    {
        var brief = SetupHelpBrief.Build(SourceKind.Imap, Gmail, null, SetupFallbackReason.Loop, []);

        brief.ShouldContain(nameof(SourceKind.Imap));
        brief.ShouldContain(nameof(SetupFallbackReason.Loop));
        brief.ShouldContain(SetupHelpBrief.NoError);
        brief.ShouldContain("Never ask for a password, a code or a token");
        brief.ShouldContain("only read skills and the navigation skill");
        brief.ShouldContain("If you are not sure, say so");
    }
}
