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
/// The speech status asks the configured service whenever the local engine applies (stored, or by default without a row); with speech
/// switched off it is not configured and nothing is asked. A service that answers success is ready, one that does not answer is
/// unreachable, one that answers an error is refused.
/// </summary>
[TestFixture]
public class GetSpeechStatusQueryHandlerTests
{
    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSttClient _client = null!;
    private GetSpeechStatusQueryHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSttClient>();
        _client.CheckHealthAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _handler = new GetSpeechStatusQueryHandler(_repository, TestSpeechTarget.Create(), _client);
    }

    [Test]
    public async Task Without_a_stored_row_the_local_engine_applies_and_the_configured_service_is_asked()
    {
        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.LocalStt);
        status.Ready.ShouldBeTrue();
        status.Reason.ShouldBeNull();
        await _client.Received(1).CheckHealthAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_the_engine_off_it_is_not_configured_and_the_service_is_not_asked()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Engine.ShouldBe(SpeechEngine.None);
        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().CheckHealthAsync(default!, default);
    }

    [Test]
    public async Task The_stored_local_engine_asks_the_configured_address_and_never_an_old_stored_one()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, LocalSttUrl = "https://old.example.org/" };

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeTrue();
        await _client.Received(1).CheckHealthAsync(TestSpeechTarget.LocalAddress, Arg.Any<CancellationToken>());
    }

    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    public async Task A_service_that_fails_is_not_ready_for_the_reason_it_gave(SpeechFailureKind reason)
    {
        _client.CheckHealthAsync(default!, default).ReturnsForAnyArgs((SpeechFailureKind?)reason);

        var status = await _handler.Handle(new GetSpeechStatusQuery(), CancellationToken.None);

        status.Ready.ShouldBeFalse();
        status.Reason.ShouldBe(reason);
    }
}
