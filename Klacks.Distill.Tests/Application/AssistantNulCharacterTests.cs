// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The NUL character (U+0000) cannot be stored in a PostgreSQL text column. A message that holds one is refused before the turn
/// starts, so nothing is spent and nothing is stored; an answer that holds one is cleaned where it enters the shown text, so the
/// stored answer is the text the owner saw and the storing never fails because of it.
/// </summary>
[TestFixture]
public class AssistantNulCharacterTests
{
    private const string Question = "What is open?";
    private const string NulText = "\0";
    private const int NearlyNoTicks = 5;

    [TestCase("What \0is open?")]
    [TestCase("\0")]
    [TestCase("What is open?\0")]
    public async Task A_message_with_a_nul_character_is_refused_before_anything_starts_or_is_spent(string message)
    {
        var provider = new RoundScriptProvider(["x"]);
        var harness = new AssistantTurnHarness(provider);

        var code = await harness.RunAsync(message);

        code.ShouldBe(AssistantErrorCode.InvalidRequest);
        harness.Sink.Began.ShouldBeFalse();
        harness.Sink.Events.ShouldBeEmpty();
        provider.Requests.ShouldBeEmpty();
        harness.Usage.Added.ShouldBeEmpty();
        harness.History.Stored.ShouldBeEmpty();
        harness.Gate.TryEnter().ShouldBeTrue();
    }

    [Test]
    public async Task A_nul_character_in_the_answer_is_cut_and_the_stored_answer_is_what_the_owner_saw()
    {
        var provider = new RoundScriptProvider(["Hel", "lo\0 th", "\0", "ere\0"]);
        var harness = new AssistantTurnHarness(provider);

        var code = await harness.RunAsync(Question);

        code.ShouldBeNull();
        harness.Sink.Text.ShouldBe("Hello there");
        harness.Sink.Text.ShouldNotContain(NulText);
        harness.Sink.Events.Where(entry => entry.Name == AssistantSseEvents.Content)
            .ShouldAllBe(entry => !((string)entry.Data[AssistantSseEvents.TextField]).Contains(NulText, StringComparison.Ordinal));
        harness.History.Stored.Count.ShouldBe(2);
        harness.History.Stored[1].Content.ShouldBe("Hello there");
        harness.Sink.Names.ShouldContain(AssistantSseEvents.Done);
    }

    [Test]
    public async Task The_answer_is_stored_a_whole_millisecond_after_the_question_so_the_database_keeps_their_order()
    {
        var harness = new AssistantTurnHarness(new RoundScriptProvider(["Hello"]));
        harness.Clock.ReadStep = TimeSpan.FromTicks(NearlyNoTicks);

        await harness.RunAsync(Question);

        var stored = harness.History.Stored;
        stored.Select(message => message.Role).ShouldBe([AssistantRole.User, AssistantRole.Assistant]);
        (stored[1].CreatedUtc - stored[0].CreatedUtc).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(1));
    }

    [Test]
    public async Task An_answer_that_is_only_nul_characters_is_an_empty_answer()
    {
        var provider = new RoundScriptProvider(["\0\0"]);
        var harness = new AssistantTurnHarness(provider);

        await harness.RunAsync(Question);

        harness.Sink.ErrorCode.ShouldBe(nameof(AssistantErrorCode.ProviderFailed));
        harness.History.Stored.ShouldBeEmpty();
    }
}
