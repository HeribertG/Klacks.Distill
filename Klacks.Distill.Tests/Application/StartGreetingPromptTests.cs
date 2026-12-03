// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Greeting;
using Klacks.Distill.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The request of the start greeting carries the language, the day part, the numbers that are not zero and two yes/no hints, and
/// nothing else; it switches the thinking off and sends no history and no skills.
/// </summary>
[TestFixture]
public class StartGreetingPromptTests
{
    [Test]
    public void The_message_lists_only_the_language_the_day_part_and_the_numbers_that_are_not_zero()
    {
        var facts = new StartGreetingFacts(3, 12, 0, 6, 4, 2, 1, true);

        var message = StartGreetingPrompt.Message("de", StartGreetingDaypart.Evening, facts);

        message.ShouldBe(string.Join(
            '\n',
            "language: German",
            "daypart: evening",
            "new_notes: 3",
            "open_notes: 12",
            "due_tomorrow: 6",
            "overdue: 4",
            "urgent: 2",
            "accounts_failing_to_fetch: 1",
            "account_needs_new_sign_in: yes"));
    }

    [Test]
    public void With_nothing_to_report_the_message_says_that_nothing_is_urgent()
    {
        StartGreetingPrompt.Message("fr", StartGreetingDaypart.Morning, StartGreetingFacts.None)
            .ShouldBe("language: French\ndaypart: morning\nnothing_urgent: yes");
    }

    [Test]
    public void New_and_open_notes_alone_are_not_urgent()
    {
        StartGreetingPrompt.Message("en", StartGreetingDaypart.Afternoon, new StartGreetingFacts(2, 5, 0, 0, 0, 0, 0, false))
            .ShouldContain("nothing_urgent: yes");
    }

    [Test]
    public void The_request_switches_thinking_off_and_carries_no_history_and_no_skills()
    {
        var request = StartGreetingPrompt.Build("model-x", "it", StartGreetingDaypart.Morning, StartGreetingFacts.None);

        request.ModelId.ShouldBe("model-x");
        request.ThinkingBudgetTokens.ShouldBe(ThinkingBudgetConstants.Disabled);
        request.MaxTokens.ShouldBe(StartGreetingDefaults.MaxOutputTokens);
        request.Temperature.ShouldBe(StartGreetingDefaults.Temperature);
        request.Stream.ShouldBeFalse();
        request.ConversationHistory.ShouldBeEmpty();
        request.AvailableFunctions.ShouldBeEmpty();
        request.SystemPrompt.ShouldBe(StartGreetingPrompt.SystemText);
    }

    [Test]
    public void The_numbers_the_answer_may_repeat_are_the_ones_that_were_sent()
    {
        StartGreetingPrompt.SentNumbers(new StartGreetingFacts(3, 12, 0, 6, 0, 0, 1, true))
            .ShouldBe(["3", "12", "6", "1"], ignoreOrder: true);
        StartGreetingPrompt.SentNumbers(StartGreetingFacts.None).ShouldBeEmpty();
    }

    [Test]
    public void Every_language_of_the_interface_has_a_name_for_the_model()
    {
        StartGreetingDefaults.LanguageNames.Keys.ShouldBe(["de", "en", "fr", "it"], ignoreOrder: true);
    }
}
