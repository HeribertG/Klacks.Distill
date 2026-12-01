// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Reading one stored Telegram message again: found with its text and context through the chat list and one history call, gone when
/// the message or the chat is gone, never as text while the account's stored mode is notify-only or when the reference was captured
/// as a preview, refused while the flood gate is closed, bounded in paced calls, and failures as results.
/// </summary>
[TestFixture]
public class TelegramChatReaderRereadTests
{
    private const int ManyChats = 150;
    private const int PreviewTextLength = 400;

    private static readonly DateTime Connected = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    private FakeTelegram _world = null!;
    private TelegramReaderHarness _harness = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new FakeTelegram();
        _harness = new TelegramReaderHarness(_world, Connected);
        _harness.Account.ProcessingMode = SourceProcessingMode.Distill;
        _harness.Accounts.SaveProcessingModeAsync(
            _harness.Account.Id, SourceProcessingMode.Distill, notifyPreviewEnabled: true, includeBotMessages: true, CancellationToken.None)
            .GetAwaiter().GetResult();
    }

    [Test]
    public async Task A_stored_message_is_found_again_with_its_text_and_the_five_previous_messages_as_context()
    {
        var anna = AnnaWithMessages(7);

        var fetch = await FetchAsync(Reference("u2000:7"));

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        var message = fetch.Message!;
        message.ExternalId.ShouldBe("u2000:7");
        message.BodyText.ShouldBe("text 7");
        message.Subject.ShouldBe("Anna");
        message.SenderName.ShouldBe("Anna");
        message.SenderAddress.ShouldBe("u2000");
        message.Platform.ShouldBe(MessagePlatform.Telegram);
        message.ChatContext.ShouldBe(ChatContext.DirectMessage);
        message.IsChatBacklog.ShouldBeFalse();
        message.Context!.Select(line => line.ExternalId).ShouldBe(["u2000:2", "u2000:3", "u2000:4", "u2000:5", "u2000:6"]);
        _world.Requests.Single().ReadMode.ShouldBe(NotificationReadMode.Text);
        PacedCalls().ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerReread);
        _world.CallCount(FakeTelegramConnection.HistoryUpTo).ShouldBe(1);
        anna.Messages.Count.ShouldBe(7);
    }

    [Test]
    public async Task A_message_excluded_from_ai_is_never_a_context_line_of_a_stored_message_and_the_context_is_not_refilled()
    {
        AnnaWithMessages(7);

        var fetch = await FetchAsync(Reference("u2000:7"), excluded: new HashSet<string> { "u2000:4" });

        fetch.Message!.Context!.Select(line => line.ExternalId).ShouldBe(["u2000:2", "u2000:3", "u2000:5", "u2000:6"]);
    }

    [Test]
    public async Task A_stored_group_reply_is_found_again_with_the_replied_to_message()
    {
        var team = _world.AddGroup(TelegramPeerKind.Supergroup, 4000, "Team");
        _world.AddUser(2002, "Cora");
        team.Messages.Add(Msg(2, FakeTelegram.SelfUserId, "my question", outgoing: true));
        team.Messages.Add(Msg(5, 2002, "my answer") with { IsReply = true, ReplyToId = 2, FoundByMentionSearch = true });

        var fetch = await FetchAsync(Reference("s4000:5", ChatContext.Reply, "Team"));

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        fetch.Message!.BodyText.ShouldBe("my answer");
        fetch.Message.ChatContext.ShouldBe(ChatContext.Reply);
        fetch.Message.Subject.ShouldBe("Team");
        fetch.Message.SenderName.ShouldBe("Cora");
        fetch.Message.Context!.Single().Text.ShouldBe("my question");
        PacedCalls().ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerReread);
    }

    [Test]
    public async Task A_message_deleted_in_telegram_is_gone()
    {
        var anna = AnnaWithMessages(7);
        anna.Messages.RemoveAll(message => message.Id == 7);

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.Gone);
    }

    [Test]
    public void The_rereads_of_one_pass_stay_inside_the_paced_call_budget_of_a_pass()
    {
        (TelegramDefaults.MaxRereadsPerPass * TelegramDefaults.MaxPacedCallsPerReread).ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerPass);
        TelegramDefaults.MaxRereadsPerPass.ShouldBeGreaterThan(0);
    }

    [Test]
    public async Task A_chat_that_is_gone_is_gone()
    {
        var anna = AnnaWithMessages(7);
        anna.Gone = true;

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.Gone);
    }

    [Test]
    public async Task A_chat_missing_from_the_chat_list_is_a_failed_attempt_so_it_is_tried_again_a_bounded_number_of_times()
    {
        AnnaWithMessages(7);
        _world.Chats.Clear();

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.Failed);
    }

    [Test]
    public async Task A_message_that_is_not_a_telegram_id_is_gone_without_a_connection()
    {
        (await FetchAsync(Reference("not-an-id"))).Status.ShouldBe(ChatStoredStatus.Gone);

        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_chat_far_down_the_list_is_found_on_a_later_page_within_the_call_bound()
    {
        AnnaWithMessages(7);
        for (var user = 0; user < ManyChats; user++)
        {
            var chat = _world.AddPrivate(10_000 + user, $"User {user}");
            chat.Messages.Add(new FakeTelegramMessage(1, Connected.AddDays(1).AddMinutes(user), 10_000 + user, "newer"));
        }

        var fetch = await FetchAsync(Reference("u2000:7"));

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        _world.CallCount(FakeTelegramConnection.Dialogs).ShouldBeGreaterThan(1);
        PacedCalls().ShouldBeLessThanOrEqualTo(TelegramDefaults.MaxPacedCallsPerReread);
    }

    [Test]
    public async Task A_stored_notify_only_account_is_unavailable_for_a_reference_that_may_reach_a_model_and_opens_no_connection()
    {
        AnnaWithMessages(7);
        await _harness.Accounts.SaveProcessingModeAsync(
            _harness.Account.Id, SourceProcessingMode.NotifyOnly, notifyPreviewEnabled: true, includeBotMessages: true, CancellationToken.None);

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.Unavailable);

        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_handed_notify_only_account_is_unavailable_for_a_reference_that_may_reach_a_model()
    {
        AnnaWithMessages(7);
        _harness.Account.ProcessingMode = SourceProcessingMode.NotifyOnly;

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.Unavailable);

        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_reference_captured_as_a_preview_is_read_again_as_a_preview_without_context()
    {
        var anna = AnnaWithMessages(6);
        anna.Messages.Add(Msg(7, 2000, new string('y', PreviewTextLength)));

        var fetch = await FetchAsync(Reference("u2000:7", excludedFromAi: true));

        fetch.Status.ShouldBe(ChatStoredStatus.Found);
        fetch.Message!.BodyText.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NotifyPreviewMaxLength);
        fetch.Message.Context.ShouldBeNull();
        _world.Requests.Single().ReadMode.ShouldBe(NotificationReadMode.Preview);
        _world.Calls.ShouldNotContain(call => call.Contains("text 6", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_closed_flood_gate_makes_no_connection_and_a_flood_wait_during_the_read_closes_it()
    {
        AnnaWithMessages(7);
        _harness.FloodGate.Close(_harness.Account.Id, Connected.AddMinutes(30));
        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.Unavailable);
        _world.Requests.ShouldBeEmpty();

        var other = new TelegramReaderHarness(_world, Connected);
        other.Account.ProcessingMode = SourceProcessingMode.Distill;
        await other.Accounts.SaveProcessingModeAsync(
            other.Account.Id, SourceProcessingMode.Distill, notifyPreviewEnabled: true, includeBotMessages: true, CancellationToken.None);
        _world.FailNext(FakeTelegramConnection.HistoryUpTo, new TelegramCallException(TelegramErrorKind.FloodWait, 60));

        var fetch = await other.Reader.FetchStoredAsync(
            other.Account, MailboxCredential.AccessToken("{}"), Reference("u2000:7", accountId: other.Account.Id), new HashSet<string>(),
            CancellationToken.None);

        fetch.Status.ShouldBe(ChatStoredStatus.Unavailable);
        other.FloodGate.ClosedUntil(other.Account.Id, Connected).ShouldNotBeNull();
    }

    [TestCase(TelegramErrorKind.SignInRequired, ChatStoredStatus.SignInRequired)]
    [TestCase(TelegramErrorKind.Unreachable, ChatStoredStatus.Unavailable)]
    [TestCase(TelegramErrorKind.Other, ChatStoredStatus.Failed)]
    [TestCase(TelegramErrorKind.MethodRefused, ChatStoredStatus.Failed)]
    public async Task A_failing_call_is_a_result_of_its_kind(TelegramErrorKind kind, ChatStoredStatus expected)
    {
        AnnaWithMessages(7);
        _world.FailNext(FakeTelegramConnection.Pinned, new TelegramCallException(kind));

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(expected);
    }

    [Test]
    public async Task An_account_that_needs_a_new_sign_in_asks_for_one_without_a_connection()
    {
        AnnaWithMessages(7);
        (await _harness.Accounts.MarkNeedsSignInAsync(
            _harness.Account.Id, _harness.Accounts.Read(_harness.Account.Id).ProtectedSecret, CancellationToken.None)).ShouldBeTrue();

        (await FetchAsync(Reference("u2000:7"))).Status.ShouldBe(ChatStoredStatus.SignInRequired);

        _world.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancelled_read_is_unavailable_and_the_session_is_released()
    {
        AnnaWithMessages(7);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var fetch = await _harness.Reader.FetchStoredAsync(
            _harness.Account, MailboxCredential.AccessToken("{}"), Reference("u2000:7"), new HashSet<string>(), cancelled.Token);

        fetch.Status.ShouldBe(ChatStoredStatus.Unavailable);
        _world.OpenConnections.ShouldBe(0);
    }

    [Test]
    public async Task A_rotated_session_is_kept_when_a_message_is_read_again()
    {
        AnnaWithMessages(7);
        _world.SessionAfterDispose = [7, 7];

        await FetchAsync(Reference("u2000:7"));

        TelegramStoredSecret.TryParse(_harness.CredentialJson(), out var stored).ShouldBeTrue();
        stored!.Session.ShouldBe(new byte[] { 7, 7 });
    }

    private FakeTelegramChat AnnaWithMessages(int count)
    {
        var anna = _world.AddPrivate(2000, "Anna");
        for (var id = 1; id <= count; id++)
        {
            anna.Messages.Add(id % 2 == 0 ? Msg(id, FakeTelegram.SelfUserId, "own " + id, outgoing: true) : Msg(id, 2000, "text " + id));
        }

        return anna;
    }

    private Task<ChatStoredFetch> FetchAsync(MessageRef reference, IReadOnlySet<string>? excluded = null) =>
        _harness.Reader.FetchStoredAsync(
            _harness.Account, MailboxCredential.AccessToken("{}"), reference, excluded ?? new HashSet<string>(), CancellationToken.None);

    private MessageRef Reference(
        string externalId, ChatContext context = ChatContext.DirectMessage, string subject = "Anna", bool excludedFromAi = false,
        Guid? accountId = null) =>
        new()
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId ?? _harness.Account.Id, ExternalId = externalId, Platform = MessagePlatform.Telegram,
            ReceivedUtc = Connected.AddMinutes(1), ChatContext = context, Subject = subject, ExcludedFromAi = excludedFromAi,
        };

    private int PacedCalls() =>
        _world.Calls.Count(call => !call.StartsWith(FakeTelegramConnection.Connect, StringComparison.Ordinal));

    private static FakeTelegramMessage Msg(int id, long sender, string text, bool outgoing = false) =>
        new(id, Connected.AddMinutes(id), sender, text, Outgoing: outgoing);
}
