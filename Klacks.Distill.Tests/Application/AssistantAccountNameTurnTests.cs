// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;
using NSubstitute;
using Shouldly;
using static Klacks.Distill.Tests.Application.AssistantTurnTestKit;
using static Klacks.Distill.Tests.Application.RoundScriptProvider;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The display names of the accounts are in the masking dictionary whatever the cap of the senders is, so a name the owner gave an
/// account is masked in his question, in a stored answer of an earlier turn and in a skill result. An account that is named like a
/// released word (the default name of a Telegram account is "Telegram") does not make the turn fail: the platform field of a result
/// stays readable, the word is masked wherever it stands as a capitalised name in text, and the text Distill wrote itself is not
/// touched.
/// </summary>
[TestFixture]
public class AssistantAccountNameTurnTests
{
    private const string AccountName = "Heribert Privat";
    private const string ListNotes = AssistantSkillNames.ListNotes;
    private const string ExplainDistill = AssistantSkillNames.ExplainDistill;

    [Test]
    public async Task An_account_name_in_the_question_and_in_a_stored_answer_is_masked_in_the_next_turn()
    {
        var session = await SessionWithAccountsAsync(AccountName);
        var script = new RoundScriptProvider(["Two notes."]);
        var harness = new AssistantTurnHarness(new PseudonymizingLlmProvider(script, session), session);
        harness.History.Stored.Add(Stored(AssistantRole.User, "What came in on " + AccountName + "?"));
        harness.History.Stored.Add(Stored(AssistantRole.Assistant, AccountName + " has two open notes."));

        var code = await harness.RunAsync("And what about " + AccountName + " today?");

        code.ShouldBeNull();
        harness.Sink.ErrorCode.ShouldBeNull();
        var request = script.Requests.Single();
        request.AllText.ShouldNotContain("Privat");
        request.AllText.ShouldNotContain("Heribert");
        request.History.ShouldBe([("user", "What came in on NAME-0001?"), ("assistant", "NAME-0001 has two open notes.")]);
        request.Message.ShouldBe("And what about NAME-0001 today?");
        harness.History.Stored[^2].Content.ShouldBe("And what about " + AccountName + " today?");
    }

    [Test]
    public async Task An_account_named_like_a_released_word_does_not_fail_the_turn_and_the_platform_stays_readable()
    {
        var session = await SessionWithAccountsAsync("Telegram");
        var notes = Skill(
            ListNotes,
            _ => SkillResult.Ok(
                new
                {
                    Items = new[]
                    {
                        new { Platform = MessagePlatform.Telegram, Kind = NoteKind.Request, AccountName = "Telegram", SenderName = "Anna Meier", Topic = "A message on Telegram" },
                    },
                },
                containsExternalContent: true));
        var explain = Skill(
            ExplainDistill,
            _ => SkillResult.Ok(new { Topic = "sources", Text = "Distill reads mail, Slack and Telegram." }, isDistillAuthored: true),
            [new SkillParameter("topic", "Topic.", SkillParameterType.String, true)]);
        var script = new RoundScriptProvider(
            [ToolCall(ListNotes, "{}", 0), ToolCall(ExplainDistill, "{\"topic\":\"sources\"}", 1)], ["Done."]);
        var harness = new AssistantTurnHarness(new PseudonymizingLlmProvider(script, session), session, notes, explain);

        var code = await harness.RunAsync("What came in on Telegram?");

        code.ShouldBeNull();
        harness.Sink.ErrorCode.ShouldBeNull();
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Done);
        script.Requests[0].Message.ShouldBe("What came in on NAME-0001?");
        var second = script.Requests[1].Message;
        second.ShouldContain("\"platform\":\"Telegram\"");
        second.ShouldContain("\"accountName\":\"NAME-0001\"");
        second.ShouldContain("\"topic\":\"A message on NAME-0001\"");
        second.ShouldContain("Distill reads mail, Slack and Telegram.");
    }

    [Test]
    public async Task Accounts_named_like_the_words_of_a_call_summary_do_not_fail_the_turn()
    {
        var session = await SessionWithAccountsAsync("Open", "Reply", "Kind", "Words", "State", "Invalid", "True", "Done", "All");
        var notes = Skill(ListNotes, _ => SkillResult.Ok(new { Count = 0 }), AssistantNoteQueryReader.FilterParameters);
        var search = Skill(
            AssistantSkillNames.SearchNotes, _ => SkillResult.Ok(new { Count = 0 }),
            [new SkillParameter("words", "Words.", SkillParameterType.String, true), .. AssistantNoteQueryReader.FilterParameters]);
        var script = new RoundScriptProvider(
            [
                ToolCall(ListNotes, "{\"state\":\"open\",\"kind\":\"reply\",\"has_deadline\":true,\"received_on\":\"2026-12-01\",\"take\":5}", 0),
                ToolCall(AssistantSkillNames.SearchNotes, "{\"words\":\"invoice reminder\",\"state\":\"all\",\"sort\":\"nonsense\"}", 1),
            ],
            ["Nothing."]);
        var harness = new AssistantTurnHarness(new PseudonymizingLlmProvider(script, session), session, notes, search);

        var code = await harness.RunAsync("How many notes came in?");

        code.ShouldBeNull();
        harness.Sink.ErrorCode.ShouldBeNull();
        script.Requests.Count.ShouldBe(2);
        script.Requests[1].History[1].Content.ShouldContain("list_notes(state=open, kind=reply, has_deadline=true, received_on=2026-12-01, take=5)");
    }

    private static async Task<PseudonymSession> SessionWithAccountsAsync(params string[] displayNames)
    {
        var source = Substitute.For<IAssistantDictionarySource>();
        source.ListDictionaryValuesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(new AssistantDictionaryValues([], [], [], [], displayNames));
        return new PseudonymSession(await new PseudonymDictionarySource(source).BuildAsync(CancellationToken.None));
    }
}
