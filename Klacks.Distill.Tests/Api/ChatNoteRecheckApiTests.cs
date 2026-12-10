// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The recheck of one Telegram or Slack note on the owner's return (feature F37, POST /api/notes/{id}/recheck) through the real
/// application, with only the read-state check of the chat source faked: the answer is the note with the state the source reports now,
/// a note the pass would not ask about is answered without a call, the gate limits per note, a refused token holds the account and
/// writes nothing, and a note of another chat kind is 422 without a call.
/// </summary>
[TestFixture]
public class ChatNoteRecheckApiTests
{
    private const int NoteLifetimeDays = 90;
    private const int Importance = 3;
    private const string SlackDirectId = "D0CONV01:1.000001";
    private const string SlackOtherId = "D0CONV01:1.000002";
    private const string TelegramId = "u2000:5";

    private FakeChatReadStateReader _reader = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeChatReadStateReader();
        _factory = new DistillApiFactory(services => services.AddScoped<IChatReadStateReader>(_ => _reader));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task A_slack_message_answered_since_steps_back_at_once_also_with_a_task()
    {
        var account = await SeedSlackAccountAsync();
        var noteId = await SeedNoteAsync(account, SlackDirectId, MessagePlatform.Slack, expectedAction: "Reply to Anna");
        _reader.ReadStates[SlackDirectId] = SourceReadState.Read;
        _reader.Answered.Add(SlackDirectId);

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("state").GetString().ShouldBe(nameof(NoteState.SteppedBack));
        body.GetProperty("stateReason").GetString().ShouldBe(nameof(NoteStateReason.AnsweredInSource));
        var request = _reader.Requests.ShouldHaveSingleItem();
        request.AccountId.ShouldBe(account);
        request.Candidates.ShouldHaveSingleItem().ExternalId.ShouldBe(SlackDirectId);
        request.Candidates[0].ChatContext.ShouldBe(ChatContext.DirectMessage);
        var stored = await NoteAsync(noteId);
        stored.SourceAnswered.ShouldBeTrue();
        stored.SourceReadState.ShouldBe(SourceReadState.Read);
    }

    [Test]
    public async Task A_telegram_message_read_since_steps_back_as_read_and_one_with_a_task_stays_open()
    {
        var account = await SeedTelegramAccountAsync();
        var plainId = await SeedNoteAsync(account, TelegramId, MessagePlatform.Telegram);
        var heldId = await SeedNoteAsync(account, "u2000:6", MessagePlatform.Telegram, expectedAction: "Call back");
        _reader.ReadStates[TelegramId] = SourceReadState.Read;
        _reader.ReadStates["u2000:6"] = SourceReadState.Read;

        var plain = JsonDocument.Parse(await (await RecheckAsync(plainId)).Content.ReadAsStringAsync()).RootElement;
        var held = JsonDocument.Parse(await (await RecheckAsync(heldId)).Content.ReadAsStringAsync()).RootElement;

        plain.GetProperty("stateReason").GetString().ShouldBe(nameof(NoteStateReason.ReadInSource));
        held.GetProperty("state").GetString().ShouldBe(nameof(NoteState.Open));
        held.GetProperty("stateReason").GetString().ShouldBe(nameof(NoteStateReason.HeldByAction));
        (await NoteAsync(heldId)).SourceReadState.ShouldBe(SourceReadState.Read);
    }

    [Test]
    public async Task A_note_of_a_chat_kind_without_read_state_is_422_without_a_call()
    {
        var account = await SeedAccountAsync(SourceKind.Mastodon, SourceAuthKind.MastodonToken, "token");
        var noteId = await SeedNoteAsync(account, "109:1", MessagePlatform.Mastodon);

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        _reader.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_done_note_or_one_of_an_account_with_both_switches_off_is_answered_unchanged_without_a_call()
    {
        var account = await SeedSlackAccountAsync();
        var doneId = await SeedNoteAsync(account, SlackDirectId, MessagePlatform.Slack, done: true);
        var other = await SeedSlackAccountAsync(stepBack: false);
        var offId = await SeedNoteAsync(other, SlackOtherId, MessagePlatform.Slack);

        (await RecheckAsync(doneId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RecheckAsync(offId)).StatusCode.ShouldBe(HttpStatusCode.OK);

        _reader.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_recheck_of_the_same_note_within_the_per_note_limit_is_429()
    {
        var account = await SeedSlackAccountAsync();
        var noteId = await SeedNoteAsync(account, SlackDirectId, MessagePlatform.Slack);

        (await RecheckAsync(noteId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var second = await RecheckAsync(noteId);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        _reader.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_refused_token_holds_the_account_and_writes_neither_the_note_nor_the_account()
    {
        var account = await SeedSlackAccountAsync();
        var firstId = await SeedNoteAsync(account, SlackDirectId, MessagePlatform.Slack);
        var secondId = await SeedNoteAsync(account, SlackOtherId, MessagePlatform.Slack);
        _reader.SignInRefused = true;

        (await RecheckAsync(firstId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var second = await RecheckAsync(secondId);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        _reader.Requests.Count.ShouldBe(1);
        (await NoteAsync(firstId)).SourceCheckedUtc.ShouldBeNull();
        await using var context = TestDatabase.CreateContext();
        var stored = await context.SourceAccounts.AsNoTracking().SingleAsync(row => row.Id == account);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_source_that_fails_changes_nothing_and_the_stored_note_is_answered()
    {
        var account = await SeedSlackAccountAsync();
        var noteId = await SeedNoteAsync(account, SlackDirectId, MessagePlatform.Slack);
        _reader.Throws = true;

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("state").GetString()
            .ShouldBe(nameof(NoteState.Open));
        (await NoteAsync(noteId)).SourceReadState.ShouldBe(SourceReadState.Unknown);
    }

    private Task<HttpResponseMessage> RecheckAsync(Guid noteId) => _client.PostAsync($"/api/notes/{noteId}/recheck", null);

    private Task<Guid> SeedSlackAccountAsync(bool stepBack = true) =>
        SeedAccountAsync(SourceKind.Slack, SourceAuthKind.SlackUserToken, "xoxp-recheck-token", stepBack, stepBack ? "U0SELF01" : "U0SELF02");

    private Task<Guid> SeedTelegramAccountAsync() =>
        SeedAccountAsync(
            SourceKind.Telegram, SourceAuthKind.TelegramSession, TelegramStoredSecret.From("hash", [1, 2, 3]).Serialize(), true, "1000");

    private async Task<Guid> SeedAccountAsync(
        SourceKind kind, SourceAuthKind authKind, string secret, bool stepBack = true, string? externalUserId = null)
    {
        var protector = _factory.Services.GetRequiredService<ISecretProtector>();
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = authKind, DisplayName = kind.ToString(), Host = "chat.example",
            Port = 443, UseSsl = true, UserName = "me", ProtectedSecret = protector.Protect(secret), IsEnabled = true, CreatedUtc = DateTime.UtcNow,
            ExternalTeamId = "T0TEAM01", ExternalUserId = externalUserId ?? "109", TelegramApiId = kind == SourceKind.Telegram ? 12345 : null,
            StepBackWhenRead = stepBack, StepBackWhenAnswered = stepBack,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private static async Task<Guid> SeedNoteAsync(
        Guid accountId, string externalId, MessagePlatform platform, string? expectedAction = null, bool done = false)
    {
        var now = DateTime.UtcNow;
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = platform,
            ChatContext = ChatContext.DirectMessage, SenderName = "Anna", SenderAddress = "U1", Subject = "Subject", ReceivedUtc = now,
            State = ProcessingState.Distilled, CreatedUtc = now,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = Importance,
            Kind = NoteKind.Request, Reason = "Reason", Language = "en", CreatedUtc = now, ExpiresUtc = now.AddDays(NoteLifetimeDays),
            ExpectedAction = expectedAction, DoneUtc = done ? now : null,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
        return reference.Id;
    }

    private static async Task<MessageNote> NoteAsync(Guid messageRefId)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.AsNoTracking().SingleAsync(note => note.MessageRefId == messageRefId);
    }
}
