// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The request of one round: the fixed system prompt, a volatile part with the date only, the given history and last message, the
/// skills offered, the output limit and the usage hook, and nothing that could carry foreign text or an image.
/// </summary>
[TestFixture]
public class AssistantPromptBuilderTests
{
    [Test]
    public void The_request_carries_the_fixed_prompt_the_date_and_the_given_messages()
    {
        var function = new LLMFunction { Name = "list_notes" };
        LLMUsage? seen = null;

        var request = AssistantPromptBuilder.Build(
            "m1", new DateOnly(2026, 12, 1), [new LLMMessage { Role = "user", Content = "earlier" }], "now", [function], usage => seen = usage);
        request.OnStreamUsage!(new LLMUsage { InputTokens = 3 });

        request.ModelId.ShouldBe("m1");
        request.SystemPrompt.ShouldBe(AssistantSystemPrompt.Text);
        request.VolatileSystemPrompt.ShouldBe("Today's date: 2026-12-01.");
        request.Message.ShouldBe("now");
        request.ConversationHistory.Single().Content.ShouldBe("earlier");
        request.AvailableFunctions.ShouldBe([function]);
        request.MaxTokens.ShouldBe(AssistantDefaults.MaxOutputTokens);
        request.Stream.ShouldBeTrue();
        request.StopSequences.ShouldBeNull();
        request.ToolChoice.ShouldBeNull();
        request.ImagePng.ShouldBeNull();
        seen!.InputTokens.ShouldBe(3);
    }

    [Test]
    public void The_character_count_adds_prompt_messages_and_skill_descriptions()
    {
        var request = AssistantPromptBuilder.Build("m", new DateOnly(2026, 12, 1), [new LLMMessage { Content = "abc" }], "de", [], _ => { });

        AssistantPromptBuilder.CountChars(request, 10).ShouldBe(
            AssistantSystemPrompt.Text.Length + request.VolatileSystemPrompt!.Length + 3 + 2 + 10);
    }

    [Test]
    public void A_turn_context_is_appended_to_the_volatile_prompt_only()
    {
        var plain = AssistantPromptBuilder.Build("m", new DateOnly(2026, 12, 1), [], "now", [], _ => { });
        var withContext = AssistantPromptBuilder.Build("m", new DateOnly(2026, 12, 1), [], "now", [], _ => { }, "BRIEF");

        plain.VolatileSystemPrompt.ShouldBe("Today's date: 2026-12-01.");
        withContext.VolatileSystemPrompt.ShouldBe("Today's date: 2026-12-01." + SetupHelpBrief.Separator + "BRIEF");
        withContext.SystemPrompt.ShouldBe(AssistantSystemPrompt.Text);
        AssistantPromptBuilder.CountChars(withContext, 0).ShouldBe(
            AssistantPromptBuilder.CountChars(plain, 0) + SetupHelpBrief.Separator.Length + "BRIEF".Length);
    }
}
