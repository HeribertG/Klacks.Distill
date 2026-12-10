// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The recheck of one mail note on the owner's return (POST /api/notes/{id}/recheck) through the real application, with only the
/// mailbox faked: the answer is the note as the list shows it with the state the mailbox reports now (read, answered, deleted), the
/// route needs a session and the request guard, a note the mailbox would not be asked about is answered unchanged without a login,
/// the gate limits per note and in all, a mailbox that cannot be reached changes nothing and writes no account error.
/// </summary>
[TestFixture]
public class NoteRecheckApiTests
{
    private const string AccountsPath = "/api/source-accounts";
    private const string MessageId = "<recheck-marker@example.org>";
    private const int NoteLifetimeDays = 90;
    private const int Importance = 3;
    private const long FirstUid = 10;

    private FakeSourceReader _reader = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;
    private Guid _accountId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _factory = new DistillApiFactory(services => services.AddSingleton<ISourceReader>(_reader));
        _client = await _factory.CreateSignedInClientAsync();
        _accountId = await CreateMailAccountAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task A_mail_answered_since_steps_back_at_once_and_the_answer_is_the_listed_note()
    {
        var noteId = await SeedNoteAsync(FirstUid, expectedAction: "Reply to Anna");
        _reader.ReadStates[FirstUid] = SourceReadState.Read;
        _reader.AnsweredUids.Add(FirstUid);

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("messageRefId").GetGuid().ShouldBe(noteId);
        body.GetProperty("state").GetString().ShouldBe(nameof(NoteState.SteppedBack));
        body.GetProperty("stateReason").GetString().ShouldBe(nameof(NoteStateReason.AnsweredInSource));
        body.GetProperty("sourceReadState").GetString().ShouldBe(nameof(SourceReadState.Read));
        _reader.ReceivedRecheckRequests.ShouldHaveSingleItem().CheckUids.ShouldBe([FirstUid]);
        _reader.FetchedUids.ShouldBeEmpty();
        var stored = await NoteAsync(noteId);
        stored.SourceAnswered.ShouldBeTrue();
        stored.SourceReadState.ShouldBe(SourceReadState.Read);
    }

    [Test]
    public async Task A_mail_deleted_since_is_looked_up_in_the_trash_by_its_message_id_and_steps_back_as_deleted()
    {
        var noteId = await SeedNoteAsync(FirstUid, expectedAction: "Reply to Anna");
        _reader.TrashedMessageIds.Add(InternetMessageIdRule.Normalize(MessageId)!);

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("stateReason").GetString().ShouldBe(nameof(NoteStateReason.DeletedInSource));
        _reader.ReceivedRecheckRequests.ShouldHaveSingleItem().TrashCheckMessageIds!.Keys.ShouldBe([FirstUid]);
        (await NoteAsync(noteId)).SourceReadState.ShouldBe(SourceReadState.Deleted);
    }

    [Test]
    public async Task Without_a_session_the_route_answers_401_and_asks_no_mailbox()
    {
        var noteId = await SeedNoteAsync(FirstUid);
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.PostAsync($"/api/notes/{noteId}/recheck", null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        _reader.ReceivedRecheckRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_the_request_guard_header_the_route_is_refused()
    {
        var noteId = await SeedNoteAsync(FirstUid);
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        (await unguarded.PostAsync($"/api/notes/{noteId}/recheck", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        _reader.ReceivedRecheckRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task An_unknown_note_is_404_and_a_chat_note_is_422_both_without_a_login()
    {
        var chatNoteId = await SeedChatNoteAsync();

        (await RecheckAsync(Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var chat = await RecheckAsync(chatNoteId);

        chat.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        JsonDocument.Parse(await chat.Content.ReadAsStringAsync()).RootElement.GetProperty("kind").GetString().ShouldBe("NotMailNote");
        _reader.ReceivedRecheckRequests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_note_done_or_of_an_account_with_both_switches_off_is_answered_unchanged_without_a_login()
    {
        var doneId = await SeedNoteAsync(FirstUid, done: true);
        var otherId = await SeedNoteAsync(FirstUid + 1);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.SourceAccounts.Where(account => account.Id == _accountId).ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.StepBackWhenRead, false).SetProperty(account => account.StepBackWhenAnswered, false));
        }

        _reader.AnsweredUids.Add(FirstUid + 1);
        _reader.ReadStates[FirstUid + 1] = SourceReadState.Read;

        (await RecheckAsync(doneId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var other = await RecheckAsync(otherId);

        other.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await other.Content.ReadAsStringAsync()).RootElement.GetProperty("state").GetString().ShouldBe(nameof(NoteState.Open));
        _reader.ReceivedRecheckRequests.ShouldBeEmpty();
        (await NoteAsync(otherId)).SourceAnswered.ShouldBeFalse();
    }

    [Test]
    public async Task A_second_recheck_of_the_same_note_within_its_seconds_is_429_with_retry_after_and_no_second_login()
    {
        var noteId = await SeedNoteAsync(FirstUid);

        (await RecheckAsync(noteId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var again = await RecheckAsync(noteId);

        again.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        again.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(1, NoteRecheckDefaults.MinSecondsPerNote);
        _reader.ReceivedRecheckRequests.Count.ShouldBe(1);
    }

    [Test]
    public async Task More_rechecks_than_the_minute_allows_are_refused_with_429_across_notes()
    {
        var ids = new List<Guid>();
        for (var index = 0; index <= NoteRecheckDefaults.MaxPerWindow; index++)
        {
            ids.Add(await SeedNoteAsync(FirstUid + index));
        }

        foreach (var id in ids.Take(NoteRecheckDefaults.MaxPerWindow))
        {
            (await RecheckAsync(id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await RecheckAsync(ids[^1])).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        _reader.ReceivedRecheckRequests.Count.ShouldBe(NoteRecheckDefaults.MaxPerWindow);
    }

    [Test]
    public async Task A_mailbox_that_cannot_be_reached_changes_nothing_and_writes_no_account_error()
    {
        var noteId = await SeedNoteAsync(FirstUid);
        _reader.FailingAccounts.Add(_accountId);

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("state").GetString().ShouldBe(nameof(NoteState.Open));
        (await NoteAsync(noteId)).SourceReadState.ShouldBe(SourceReadState.Unknown);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == _accountId)).LastError.ShouldBeNull();
        _factory.Logs.Messages.ShouldNotContain(message => message.Contains("recheck-marker", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_note_already_deleted_is_answered_unchanged_without_a_login()
    {
        var noteId = await SeedNoteAsync(FirstUid);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.MessageNotes.Where(note => note.MessageRefId == noteId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(note => note.SourceReadState, SourceReadState.Deleted)
                    .SetProperty(note => note.SourceReadUtc, DateTime.UtcNow));
        }

        var response = await RecheckAsync(noteId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("stateReason").GetString()
            .ShouldBe(nameof(NoteStateReason.DeletedInSource));
        _reader.ReceivedRecheckRequests.ShouldBeEmpty();
        (await NoteAsync(noteId)).SourceReadState.ShouldBe(SourceReadState.Deleted);
    }

    [Test]
    public async Task A_refused_password_login_holds_the_account_so_no_other_note_of_it_logs_in_again()
    {
        var firstId = await SeedNoteAsync(FirstUid);
        var secondId = await SeedNoteAsync(FirstUid + 1);
        _reader.RecheckPasswordRejected = true;

        (await RecheckAsync(firstId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var second = await RecheckAsync(secondId);

        second.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        second.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(
            NoteRecheckDefaults.AccountHoldSecondsAfterRefusedLogin - NoteRecheckDefaults.WindowSeconds, NoteRecheckDefaults.AccountHoldSecondsAfterRefusedLogin);
        _reader.ReceivedRecheckRequests.Count.ShouldBe(1);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == _accountId)).LastError.ShouldBeNull();
    }

    private Task<HttpResponseMessage> RecheckAsync(Guid noteId) => _client.PostAsync($"/api/notes/{noteId}/recheck", null);

    private async Task<Guid> CreateMailAccountAsync()
    {
        var body = new { displayName = "Mail", host = "imap.recheck.example", port = 993, useSsl = true, userName = "me", password = "secret" };
        var created = await _client.PostAsJsonAsync(AccountsPath, body);
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        var id = Guid.Parse((await created.Content.ReadAsStringAsync()).Trim('"'));
        await using var context = TestDatabase.CreateContext();
        await context.SourceAccounts.Where(account => account.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.UidValidity, FakeSourceReader.UidValidity));
        return id;
    }

    private async Task<Guid> SeedNoteAsync(long uid, string? expectedAction = null, bool done = false)
    {
        var now = DateTime.UtcNow;
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = _accountId, ExternalId = ExternalMessageId.Build(FakeSourceReader.UidValidity, uid),
            Platform = MessagePlatform.Mail, SenderName = "Anna", SenderAddress = "anna@example.org", Subject = "Subject",
            ReceivedUtc = now, State = ProcessingState.Distilled, CreatedUtc = now, InternetMessageId = MessageId,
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

    private static async Task<Guid> SeedChatNoteAsync()
    {
        var now = DateTime.UtcNow;
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon",
            Host = "social.example", Port = 443, UseSsl = true, UserName = "u", ProtectedSecret = "secret", IsEnabled = true,
            CreatedUtc = now, ExternalUserId = "109",
        };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "109:1", Platform = MessagePlatform.Mastodon, ChatContext = ChatContext.DirectMessage,
            SenderName = "Anna", SenderAddress = "U1", Subject = "Subject", ReceivedUtc = now, State = ProcessingState.Distilled, CreatedUtc = now,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = Importance,
            Kind = NoteKind.Request, Reason = "Reason", Language = "en", CreatedUtc = now, ExpiresUtc = now.AddDays(NoteLifetimeDays),
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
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
