// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Time;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The test-message handler hands the dispatcher's answer through unchanged: sent with the outcome of the delivery, not ready, or
/// cooldown with the seconds to wait. The three cases are decided inside the dispatcher from one read of the settings.
/// </summary>
[TestFixture]
public class SendTestNotificationCommandHandlerTests
{
    private const string Token = "protected-token-blob";
    private const long ChatId = 4711004711;
    private const int CooldownSeconds = 60;

    private InMemoryOwnerNotificationDispatchStore _store = null!;
    private ScriptedOwnerNotificationChannel _channel = null!;
    private ManualTimeProvider _time = null!;
    private SendTestNotificationCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _store = new InMemoryOwnerNotificationDispatchStore(Token, ChatId);
        _channel = new ScriptedOwnerNotificationChannel();
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 2, 8, 0, 0, TimeSpan.Zero));
        var clock = new DistillClock(_time, Options.Create(new DistillOptions { TimeZoneId = "Europe/Zurich" }));
        var dispatcher = new OwnerNotificationDispatcher(
            _store, _store, _store, new InMemorySignInEventRepository(), Options.Create(new DeploymentOptions()), _channel, clock, _time, new OwnerNotificationTestGate(_time), NullLogger<OwnerNotificationDispatcher>.Instance);
        _handler = new SendTestNotificationCommandHandler(dispatcher);
    }

    [Test]
    public async Task A_ready_channel_sends_and_answers_with_the_outcome()
    {
        var result = await _handler.Handle(new SendTestNotificationCommand(), CancellationToken.None);

        result.State.ShouldBe(SendTestNotificationState.Sent);
        result.Outcome.ShouldBe(OwnerNotificationDeliveryOutcome.Delivered);
        result.RetryAfterSeconds.ShouldBeNull();
        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_channel_that_is_not_ready_answers_not_ready_and_sends_nothing()
    {
        _store.Setting.ChannelState = OwnerNotificationChannelState.TokenRejected;

        var result = await _handler.Handle(new SendTestNotificationCommand(), CancellationToken.None);

        result.State.ShouldBe(SendTestNotificationState.NotReady);
        _channel.Texts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_request_inside_the_cooldown_answers_the_seconds_to_wait()
    {
        await _handler.Handle(new SendTestNotificationCommand(), CancellationToken.None);
        _time.Advance(TimeSpan.FromSeconds(CooldownSeconds / 2));

        var result = await _handler.Handle(new SendTestNotificationCommand(), CancellationToken.None);

        result.State.ShouldBe(SendTestNotificationState.Cooldown);
        result.RetryAfterSeconds.ShouldBe(CooldownSeconds / 2);
        _channel.Texts.Count.ShouldBe(1);
    }
}
