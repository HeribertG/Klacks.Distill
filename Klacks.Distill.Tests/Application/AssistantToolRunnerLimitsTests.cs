// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantTurnTestKit;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The bounds of one round of skill calls: at most <see cref="AssistantDefaults.MaxCallsPerRound"/> calls run, the rest are answered
/// with a fixed code and neither run, announced nor counted as a forged pseudonym; the results of one round share a character budget
/// (so a mail that talks the model into a dozen reads cannot flood the next request); and an argument nested deeper than the
/// pseudonym walker allows is a code for the model, not a failed turn.
/// </summary>
[TestFixture]
public class AssistantToolRunnerLimitsTests
{
    private const string GetNote = AssistantSkillNames.GetNote;
    private const string SearchNotes = AssistantSkillNames.SearchNotes;
    private const string ListNotes = AssistantSkillNames.ListNotes;
    private const string Question = "Read every note.";
    private const string Marker = "LEAKMARKER-3f9a21";
    private const int CallsInTheFlood = 40;
    private const int NestingLevels = 30;
    private const int OverheadChars = 3000;
    private const int BigResultChars = 20000;

    [Test]
    public async Task Calls_beyond_the_cap_of_one_round_are_not_run_and_get_a_fixed_code()
    {
        var skill = Skill(GetNote);
        var flood = Enumerable.Range(0, CallsInTheFlood).Select(index => (object)ToolCall(GetNote, "{}", index)).ToList();
        var provider = new RoundScriptProvider(flood, ["Done."]);
        var harness = new AssistantTurnHarness(provider, null, skill);

        var code = await harness.RunAsync(Question);

        code.ShouldBeNull();
        harness.Sink.ErrorCode.ShouldBeNull();
        skill.Calls.Count.ShouldBe(AssistantDefaults.MaxCallsPerRound);
        var message = provider.Requests[1].Message;
        Count(message, ToolResultMarkers.ResultClose).ShouldBe(CallsInTheFlood);
        Count(message, AssistantSkillErrors.TooManyCalls).ShouldBe(CallsInTheFlood - AssistantDefaults.MaxCallsPerRound);
        harness.Sink.Names.Count(name => name == AssistantSseEvents.FunctionCall).ShouldBe(AssistantDefaults.MaxCallsPerRound);
        harness.Sink.Names.Count(name => name == AssistantSseEvents.FunctionResult).ShouldBe(AssistantDefaults.MaxCallsPerRound);
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Done);
    }

    [Test]
    public async Task The_cap_counts_by_position_and_a_call_within_it_is_never_refused()
    {
        var skill = Skill(GetNote);
        var calls = Enumerable.Range(0, AssistantDefaults.MaxCallsPerRound).Select(index => (object)ToolCall(GetNote, "{}", index)).ToList();
        var provider = new RoundScriptProvider(calls, ["Done."]);
        var harness = new AssistantTurnHarness(provider, null, skill);

        await harness.RunAsync(Question);

        skill.Calls.Count.ShouldBe(AssistantDefaults.MaxCallsPerRound);
        provider.Requests[1].Message.ShouldNotContain(AssistantSkillErrors.TooManyCalls);
    }

    [Test]
    public async Task A_call_beyond_the_cap_with_an_unknown_name_never_repeats_the_name()
    {
        var skill = Skill(GetNote);
        var calls = Enumerable.Range(0, AssistantDefaults.MaxCallsPerRound).Select(index => (object)ToolCall(GetNote, "{}", index)).ToList();
        calls.Add(ToolCall("send_mail_" + Marker, "{}", AssistantDefaults.MaxCallsPerRound));
        calls.Add(ToolCall(GetNote, "{\"id\":\"" + Marker + "\"}", AssistantDefaults.MaxCallsPerRound + 1));
        var provider = new RoundScriptProvider(calls, ["Done."]);
        var harness = new AssistantTurnHarness(provider, null, skill);

        await harness.RunAsync(Question);

        provider.Requests[1].AllText.ShouldNotContain(Marker);
        Count(provider.Requests[1].Message, AssistantSkillErrors.TooManyCalls).ShouldBe(2);
        skill.Calls.Count.ShouldBe(AssistantDefaults.MaxCallsPerRound);
    }

    [Test]
    public async Task A_call_beyond_the_cap_with_a_forged_token_is_a_too_many_calls_and_no_pseudonym_refusal()
    {
        var session = Session("Anna Meier");
        var skill = Skill(SearchNotes, _ => SkillResult.Ok(new { Count = 0 }), [new SkillParameter("words", "Words.", SkillParameterType.String, true)]);
        var calls = Enumerable.Range(0, AssistantDefaults.MaxCallsPerRound).Select(index => (object)ToolCall(SearchNotes, "{\"words\":\"x\"}", index)).ToList();
        calls.Add(ToolCall(SearchNotes, "{\"words\":\"NAME-0099\"}", AssistantDefaults.MaxCallsPerRound));
        var provider = new RoundScriptProvider(calls, ["Done."]);
        var harness = new AssistantTurnHarness(provider, session, skill);

        await harness.RunAsync("What did Anna Meier ask?");

        provider.Requests[1].Message.ShouldContain(AssistantSkillErrors.TooManyCalls);
        provider.Requests[1].Message.ShouldNotContain(AssistantSkillErrors.PseudonymRefused);
        harness.Sink.ErrorCode.ShouldBeNull();
    }

    [Test]
    public async Task The_results_of_one_round_share_a_character_budget()
    {
        var big = Skill(ListNotes, _ => SkillResult.Ok(new { Text = new string('x', BigResultChars) }, containsExternalContent: true));
        var calls = Enumerable.Range(0, AssistantDefaults.MaxCallsPerRound).Select(index => (object)ToolCall(ListNotes, "{}", index)).ToList();
        var provider = new RoundScriptProvider(calls, ["Done."]);
        var harness = new AssistantTurnHarness(provider, null, big);

        await harness.RunAsync(Question);

        var message = provider.Requests[1].Message;
        message.Length.ShouldBeLessThan(AssistantDefaults.MaxToolResultCharsPerRound + OverheadChars);
        Count(message, ToolResultMarkers.ResultClose).ShouldBe(AssistantDefaults.MaxCallsPerRound);
        message.TrimEnd().ShouldEndWith(ToolResultMarkers.BlockFooter);
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Done);
    }

    [Test]
    public async Task An_argument_nested_deeper_than_the_walker_allows_is_a_code_and_the_turn_continues()
    {
        var skill = Skill(SearchNotes, _ => SkillResult.Ok(new { Count = 0 }), [new SkillParameter("words", "Words.", SkillParameterType.String, true)]);
        var nested = string.Concat(Enumerable.Repeat("{\"a\":", NestingLevels)) + "1" + new string('}', NestingLevels);
        var provider = new RoundScriptProvider([ToolCall(SearchNotes, "{\"words\":" + nested + "}")], ["Could not search."]);
        var harness = new AssistantTurnHarness(provider, Session("Anna Meier"), skill);

        var code = await harness.RunAsync(Question);

        code.ShouldBeNull();
        skill.Calls.ShouldBeEmpty();
        harness.Sink.ErrorCode.ShouldBeNull();
        provider.Requests[1].Message.ShouldContain(AssistantSkillErrors.InvalidParameter);
        harness.Sink.Events.Single(entry => entry.Name == AssistantSseEvents.FunctionResult).Data[AssistantSseEvents.SuccessField].ShouldBe(false);
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Done);
        harness.History.Stored.Count.ShouldBe(2);
    }

    [TestCase("{\"words\":{\"a\":1}}")]
    [TestCase("{\"words\":[\"x\",\"y\"]}")]
    [TestCase("{\"words\":[[[[1]]]]}")]
    [TestCase("nested")]
    public async Task A_structure_for_a_text_parameter_is_refused_with_a_code_also_when_nothing_is_masked(string arguments)
    {
        if (arguments == "nested")
        {
            arguments = "{\"words\":" + string.Concat(Enumerable.Repeat("{\"a\":", NestingLevels)) + "1" + new string('}', NestingLevels) + "}";
        }

        var skill = Skill(SearchNotes, _ => SkillResult.Ok(new { Count = 0 }), [new SkillParameter("words", "Words.", SkillParameterType.String, true)]);
        var provider = new RoundScriptProvider([ToolCall(SearchNotes, arguments)], ["Could not search."]);
        var harness = new AssistantTurnHarness(provider, null, skill);

        var code = await harness.RunAsync(Question);

        code.ShouldBeNull();
        skill.Calls.ShouldBeEmpty();
        provider.Requests[1].Message.ShouldContain(AssistantSkillErrors.InvalidParameter);
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Done);
    }

    [Test]
    public async Task A_structure_for_an_integer_boolean_date_or_enum_parameter_is_refused_too()
    {
        var parameters = new[]
        {
            new SkillParameter("take", "Take.", SkillParameterType.Integer, false),
            new SkillParameter("flag", "Flag.", SkillParameterType.Boolean, false),
            new SkillParameter("day", "Day.", SkillParameterType.Date, false),
            new SkillParameter("state", "State.", SkillParameterType.Enum, false, ["open", "done"]),
        };
        var skill = Skill(ListNotes, _ => SkillResult.Ok(new { Count = 0 }), parameters);
        var calls = parameters.Select((parameter, index) => (object)ToolCall(ListNotes, "{\"" + parameter.Name + "\":{\"a\":1}}", index)).ToList();
        var provider = new RoundScriptProvider(calls, ["Done."]);
        var harness = new AssistantTurnHarness(provider, null, skill);

        await harness.RunAsync(Question);

        skill.Calls.ShouldBeEmpty();
        Count(provider.Requests[1].Message, AssistantSkillErrors.InvalidParameter).ShouldBe(parameters.Length);
    }

    private static int Count(string text, string part) => text.Split(part, StringSplitOptions.None).Length - 1;
}
