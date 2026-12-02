// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The speech settings as read: without a stored row the defaults apply (local engine on, spoken replies on for a service on this
/// machine, the default voice); a stored row is shown as stored, the old address and key columns never.
/// </summary>
[TestFixture]
public class GetSpeechSettingsQueryHandlerTests
{
    private FakeSpeechSettingsRepository _repository = null!;

    [SetUp]
    public void SetUp() => _repository = new FakeSpeechSettingsRepository();

    [Test]
    public async Task Without_a_stored_row_the_local_engine_and_spoken_replies_are_on_with_the_default_voice()
    {
        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.SpokenReplies.ShouldBeTrue();
        summary.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task Without_a_stored_row_and_a_service_on_another_machine_spoken_replies_are_off()
    {
        var summary = await Handle(TestSpeechTarget.RemoteAddress);

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public async Task A_stored_row_carries_the_engine_the_switch_and_the_voice()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M2" };

        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.Engine.ShouldBe(SpeechEngine.None);
        summary.SpokenReplies.ShouldBeFalse();
        summary.ReplyVoice.ShouldBe("supertonic:M2");
    }

    [Test]
    public async Task An_old_stored_address_and_key_never_reach_the_answer()
    {
        _repository.Stored = new SpeechSetting
        {
            Engine = SpeechEngine.LocalStt, LocalSttUrl = "https://old.example.org/", ProtectedApiKey = "protected-key-marker",
        };

        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.ToString().ShouldNotContain("old.example.org");
        summary.ToString().ShouldNotContain("protected-key-marker");
    }

    private Task<SpeechSettingsSummary> Handle(string address) =>
        new GetSpeechSettingsQueryHandler(_repository, TestSpeechTarget.Create(address)).Handle(new GetSpeechSettingsQuery(), CancellationToken.None);
}
