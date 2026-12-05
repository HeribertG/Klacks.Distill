// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The pairing handlers with stand-ins for the stored settings and the bot service: the one-time code (22 url-safe characters,
/// only in the link), one read of the bot's messages per look and only inside an open pairing, a second look while one runs asks
/// nothing, an expired or received pairing reads no more, and the confirmation that takes no value, stores the server's own
/// candidate within the window and clears the retry time. No pairing handler needs a ready channel.
/// </summary>
[TestFixture]
public partial class OwnerNotificationPairingHandlersTests
{
    private const string Token = "123456789:AAEhBP0av28H-marker0123456789abcdefg";
    private const string ProtectedToken = "protected-blob";
    private const string BotName = "distill_owner_bot";
    private const long ChatId = 4711004711;
    private const int PairingMinutes = 10;
    private const int SkewSeconds = 60;

    private static readonly DateTime Start = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);

    private OwnerNotificationSetting _setting = null!;
    private IOwnerNotificationSettingsRepository _settings = null!;
    private IOwnerNotificationEventRepository _events = null!;
    private IBotPairingReader _reader = null!;
    private ISecretProtector _protector = null!;
    private InMemoryPendingBotPairingStore _store = null!;
    private IRecipientChangeWarning _warning = null!;
    private MovableClock _clock = null!;

    private static readonly SignInDevice Device = new(DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.5");

    [SetUp]
    public void SetUp()
    {
        _setting = new OwnerNotificationSetting
        {
            Id = 1, TelegramEnabled = true, ProtectedBotToken = ProtectedToken, BotUserName = BotName, ChannelState = OwnerNotificationChannelState.TokenRejected,
        };
        _settings = Substitute.For<IOwnerNotificationSettingsRepository>();
        _settings.GetAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_setting));
        _events = Substitute.For<IOwnerNotificationEventRepository>();
        _reader = Substitute.For<IBotPairingReader>();
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(
            Task.FromResult(new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, 0, null)));
        _protector = Substitute.For<ISecretProtector>();
        _protector.Unprotect(ProtectedToken).Returns(Token);
        _store = new InMemoryPendingBotPairingStore();
        _warning = Substitute.For<IRecipientChangeWarning>();
        _clock = new MovableClock(Start);
    }

    [Test]
    public async Task The_pairing_code_is_22_url_safe_characters_and_only_in_the_deep_link()
    {
        var start = await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);

        start.ShouldNotBeNull();
        var match = DeepLink().Match(start.DeepLink);
        match.Success.ShouldBeTrue();
        match.Groups["bot"].Value.ShouldBe(BotName);
        var code = match.Groups["code"].Value;
        code.Length.ShouldBe(22);
        _store.Find()!.Code.ShouldBe(code);
        start.ExpiresUtc.ShouldBe(Start.AddMinutes(PairingMinutes));
        start.ToString().ShouldNotContain(code);
        _store.Find()!.ToString().ShouldNotContain(code);
        var again = await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        DeepLink().Match(again!.DeepLink).Groups["code"].Value.ShouldNotBe(code);
        _store.Find()!.Code.ShouldNotBe(code);
    }

    [TestCase("no-token")]
    [TestCase("no-name")]
    public async Task Without_a_stored_bot_there_is_no_pairing(string missing)
    {
        if (missing == "no-token")
        {
            _setting.ProtectedBotToken = null;
        }
        else
        {
            _setting.BotUserName = null;
        }

        var start = await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);

        start.ShouldBeNull();
        _store.Find().ShouldBeNull();
    }

    [TestCase(OwnerNotificationChannelState.NotConfigured)]
    [TestCase(OwnerNotificationChannelState.TokenRejected)]
    [TestCase(OwnerNotificationChannelState.RecipientUnreachable)]
    [TestCase(OwnerNotificationChannelState.Ready)]
    public async Task Starting_and_checking_a_pairing_need_no_ready_channel(OwnerNotificationChannelState state)
    {
        _setting.ChannelState = state;
        _setting.TelegramEnabled = false;

        (await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None)).ShouldNotBeNull();
        var check = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);

        check.Busy.ShouldBeFalse();
        check.Status.State.ShouldBe(BotPairingState.Waiting);
        await _reader.ReceivedWithAnyArgs(1).ReadStartUpdatesAsync(default!, default, default!, default, default);
    }

    [Test]
    public async Task Check_calls_the_bot_once_per_request_with_the_offset_the_last_read_left_and_never_outside_a_pairing()
    {
        var none = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);
        none.Status.State.ShouldBe(BotPairingState.None);
        await _reader.DidNotReceiveWithAnyArgs().ReadStartUpdatesAsync(default!, default, default!, default, default);

        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        var code = _store.Find()!.Code;
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(
            Task.FromResult(new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, 5, null)));

        (await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None)).Status.State.ShouldBe(BotPairingState.Waiting);
        await _reader.Received(1).ReadStartUpdatesAsync(Token, 0, code, Start.AddSeconds(-SkewSeconds), Arg.Any<CancellationToken>());
        await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);

        await _reader.Received(1).ReadStartUpdatesAsync(Token, 5, code, Start.AddSeconds(-SkewSeconds), Arg.Any<CancellationToken>());
        await _reader.ReceivedWithAnyArgs(2).ReadStartUpdatesAsync(default!, default, default!, default, default);
    }

    [Test]
    public async Task A_second_look_while_one_runs_is_busy_and_asks_nothing()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        var release = new TaskCompletionSource<BotPairingUpdatesRead>();
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(_ => release.Task);

        var first = CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);
        var second = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);
        release.SetResult(new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, 3, null));
        var firstResult = await first;

        second.Busy.ShouldBeTrue();
        firstResult.Busy.ShouldBeFalse();
        await _reader.ReceivedWithAnyArgs(1).ReadStartUpdatesAsync(default!, default, default!, default, default);
        (await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None)).Busy.ShouldBeFalse();
    }

    [Test]
    public async Task An_expired_pairing_reads_no_more_updates()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        _clock.UtcNow = Start.AddMinutes(PairingMinutes);

        var check = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);

        check.Status.State.ShouldBe(BotPairingState.Expired);
        await _reader.DidNotReceiveWithAnyArgs().ReadStartUpdatesAsync(default!, default, default!, default, default);
    }

    [Test]
    public async Task A_received_message_shows_its_time_and_the_chat_ending_and_ends_all_further_reads()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        var received = Start.AddMinutes(3);
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(
            Task.FromResult(new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, 9, new BotPairingCandidate(ChatId, received))));

        var first = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);
        var second = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);

        first.Status.ShouldBe(new BotPairingStatus(BotPairingState.Received, received, "4711004711"[^4..]));
        second.Status.ShouldBe(first.Status);
        await _reader.ReceivedWithAnyArgs(1).ReadStartUpdatesAsync(default!, default, default!, default, default);
        System.Text.Json.JsonSerializer.Serialize(first).ShouldNotContain(ChatId.ToString());
    }

    [TestCase(OwnerNotificationDeliveryOutcome.NotSent)]
    [TestCase(OwnerNotificationDeliveryOutcome.TokenRejected)]
    [TestCase(OwnerNotificationDeliveryOutcome.Refused)]
    public async Task A_failed_read_leaves_the_pairing_waiting_and_the_offset_where_it_was(OwnerNotificationDeliveryOutcome outcome)
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(
            Task.FromResult(new BotPairingUpdatesRead(outcome, 77, new BotPairingCandidate(ChatId, Start))));

        var check = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);

        check.Status.State.ShouldBe(BotPairingState.Waiting);
        _store.Find()!.Offset.ShouldBe(0);
        _store.Find()!.Candidate.ShouldBeNull();
    }

    [Test]
    public async Task A_token_that_cannot_be_decrypted_leaves_the_pairing_waiting_without_a_call()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        _protector.Unprotect(ProtectedToken).Returns(_ => throw new System.Security.Cryptography.CryptographicException());

        var check = await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);

        check.Status.State.ShouldBe(BotPairingState.Waiting);
        await _reader.DidNotReceiveWithAnyArgs().ReadStartUpdatesAsync(default!, default, default!, default, default);
    }

    [Test]
    public async Task Confirm_stores_the_chat_the_server_found_clears_the_retry_time_and_ends_the_pairing()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(
            Task.FromResult(new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, 9, new BotPairingCandidate(ChatId, Start.AddMinutes(1)))));
        await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);
        _clock.UtcNow = Start.AddMinutes(2);

        var result = await ConfirmHandler().Handle(new ConfirmBotPairingCommand(Device), CancellationToken.None);

        result.ShouldBe(ConfirmBotPairingResult.Confirmed);
        await _settings.Received(1).SavePairedChatAsync(ChatId, Start.AddMinutes(2), Arg.Any<CancellationToken>());
        await _events.Received(1).SaveNextAttemptAsync(null, Arg.Any<CancellationToken>());
        _store.Find().ShouldBeNull();
        Received.InOrder(() =>
        {
            _warning.WarnAsync(SignInEventKind.NotificationRecipientChanged, Device, Arg.Any<CancellationToken>());
            _settings.SavePairedChatAsync(ChatId, Start.AddMinutes(2), Arg.Any<CancellationToken>());
        });
    }

    [Test]
    public async Task Confirm_without_a_received_message_or_a_pairing_stores_nothing()
    {
        (await ConfirmHandler().Handle(new ConfirmBotPairingCommand(Device), CancellationToken.None)).ShouldBe(ConfirmBotPairingResult.NothingReceived);
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        (await ConfirmHandler().Handle(new ConfirmBotPairingCommand(Device), CancellationToken.None)).ShouldBe(ConfirmBotPairingResult.NothingReceived);

        await _settings.DidNotReceiveWithAnyArgs().SavePairedChatAsync(default, default, default);
    }

    [Test]
    public async Task Confirm_after_the_window_stores_nothing()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);
        _reader.ReadStartUpdatesAsync(default!, default, default!, default, default).ReturnsForAnyArgs(
            Task.FromResult(new BotPairingUpdatesRead(OwnerNotificationDeliveryOutcome.Delivered, 9, new BotPairingCandidate(ChatId, Start))));
        await CheckHandler().Handle(new CheckBotPairingCommand(), CancellationToken.None);
        _clock.UtcNow = Start.AddMinutes(PairingMinutes);

        (await ConfirmHandler().Handle(new ConfirmBotPairingCommand(Device), CancellationToken.None)).ShouldBe(ConfirmBotPairingResult.NothingReceived);

        await _settings.DidNotReceiveWithAnyArgs().SavePairedChatAsync(default, default, default);
    }

    [Test]
    public async Task Cancel_drops_the_pairing()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);

        await new CancelBotPairingCommandHandler(_store).Handle(new CancelBotPairingCommand(), CancellationToken.None);

        _store.Find().ShouldBeNull();
    }

    [Test]
    public async Task Removing_the_recipient_warns_it_first_then_clears_the_chat_the_retry_time_and_the_pairing()
    {
        await StartHandler().Handle(new StartBotPairingCommand(), CancellationToken.None);

        await new RemoveBotRecipientCommandHandler(_settings, _events, _store, _warning).Handle(new RemoveBotRecipientCommand(Device), CancellationToken.None);

        Received.InOrder(() =>
        {
            _warning.WarnAsync(SignInEventKind.NotificationRecipientRemoved, Device, Arg.Any<CancellationToken>());
            _settings.RemovePairedChatAsync(Arg.Any<CancellationToken>());
        });

        await _settings.Received(1).RemovePairedChatAsync(Arg.Any<CancellationToken>());
        await _events.Received(1).SaveNextAttemptAsync(null, Arg.Any<CancellationToken>());
        _store.Find().ShouldBeNull();
    }

    [Test]
    public void The_confirmation_command_has_no_member_that_could_carry_a_chat()
    {
        typeof(ConfirmBotPairingCommand).GetConstructors().Single().GetParameters().Select(parameter => parameter.ParameterType)
            .ShouldBe([typeof(SignInDevice)]);
        typeof(ConfirmBotPairingCommand).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
            .Where(property => property.Name != "EqualityContract").Select(property => property.PropertyType).ShouldBe([typeof(SignInDevice)]);
        typeof(SignInDevice).GetProperties().Select(property => (property.Name, property.PropertyType))
            .ShouldBe(
                [
                    (nameof(SignInDevice.Platform), typeof(DevicePlatform)),
                    (nameof(SignInDevice.Browser), typeof(DeviceBrowser)),
                    (nameof(SignInDevice.Ip), typeof(string)),
                ],
                ignoreOrder: true);
    }

    private StartBotPairingCommandHandler StartHandler() => new(_settings, _store, _clock);

    private CheckBotPairingCommandHandler CheckHandler() => new(_store, _settings, _reader, _protector, _clock);

    private ConfirmBotPairingCommandHandler ConfirmHandler() => new(_store, _settings, _events, _clock, _warning);

    [GeneratedRegex(@"\Ahttps://t\.me/(?<bot>[A-Za-z0-9_]+)\?start=(?<code>[A-Za-z0-9_-]{22})\z")]
    private static partial Regex DeepLink();
}
