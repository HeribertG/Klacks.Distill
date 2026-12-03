// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The two readiness rules of the Telegram channel: configured means the switch is on and a token and a paired chat are stored;
/// ready means configured and a channel state that is not a rejected token or chat.
/// </summary>
[TestFixture]
public class OwnerNotificationReadinessTests
{
    private const string Token = "protected-token-blob";
    private const long ChatId = 4711004711;

    [Test]
    public void A_switched_on_channel_with_token_chat_and_ready_state_is_configured_and_ready()
    {
        var setting = Setting();

        OwnerNotificationReadiness.IsConfigured(setting).ShouldBeTrue();
        OwnerNotificationReadiness.IsReady(setting).ShouldBeTrue();
    }

    [TestCase(OwnerNotificationChannelState.NotConfigured)]
    [TestCase(OwnerNotificationChannelState.TokenRejected)]
    [TestCase(OwnerNotificationChannelState.RecipientUnreachable)]
    public void A_state_other_than_ready_keeps_the_channel_configured_but_not_ready(OwnerNotificationChannelState state)
    {
        var setting = Setting();
        setting.ChannelState = state;

        OwnerNotificationReadiness.IsConfigured(setting).ShouldBeTrue();
        OwnerNotificationReadiness.IsReady(setting).ShouldBeFalse();
    }

    [Test]
    public void A_switched_off_channel_is_neither_configured_nor_ready()
    {
        var setting = Setting();
        setting.TelegramEnabled = false;

        OwnerNotificationReadiness.IsConfigured(setting).ShouldBeFalse();
        OwnerNotificationReadiness.IsReady(setting).ShouldBeFalse();
    }

    [Test]
    public void Without_a_token_the_channel_is_neither_configured_nor_ready()
    {
        var setting = Setting();
        setting.ProtectedBotToken = null;

        OwnerNotificationReadiness.IsConfigured(setting).ShouldBeFalse();
        OwnerNotificationReadiness.IsReady(setting).ShouldBeFalse();
    }

    [Test]
    public void Without_a_paired_chat_the_channel_is_neither_configured_nor_ready()
    {
        var setting = Setting();
        setting.ChatId = null;

        OwnerNotificationReadiness.IsConfigured(setting).ShouldBeFalse();
        OwnerNotificationReadiness.IsReady(setting).ShouldBeFalse();
    }

    private static OwnerNotificationSetting Setting() => new()
    {
        Id = 1,
        TelegramEnabled = true,
        ProtectedBotToken = Token,
        ChatId = ChatId,
        ChannelState = OwnerNotificationChannelState.Ready,
    };
}
