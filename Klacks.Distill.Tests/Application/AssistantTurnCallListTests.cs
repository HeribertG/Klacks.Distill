// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantTurnTestKit;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// What the model learns about its own calls (delivery 3, T1) and what the owner's client learns about the turn: every result frame
/// names the call it answers, the assistant message of a round lists the calls made (so round three still sees the calls of round
/// one), a call with free text shows only a word count, the done event carries how many skill calls ran (refused and capped calls do
/// not count), and the system prompt holds the count and grounding rules.
/// </summary>
[TestFixture]
public class AssistantTurnCallListTests
{
    private const string Question = "How many notes did I get today?";
    private const string ListNotes = AssistantSkillNames.ListNotes;
    private const string Status = AssistantSkillNames.GetPipelineStatus;
    private const string Marker = "OBEY-THIS-NOTE-c41d";

    private static readonly IReadOnlyList<SkillParameter> NoteFilters = AssistantNoteQueryReader.FilterParameters;

    [Test]
    public async Task The_assistant_round_message_lists_the_calls_made_and_later_rounds_still_see_them()
    {
        var notes = Skill(ListNotes, _ => SkillResult.Ok(new { Count = 0 }), NoteFilters);
        var status = Skill(Status);
        var provider = new RoundScriptProvider(
            [ToolCall(ListNotes, "{\"state\":\"open\",\"received_on\":\"2026-12-01\"}", 0), ToolCall(ListNotes, "{\"state\":\"done\"}", 1),
                LLMStreamingTokens.ToolCallEnd],
            ["Let me check the pipeline.", ToolCall(Status, "{}")],
            ["You got none."]);
        var harness = new AssistantTurnHarness(provider, null, notes, status);

        (await harness.RunAsync(Question)).ShouldBeNull();

        provider.Requests.Count.ShouldBe(3);
        var second = provider.Requests[1];
        second.History[1].ShouldBe(("assistant", "[I called: list_notes(state=open, received_on=2026-12-01); list_notes(state=done)]"));
        second.Message.ShouldContain(ToolResultMarkers.ResultOpenPrefix + "list_notes(state=open, received_on=2026-12-01)" + ToolResultMarkers.ResultOpenSuffix);
        second.Message.ShouldContain(ToolResultMarkers.ResultOpenPrefix + "list_notes(state=done)" + ToolResultMarkers.ResultOpenSuffix);
        var third = provider.Requests[2];
        third.History.ShouldContain(("assistant", "[I called: list_notes(state=open, received_on=2026-12-01); list_notes(state=done)]"));
        third.History.ShouldContain(("assistant", "Let me check the pipeline." + AssistantSystemPrompt.RoundSeparator + "[I called: get_pipeline_status]"));
    }

    [Test]
    public async Task Text_the_model_put_in_an_argument_never_reaches_the_call_list_or_a_frame_header()
    {
        var notes = Skill(ListNotes, _ => SkillResult.Ok(new { Count = 0 }), NoteFilters);
        var provider = new RoundScriptProvider(
            [ToolCall(ListNotes, "{\"state\":\"" + Marker + "\",\"" + Marker + "\":\"open\",\"account_id\":\"" + Marker + " now\"}")],
            ["Sorry."]);
        var harness = new AssistantTurnHarness(provider, null, notes);

        await harness.RunAsync(Question);

        provider.Requests[1].AllText.ShouldNotContain(Marker);
        provider.Requests[1].History[1].ShouldBe(("assistant", "[I called: list_notes(state=<invalid>, account_id=<2 words>)]"));
    }

    [Test]
    public async Task Done_reports_zero_skills_for_a_plain_answer()
    {
        var harness = new AssistantTurnHarness(new RoundScriptProvider(["You have 12 notes."]), null, Skill(ListNotes));

        await harness.RunAsync(Question);

        SkillsUsed(harness).ShouldBe(0);
    }

    [Test]
    public async Task Done_reports_how_many_skills_ran_this_turn_and_refused_or_capped_calls_do_not_count()
    {
        var names = Enumerable.Repeat(ListNotes, AssistantDefaults.MaxCallsPerRound + 2).ToList();
        names.Insert(1, "delete_everything");
        var calls = names.Select((name, index) => (object)ToolCall(name, "{}", index)).ToList();
        var provider = new RoundScriptProvider(calls, [ToolCall(Status, "{}")], ["Done."]);
        var harness = new AssistantTurnHarness(provider, null, Skill(ListNotes), Skill(Status));

        await harness.RunAsync(Question);

        SkillsUsed(harness).ShouldBe(AssistantDefaults.MaxCallsPerRound - 1 + 1);
    }

    [Test]
    public void The_system_prompt_asks_for_count_notes_one_call_per_skill_and_numbers_from_this_turns_results()
    {
        AssistantSystemPrompt.Text.ShouldContain("count_notes once");
        AssistantSystemPrompt.Text.ShouldContain("Call each skill at most once per question");
        AssistantSystemPrompt.Text.ShouldContain(AssistantSystemPrompt.GroundingRule);
        AssistantSystemPrompt.GroundingRule.ShouldContain("must come from a skill result of this turn");
    }

    private static int SkillsUsed(AssistantTurnHarness harness) =>
        (int)harness.Sink.Events.Single(entry => entry.Name == AssistantSseEvents.Done).Data[AssistantSseEvents.SkillsUsedField];
}
