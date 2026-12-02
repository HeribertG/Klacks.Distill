// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Architecture;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The two database reads of the notification detector: the open notes with a deadline in a range (done and expired notes and notes
/// without a deadline stay out, both ends of the range count) and the status of the enabled accounts only. Both return ids and codes,
/// and the file never touches message references.
/// </summary>
[TestFixture]
public class OwnerNotificationConditionSourceTests
{
    private const int NoteLifetimeDays = 90;
    private const int ImapPort = 993;
    private const int SlackPort = 443;
    private const string SourceFileName = "OwnerNotificationConditionSource.cs";
    private const string MessageRefsToken = "MessageRefs";

    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 3);

    private Guid _accountId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _accountId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(Account(_accountId, SourceKind.Imap, enabled: true));
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task A_deadline_today_and_one_tomorrow_are_listed_and_both_ends_count()
    {
        var yesterday = await SeedNoteAsync(Today.AddDays(-1));
        var today = await SeedNoteAsync(Today);
        var tomorrow = await SeedNoteAsync(Today.AddDays(1));
        var dayAfter = await SeedNoteAsync(Today.AddDays(2));
        await using var context = TestDatabase.CreateContext();

        var found = await new OwnerNotificationConditionSource(context)
            .ListOpenDeadlinesAsync(Today, Today.AddDays(1), Now, CancellationToken.None);

        found.Select(item => item.NoteId).ShouldBe([today, tomorrow], ignoreOrder: true);
        found.Single(item => item.NoteId == today).Deadline.ShouldBe(Today);
        found.Single(item => item.NoteId == tomorrow).Deadline.ShouldBe(Today.AddDays(1));
        found.Select(item => item.NoteId).ShouldNotContain(yesterday);
        found.Select(item => item.NoteId).ShouldNotContain(dayAfter);
    }

    [Test]
    public async Task A_done_note_and_a_note_without_a_deadline_are_not_listed()
    {
        var open = await SeedNoteAsync(Today);
        await SeedNoteAsync(Today, note => note.DoneUtc = Now.AddHours(-1));
        await SeedNoteAsync(null);
        await using var context = TestDatabase.CreateContext();

        var found = await new OwnerNotificationConditionSource(context)
            .ListOpenDeadlinesAsync(Today, Today.AddDays(1), Now, CancellationToken.None);

        found.Select(item => item.NoteId).ShouldBe([open]);
    }

    [Test]
    public async Task A_note_kept_open_or_read_in_its_source_stays_listed_because_a_deadline_holds_it()
    {
        var kept = await SeedNoteAsync(Today, note => note.KeptOpenUtc = Now.AddHours(-1));
        var read = await SeedNoteAsync(Today, note => { note.SourceReadState = SourceReadState.Read; note.SourceReadUtc = Now.AddHours(-1); });
        await using var context = TestDatabase.CreateContext();

        var found = await new OwnerNotificationConditionSource(context)
            .ListOpenDeadlinesAsync(Today, Today.AddDays(1), Now, CancellationToken.None);

        found.Select(item => item.NoteId).ShouldBe([kept, read], ignoreOrder: true);
    }

    [Test]
    public async Task An_expired_note_is_not_listed_and_one_expiring_later_is()
    {
        await SeedNoteAsync(Today, note => note.ExpiresUtc = Now);
        var live = await SeedNoteAsync(Today, note => note.ExpiresUtc = Now.AddSeconds(1));
        await using var context = TestDatabase.CreateContext();

        var found = await new OwnerNotificationConditionSource(context)
            .ListOpenDeadlinesAsync(Today, Today.AddDays(1), Now, CancellationToken.None);

        found.Select(item => item.NoteId).ShouldBe([live]);
    }

    [Test]
    public async Task Only_enabled_accounts_are_listed_with_their_sign_in_flag_kind_and_error()
    {
        var needsSignIn = Guid.NewGuid();
        var disabled = Guid.NewGuid();
        await using (var seed = TestDatabase.CreateContext())
        {
            var failing = Account(needsSignIn, SourceKind.Slack, enabled: true);
            failing.AuthKind = SourceAuthKind.SlackUserToken;
            failing.ExternalTeamId = "T0TEAM";
            failing.ExternalUserId = "U0USER";
            failing.NeedsSignIn = true;
            failing.LastError = "SlackUnavailable";
            failing.LastSyncUtc = Now.AddMinutes(-5);
            seed.SourceAccounts.AddRange(failing, Account(disabled, SourceKind.Imap, enabled: false));
            await seed.SaveChangesAsync();
        }

        await using var context = TestDatabase.CreateContext();
        var found = await new OwnerNotificationConditionSource(context).ListEnabledAccountStatesAsync(CancellationToken.None);

        found.Select(item => item.AccountId).ShouldBe([_accountId, needsSignIn], ignoreOrder: true);
        var slack = found.Single(item => item.AccountId == needsSignIn);
        slack.Kind.ShouldBe(SourceKind.Slack);
        slack.NeedsSignIn.ShouldBeTrue();
        slack.LastError.ShouldBe("SlackUnavailable");
        slack.LastSyncUtc.ShouldBe(Now.AddMinutes(-5));
        found.Single(item => item.AccountId == _accountId).LastError.ShouldBeNull();
        found.Single(item => item.AccountId == _accountId).LastSyncUtc.ShouldBeNull();
    }

    [Test]
    public void The_condition_source_never_touches_message_references()
    {
        var source = File.ReadAllText(RepositoryPaths.ApiSourceFiles().Single(path => Path.GetFileName(path) == SourceFileName));

        source.ShouldNotContain(MessageRefsToken);
    }

    private async Task<Guid> SeedNoteAsync(DateOnly? deadline, Action<MessageNote>? configure = null)
    {
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = _accountId, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
            SenderName = "Anna", SenderAddress = "anna@example.org", Subject = "Subject", ReceivedUtc = Now, State = ProcessingState.Distilled,
            CreatedUtc = Now,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Kind = NoteKind.Notification,
            Reason = "Reason", Language = "en", CreatedUtc = Now, ExpiresUtc = Now.AddDays(NoteLifetimeDays), Deadline = deadline,
        };
        configure?.Invoke(note);
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
        return note.Id;
    }

    private static SourceAccount Account(Guid id, SourceKind kind, bool enabled) => new()
    {
        Id = id, Kind = kind, AuthKind = SourceAuthKind.Password, DisplayName = "Account", Host = "example.org",
        Port = kind == SourceKind.Imap ? ImapPort : SlackPort, UseSsl = true, UserName = "user", ProtectedSecret = "x", Folder = "INBOX",
        IsEnabled = enabled, CreatedUtc = Now,
    };
}
