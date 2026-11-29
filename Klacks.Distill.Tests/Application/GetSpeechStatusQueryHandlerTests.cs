// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The speech status asks the service only when the local engine is set up with an address; otherwise it is not configured. A
/// service that answers success is ready, one that does not answer is unreachable, one that answers an error is refused.
/// </summary>
[TestFixture]
public class GetSpeechStatusQueryHandlerTests
{
    private const string Address = "https://stt.example.org/";

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSttClient _client = null!;
    private GetSpeechStatusQueryHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSttClient>();
        _client.CheckHealthAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _handler = new GetSpeechStatusQueryHandler(_repository, _client);
    }

    [Test]
    public async Task Without_any_stored_settings_the_engine_is_none_and_not_configured()
    {
        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.None);
        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
    }

    [Test]
    public async Task With_the_engine_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, LocalSttUrl = Address };

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.None);
        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
    }

    [Test]
    public async Task The_local_engine_without_an_address_is_not_configured_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt };

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.LocalStt);
        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
    }

    [Test]
    public async Task A_service_that_answers_is_ready_without_a_reason()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address };

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.LocalStt);
        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        await _client.Received(1).CheckHealthAsync(Address, Arg.Any<CancellationToken>());
    }

    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    public async Task A_service_that_fails_is_not_ready_for_the_reason_it_gave(SpeechFailureKind reason)
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address };
        _client.CheckHealthAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)reason);

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(reason);
    }
}
