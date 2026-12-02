// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// Whether the voice can be used now: ready only with the local engine, an address the endpoint rule allows and a service that lists
/// the voice model; the switch for spoken replies and the voice are always part of the answer and never decide readiness.
/// </summary>
[TestFixture]
public class GetVoiceStatusQueryHandlerTests
{
    private const string Address = "https://stt.example.org/";
    private const string LanAddress = "http://192.168.1.10:5095/";
    private const string ApiKey = "voice-status-key";
    private const string Voice = "supertonic:F3";

    private FakeSpeechSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private ILocalTtsClient _client = null!;
    private GetVoiceStatusQueryHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _client = Substitute.For<ILocalTtsClient>();
        _client.CheckVoiceInstalledAsync(default!, default, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _handler = new GetVoiceStatusQueryHandler(_repository, _protector, _client);
    }

    [Test]
    public async Task Without_a_stored_row_it_is_not_configured_with_the_defaults_and_the_service_is_not_asked()
    {
        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        status.SpokenReplies.ShouldBeTrue();
        status.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
        await _client.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default, default);
    }

    [TestCase(SpeechEngine.None, Address)]
    [TestCase(SpeechEngine.LocalStt, null)]
    [TestCase(SpeechEngine.LocalStt, LanAddress)]
    public async Task Without_the_engine_or_an_allowed_address_it_is_not_configured_and_the_service_is_not_asked(SpeechEngine engine, string? address)
    {
        _repository.Stored = new SpeechSetting { Engine = engine, LocalSttUrl = address, SpokenReplies = false, ReplyVoice = Voice };

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        status.SpokenReplies.ShouldBeFalse();
        status.ReplyVoice.ShouldBe(Voice);
        await _client.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default, default);
    }

    [Test]
    public async Task A_service_that_lists_the_voice_is_ready_also_with_the_switch_off()
    {
        _repository.Stored = new SpeechSetting
        {
            Engine = SpeechEngine.LocalStt, LocalSttUrl = Address, ProtectedApiKey = _protector.Protect(ApiKey), SpokenReplies = false, ReplyVoice = Voice,
        };

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        status.SpokenReplies.ShouldBeFalse();
        await _client.Received(1).CheckVoiceInstalledAsync(Address, ApiKey, Arg.Any<CancellationToken>());
    }

    [TestCase(SpeechFailureKind.VoiceNotInstalled)]
    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.BadAnswer)]
    public async Task A_failure_of_the_service_is_the_reason(SpeechFailureKind kind)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address };
        _client.CheckVoiceInstalledAsync(default!, default, default).ReturnsForAnyArgs(kind);

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(kind);
    }

    [Test]
    public async Task A_key_that_cannot_be_decrypted_is_not_configured_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address, ProtectedApiKey = "garbage" };

        var status = await _handler.Handle(new GetVoiceStatusQuery(), CancellationToken.None);

        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().CheckVoiceInstalledAsync(default!, default, default);
    }
}
