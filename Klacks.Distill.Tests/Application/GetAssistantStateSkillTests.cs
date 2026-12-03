// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Assistant.Skills;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// get_assistant_state reports the note language, spoken replies and the voice: codes and a flag only, no external content.
/// </summary>
[TestFixture]
public class GetAssistantStateSkillTests
{
    [Test]
    public async Task Get_assistant_state_returns_codes_and_flags_only()
    {
        var settings = Substitute.For<IDistillSettingsProvider>();
        settings.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveDistillSettings("de", 1000, StartGreetingMode.Model));
        var speech = Substitute.For<ISpeechSettingsReader>();
        speech.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectiveSpeechSettings(SpeechEngine.LocalStt, false, "supertonic:M1"));

        var result = await new GetAssistantStateSkill(settings, speech).ExecuteAsync(new Dictionary<string, object?>(), CancellationToken.None);

        result.Success.ShouldBeTrue();
        result.ContainsExternalContent.ShouldBeFalse();
        result.Data.ShouldBe(new AssistantStateResult("de", false, "supertonic:M1"));
        typeof(AssistantStateResult).GetProperties().Select(property => property.Name)
            .ShouldBe([nameof(AssistantStateResult.NoteLanguage), nameof(AssistantStateResult.SpokenReplies), nameof(AssistantStateResult.ReplyVoice)]);
    }
}
