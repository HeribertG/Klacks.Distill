// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Whether the voice can be used now: the configured service is asked whenever the local engine applies (stored, or by default without
/// a row); with speech switched off it is not configured. The switch for spoken replies and the voice are always part of the answer
/// and never decide readiness.
/// </summary>
[TestFixture]
public class GetVoiceStatusQueryHandlerTests
{
    private const string Voice = "supertonic:F3";

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalTtsClient _client = null!;
    private GetVoiceStatusQueryHandler _handler = null!;
    private SpeechModelInstallStatus _models = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalTtsClient>();
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _models = ReadyModels.Create();
        _handler = new GetVoiceStatusQueryHandler(_repository, TestSpeechTarget.Create(), _client, _models);
    }

    [Test]
    public async Task Without_a_stored_row_the_configured_service_is_asked_with_the_defaults()
    {
        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        status.SpokenReplies.ShouldBeTrue();
        status.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
        await _client.Received(1).CheckVoiceInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_speech_off_it_is_not_configured_with_the_stored_choice_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = Voice };

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        status.SpokenReplies.ShouldBeFalse();
        status.ReplyVoice.ShouldBe(Voice);
        await _client.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default);
    }

    [Test]
    public async Task A_service_that_lists_the_voice_is_ready_also_with_the_switch_off()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, SpokenReplies = false, ReplyVoice = Voice };

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        status.SpokenReplies.ShouldBeFalse();
        await _client.Received(1).CheckVoiceInstalledAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [TestCase(SpeechFailureKind.VoiceNotInstalled)]
    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.BadAnswer)]
    public async Task A_failure_of_the_service_is_the_reason(SpeechFailureKind kind)
    {
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(kind);

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(kind);
        status.Models.ShouldBe(SpeechModelInstallState.Ready);
    }

    [TestCase(SpeechModelInstallState.Installing, SpeechFailureKind.ModelsInstalling)]
    [TestCase(SpeechModelInstallState.FailedWillRetry, SpeechFailureKind.ModelsInstallRetrying)]
    public async Task A_missing_voice_while_the_models_are_installed_says_so(SpeechModelInstallState state, SpeechFailureKind expected)
    {
        _models.Set(state);
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(SpeechFailureKind.VoiceNotInstalled);

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(expected);
        status.Models.ShouldBe(state);
    }

    [Test]
    public async Task An_unreachable_service_stays_unreachable_while_the_models_are_installed()
    {
        _models.Set(SpeechModelInstallState.Installing);
        _client.CheckVoiceInstalledAsync(default!, default).ReturnsForAnyArgs(SpeechFailureKind.Unreachable);

        (await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None)).Reason.ShouldBe(SpeechFailureKind.Unreachable);
    }

    [Test]
    public async Task With_speech_off_the_state_of_the_models_is_part_of_the_answer()
    {
        _models.Set(SpeechModelInstallState.NotNeeded);
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };

        (await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None)).Models.ShouldBe(SpeechModelInstallState.NotNeeded);
    }
}
