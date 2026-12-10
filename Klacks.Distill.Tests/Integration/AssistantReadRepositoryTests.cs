// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.Json;
using Klacks.Distill.Api.Application.Assistant.Resources;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The model-facing read repository against the guarded test database (<c>distill_test</c>, see <c>TestDatabase</c>): every query
/// applies the AI exclusion of the reference and the effective mode of its account, withholds a preview gist, never carries ids or
/// links of the source, caps its lists, and agrees with <see cref="NoteStateRule"/> on the state of a note.
/// </summary>
[TestFixture]
public class AssistantReadRepositoryTests
{
    private const string PreviewMarker = "PREVIEW-GIST-MARKER-71c2";
    private const string ExternalIdMarker = "EXTERNAL-ID-MARKER-18ab";
    private const string MessageIdMarker = "INTERNET-MESSAGE-ID-MARKER-4d90";
    private const string ServiceReasonMarker = "SERVICE-REASON-MARKER-b6e3";
    private const string AccountUserMarker = "account-user-marker";
    private const string AccountHostMarker = "mail.account-host-marker.example";
    private const int ListedNotes = 25;
    private const int NoteLifetimeDays = 90;
    private const int ImapPort = 993;
    private const int HttpsPort = 443;
    private const int LowImportance = 2;
    private const int HighImportance = 5;
    private const int Attempts = 3;
    private const int WindowMinutes = 10;

    private static readonly DateTime Start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private static readonly string[] ForbiddenMembers =
    [
        "ExternalId", "InternetMessageId", "OpenUrl", "Url", "Host", "UserName", "ServiceReason", "ChatContext", "ChatThreadTs",
        "ProtectedSecret",
    ];

    private Guid _mailId;
    private Guid _slackId;
    private Guid _slackNotifyOnlyId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _mailId = Guid.NewGuid();
        _slackId = Guid.NewGuid();
        _slackNotifyOnlyId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(
            MailAccount(_mailId, "Mailbox"),
            SlackAccount(_slackId, "Slack", SourceProcessingMode.Distill, "T0AAAA01", "U0AAAA01", "anna"),
            SlackAccount(_slackNotifyOnlyId, "Slack quiet", SourceProcessingMode.NotifyOnly, "T0BBBB01", "U0BBBB01", "berta"));
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task The_fact_reader_returns_only_visible_given_notes_with_the_fact()
    {
        var done = await SeedNoteAsync(_mailId, "Done", configureNote: note => note.DoneUtc = Start);
        var open = await SeedNoteAsync(_mailId, "Open");
        var otherDone = await SeedNoteAsync(_mailId, "Other done", configureNote: note => note.DoneUtc = Start);
        var excludedDone = await SeedNoteAsync(
            _mailId, "Excluded done", reference => reference.ExcludedFromAi = true, configureNote: note => note.DoneUtc = Start);
        var keptOpen = await SeedNoteAsync(_mailId, "Kept open", configureNote: note => note.KeptOpenUtc = Start);

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.ListNoteIdsWithFactAsync([done, open, excludedDone, keptOpen, Guid.NewGuid()], NoteFact.Done, CancellationToken.None))
                .ShouldBe([done]);
            (await repository.ListNoteIdsWithFactAsync([done, keptOpen], NoteFact.KeptOpen, CancellationToken.None)).ShouldBe([keptOpen]);
            otherDone.ShouldNotBe(done);
        }
    }

    [Test]
    public async Task An_excluded_reference_never_appears()
    {
        var kept = await SeedNoteAsync(_mailId, "Kept");
        var excluded = await SeedNoteAsync(_mailId, "Excluded", reference => reference.ExcludedFromAi = true);
        await SeedStateAsync(_mailId, ProcessingState.Failed, "Failed kept");
        await SeedStateAsync(_mailId, ProcessingState.Failed, "Failed excluded", excludedFromAi: true);
        await SeedStateAsync(_mailId, ProcessingState.Bulk, "Bulk kept");
        await SeedStateAsync(_mailId, ProcessingState.Bulk, "Bulk excluded", excludedFromAi: true);

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Id).ShouldBe([kept]);
            (await repository.SearchNotesAsync("Excluded", new AssistantNoteQuery(), CancellationToken.None)).ShouldBeEmpty();
            (await repository.FindNoteAsync(excluded, CancellationToken.None)).ShouldBeNull();
            (await repository.FindNoteAsync(kept, CancellationToken.None)).ShouldNotBeNull();
            (await repository.ListFailedAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).Select(item => item.Subject)
                .ShouldBe(["Failed kept"]);
            (await repository.ListBulkAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).Select(item => item.Subject)
                .ShouldBe(["Bulk kept"]);
            (await repository.CountNotesByStateAsync(CancellationToken.None)).Open.ShouldBe(1);
        }
    }

    [Test]
    public async Task A_note_of_an_account_now_in_notify_only_never_appears()
    {
        var chatNote = await SeedNoteAsync(_slackId, "Chat in distill mode");
        var quietNote = await SeedNoteAsync(_slackNotifyOnlyId, "Chat switched to notify only");
        await SeedStateAsync(_slackNotifyOnlyId, ProcessingState.Failed, "Failed quiet");
        await SeedStateAsync(_slackNotifyOnlyId, ProcessingState.Bulk, "Bulk quiet");

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Id).ShouldBe([chatNote]);
            (await repository.SearchNotesAsync("switched", new AssistantNoteQuery(), CancellationToken.None)).ShouldBeEmpty();
            (await repository.FindNoteAsync(quietNote, CancellationToken.None)).ShouldBeNull();
            (await repository.ListFailedAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).ShouldBeEmpty();
            (await repository.ListBulkAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).ShouldBeEmpty();
            (await repository.CountNotesByStateAsync(CancellationToken.None)).Open.ShouldBe(1);
        }
    }

    [Test]
    public async Task A_preview_gist_is_withheld_but_the_note_metadata_stays()
    {
        var preview = await SeedNoteAsync(
            _slackId, "Preview note", configureNote: note =>
            {
                note.WithoutAi = true;
                note.GistKind = NoteGistKind.Preview;
                note.Gist = PreviewMarker;
                note.Topic = "Visible topic";
            });
        var template = await SeedNoteAsync(
            _slackId, "Template note", configureNote: note =>
            {
                note.WithoutAi = true;
                note.GistKind = NoteGistKind.Template;
                note.Gist = "Template sentence";
            });
        var label = await SeedNoteAsync(
            _slackId, "Label note", configureNote: note =>
            {
                note.WithoutAi = true;
                note.GistKind = NoteGistKind.ContentLabel;
                note.Gist = "preview.photo";
            });
        var summary = await SeedNoteAsync(_slackId, "Summary note", configureNote: note => note.Gist = "Summary sentence");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var items = (await repository.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).ToDictionary(item => item.Id);

            items[preview].Gist.ShouldBeNull();
            items[preview].GistWithheld.ShouldBeTrue();
            items[preview].Topic.ShouldBe("Visible topic");
            items[preview].Subject.ShouldBe("Preview note");
            items[template].Gist.ShouldBe("Template sentence");
            items[label].Gist.ShouldBe("preview.photo");
            items[summary].Gist.ShouldBe("Summary sentence");
            items.Values.Where(item => item.Id != preview).ShouldAllBe(item => !item.GistWithheld);
            (await repository.FindNoteAsync(preview, CancellationToken.None))!.Gist.ShouldBeNull();
            JsonSerializer.Serialize(items.Values).ShouldNotContain(PreviewMarker);
        }
    }

    [Test]
    public async Task A_search_never_matches_a_withheld_preview_gist()
    {
        await SeedNoteAsync(
            _slackId, "Preview note", configureNote: note =>
            {
                note.WithoutAi = true;
                note.GistKind = NoteGistKind.Preview;
                note.Gist = PreviewMarker;
            });
        await SeedNoteAsync(_slackId, "Summary note", configureNote: note => note.Gist = "Contains the word hedgehog");

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.SearchNotesAsync(PreviewMarker, new AssistantNoteQuery(), CancellationToken.None)).ShouldBeEmpty();
            (await repository.SearchNotesAsync("hedgehog", new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Subject)
                .ShouldBe(["Summary note"]);
        }
    }

    [Test]
    public async Task External_id_message_id_and_open_links_are_not_in_the_item()
    {
        var id = await SeedNoteAsync(
            _mailId, "Marked", reference =>
            {
                reference.ExternalId = ExternalIdMarker;
                reference.InternetMessageId = MessageIdMarker;
                reference.ServiceKey = KnownServices.GitHubKey;
                reference.ServiceAuthenticity = ServiceAuthenticity.Verified;
                reference.ServiceReason = ServiceReasonMarker;
            });
        await SeedStateAsync(_mailId, ProcessingState.Failed, "Failed marked", externalId: ExternalIdMarker + "-f");
        await SeedStateAsync(_mailId, ProcessingState.Bulk, "Bulk marked", externalId: ExternalIdMarker + "-b");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var notes = await repository.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None);
            var found = await repository.FindNoteAsync(id, CancellationToken.None);
            var failed = await repository.ListFailedAsync(AssistantDefaults.MaxListItems, CancellationToken.None);
            var bulk = await repository.ListBulkAsync(AssistantDefaults.MaxListItems, CancellationToken.None);

            var serialised = JsonSerializer.Serialize<object>(new object[] { notes, found!, failed, bulk });
            serialised.ShouldNotContain(ExternalIdMarker);
            serialised.ShouldNotContain(MessageIdMarker);
            serialised.ShouldNotContain(ServiceReasonMarker);
            serialised.ShouldNotContain(AccountUserMarker);
            serialised.ShouldNotContain("imap.example.org");
        }

        foreach (var type in new[] { typeof(AssistantNoteItem), typeof(AssistantFailedItem), typeof(AssistantBulkItem) })
        {
            type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Select(property => property.Name)
                .Intersect(ForbiddenMembers).ShouldBeEmpty(type.Name);
        }
    }

    [Test]
    public async Task A_verified_service_key_is_carried_and_a_failed_verdict_is_not()
    {
        var verified = await SeedNoteAsync(
            _mailId, "From the service", reference =>
            {
                reference.ServiceKey = KnownServices.GitHubKey;
                reference.ServiceAuthenticity = ServiceAuthenticity.Verified;
            });
        var forged = await SeedNoteAsync(
            _mailId, "Pretends to be the service", reference =>
            {
                reference.ServiceKey = KnownServices.GitHubKey;
                reference.ServiceAuthenticity = ServiceAuthenticity.Failed;
            });
        var plain = await SeedNoteAsync(_mailId, "Ordinary");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var items = (await repository.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).ToDictionary(item => item.Id);

            items[verified].ServiceKey.ShouldBe(KnownServices.GitHubKey);
            items[forged].ServiceKey.ShouldBeNull();
            items[plain].ServiceKey.ShouldBeNull();
        }
    }

    [Test]
    public async Task Search_requires_every_word()
    {
        await SeedNoteAsync(_mailId, "Invoice March", configureNote: note => note.Topic = "Alpha beta");
        await SeedNoteAsync(_mailId, "Invoice April", configureNote: note => note.ExpectedAction = "Pay the beta bill");
        await SeedNoteAsync(_mailId, "Other", configureNote: note => note.Topic = "Alpha only");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var both = await repository.SearchNotesAsync("alpha BETA", new AssistantNoteQuery(), CancellationToken.None);
            var inSubject = await repository.SearchNotesAsync("invoice april", new AssistantNoteQuery(), CancellationToken.None);
            var none = await repository.SearchNotesAsync("alpha gamma", new AssistantNoteQuery(), CancellationToken.None);
            var wildcard = await repository.SearchNotesAsync("%", new AssistantNoteQuery(), CancellationToken.None);

            both.Select(item => item.Subject).ShouldBe(["Invoice March"]);
            inSubject.Select(item => item.Subject).ShouldBe(["Invoice April"]);
            none.ShouldBeEmpty();
            wildcard.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task Search_uses_at_most_five_terms_and_matches_every_wildcard_character_literally()
    {
        await SeedNoteAsync(_mailId, "Five terms", configureNote: note => note.Topic = "alpha bravo charlie delta echo");
        await SeedNoteAsync(_mailId, "Percent", configureNote: note => note.Topic = "100% sure");
        await SeedNoteAsync(_mailId, "Underscore", configureNote: note => note.Topic = "snake_case");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var sixth = await repository.SearchNotesAsync("alpha bravo charlie delta echo nowhere-to-be-found", new AssistantNoteQuery(), CancellationToken.None);
            var percent = await repository.SearchNotesAsync("%", new AssistantNoteQuery(), CancellationToken.None);
            var underscore = await repository.SearchNotesAsync("_", new AssistantNoteQuery(), CancellationToken.None);
            var backslash = await repository.SearchNotesAsync("\\", new AssistantNoteQuery(), CancellationToken.None);
            var mixed = await repository.SearchNotesAsync("% _ \\ alpha bravo", new AssistantNoteQuery(), CancellationToken.None);

            sixth.Select(item => item.Subject).ShouldBe(["Five terms"]);
            percent.Select(item => item.Subject).ShouldBe(["Percent"]);
            underscore.Select(item => item.Subject).ShouldBe(["Underscore"]);
            backslash.ShouldBeEmpty();
            mixed.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task Search_covers_sender_name_and_account_name_but_a_blank_search_finds_nothing()
    {
        await SeedNoteAsync(_mailId, "Subject one", reference => reference.SenderName = "Zelda Quartz");
        await SeedNoteAsync(_slackId, "Subject two");

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.SearchNotesAsync("quartz", new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Subject)
                .ShouldBe(["Subject one"]);
            (await repository.SearchNotesAsync("slack", new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Subject)
                .ShouldBe(["Subject two"]);
            (await repository.SearchNotesAsync("   ", new AssistantNoteQuery(), CancellationToken.None)).ShouldBeEmpty();
        }
    }

    [Test]
    public async Task Take_is_capped_at_twenty()
    {
        for (var index = 0; index < ListedNotes; index++)
        {
            await SeedNoteAsync(_mailId, $"Note {index}", receivedUtc: Start.AddMinutes(index), configureNote: note => note.Topic = "common");
        }

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.ListNotesAsync(new AssistantNoteQuery { Take = 1000 }, CancellationToken.None)).Count
                .ShouldBe(AssistantDefaults.MaxListItems);
            (await repository.ListNotesAsync(new AssistantNoteQuery { Take = 5 }, CancellationToken.None)).Count.ShouldBe(5);
            (await repository.ListNotesAsync(new AssistantNoteQuery { Take = 0 }, CancellationToken.None)).Count.ShouldBe(1);
            (await repository.ListNotesAsync(new AssistantNoteQuery { Take = -4 }, CancellationToken.None)).Count.ShouldBe(1);
            (await repository.SearchNotesAsync("common", new AssistantNoteQuery { Take = 1000 }, CancellationToken.None)).Count
                .ShouldBe(AssistantDefaults.MaxListItems);
            (await repository.CountNotesByStateAsync(CancellationToken.None)).Open.ShouldBe(ListedNotes);
        }

        for (var index = 0; index < ListedNotes; index++)
        {
            await SeedStateAsync(_mailId, ProcessingState.Failed, $"Failed {index}", receivedUtc: Start.AddMinutes(index));
            await SeedStateAsync(_mailId, ProcessingState.Bulk, $"Bulk {index}", receivedUtc: Start.AddMinutes(index));
        }

        var second = NewRepository(out var secondContext);
        await using (secondContext)
        {
            (await second.ListFailedAsync(1000, CancellationToken.None)).Count.ShouldBe(AssistantDefaults.MaxListItems);
            (await second.ListBulkAsync(1000, CancellationToken.None)).Count.ShouldBe(AssistantDefaults.MaxListItems);
            (await second.ListFailedAsync(3, CancellationToken.None)).Select(item => item.Subject)
                .ShouldBe(["Failed 24", "Failed 23", "Failed 22"]);
        }
    }

    [Test]
    public async Task Each_filter_narrows_the_list_and_the_default_is_the_open_tab_by_importance()
    {
        var low = await SeedNoteAsync(_mailId, "Low", receivedUtc: Start.AddHours(1), configureNote: note => note.Importance = LowImportance);
        var highRequest = await SeedNoteAsync(
            _mailId, "High request", receivedUtc: Start.AddHours(2), configureNote: note =>
            {
                note.Importance = HighImportance;
                note.Kind = NoteKind.Request;
                note.Deadline = new DateOnly(2026, 12, 1);
            });
        var slack = await SeedNoteAsync(_slackId, "Chat", receivedUtc: Start.AddHours(3), configureNote: note => note.Kind = NoteKind.Reply);
        var done = await SeedNoteAsync(_mailId, "Done", receivedUtc: Start.AddHours(4), configureNote: note => note.DoneUtc = Start);

        var repository = NewRepository(out var context);
        await using (context)
        {
            async Task<List<Guid>> ListAsync(AssistantNoteQuery query) =>
                (await repository.ListNotesAsync(query, CancellationToken.None)).Select(item => item.Id).ToList();

            (await ListAsync(new AssistantNoteQuery())).ShouldBe([highRequest, slack, low]);
            (await ListAsync(new AssistantNoteQuery { Sort = NoteSort.Received })).ShouldBe([slack, highRequest, low]);
            (await ListAsync(new AssistantNoteQuery { State = NoteStateFilter.Done })).ShouldBe([done]);
            (await ListAsync(new AssistantNoteQuery { State = NoteStateFilter.All })).Count.ShouldBe(4);
            (await ListAsync(new AssistantNoteQuery { MinImportance = HighImportance })).ShouldBe([highRequest]);
            (await ListAsync(new AssistantNoteQuery { Kind = NoteKind.Reply })).ShouldBe([slack]);
            (await ListAsync(new AssistantNoteQuery { AccountId = _slackId })).ShouldBe([slack]);
            (await ListAsync(new AssistantNoteQuery { HasDeadline = true })).ShouldBe([highRequest]);
            (await ListAsync(new AssistantNoteQuery { HasDeadline = false, Sort = NoteSort.Received })).ShouldBe([slack, low]);
            (await ListAsync(new AssistantNoteQuery { ReceivedSinceUtc = Start.AddHours(2), Sort = NoteSort.Received }))
                .ShouldBe([slack, highRequest]);
            (await ListAsync(new AssistantNoteQuery { ReceivedBeforeUtc = Start.AddHours(2) })).ShouldBe([low]);
        }
    }

    [Test]
    public async Task The_counts_follow_the_state_rule_and_leave_out_excluded_and_notify_only_notes()
    {
        await SeedNoteAsync(_mailId, "Open");
        await SeedNoteAsync(_mailId, "Done", configureNote: note => note.DoneUtc = Start);
        await SeedNoteAsync(
            _mailId, "Stepped back", configureNote: note =>
            {
                note.SourceReadState = SourceReadState.Read;
                note.SourceReadUtc = Start;
            });
        await SeedNoteAsync(_mailId, "Excluded open", reference => reference.ExcludedFromAi = true);
        await SeedNoteAsync(_slackNotifyOnlyId, "Quiet open");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var counts = await repository.CountNotesByStateAsync(CancellationToken.None);

            counts.Open.ShouldBe(1);
            counts.SteppedBack.ShouldBe(1);
            counts.Done.ShouldBe(2);
        }
    }

    [Test]
    public async Task Count_notes_counts_by_state_kind_importance_and_day_and_excludes_ineligible_notes()
    {
        await SeedNoteAsync(_mailId, "Open request", receivedUtc: Start, configureNote: note =>
        {
            note.Kind = NoteKind.Request;
            note.Importance = HighImportance;
        });
        await SeedNoteAsync(_mailId, "Open low", receivedUtc: Start.AddHours(1), configureNote: note => note.Importance = LowImportance);
        await SeedNoteAsync(_mailId, "Done request", receivedUtc: Start.AddHours(2), configureNote: note =>
        {
            note.Kind = NoteKind.Request;
            note.DoneUtc = Start;
        });
        await SeedNoteAsync(_mailId, "Yesterday", receivedUtc: Start.AddDays(-1));
        await SeedNoteAsync(_mailId, "Excluded", reference => reference.ExcludedFromAi = true, receivedUtc: Start);
        await SeedNoteAsync(_slackNotifyOnlyId, "Quiet", receivedUtc: Start);

        var repository = NewRepository(out var context);
        await using (context)
        {
            var today = new AssistantNoteQuery { ReceivedSinceUtc = Start.Date, ReceivedBeforeUtc = Start.Date.AddDays(1) };

            (await repository.CountNotesByStateAsync(today, CancellationToken.None)).ShouldBe(new AssistantNoteCounts(2, 0, 1));
            (await repository.CountNotesByStateAsync(today with { State = NoteStateFilter.Done }, CancellationToken.None))
                .ShouldBe(new AssistantNoteCounts(2, 0, 1));
            (await repository.CountNotesByStateAsync(today with { Kind = NoteKind.Request }, CancellationToken.None))
                .ShouldBe(new AssistantNoteCounts(1, 0, 1));
            (await repository.CountNotesByStateAsync(today with { MinImportance = HighImportance }, CancellationToken.None))
                .ShouldBe(new AssistantNoteCounts(1, 0, 0));
            (await repository.CountNotesByStateAsync(CancellationToken.None)).ShouldBe(new AssistantNoteCounts(3, 0, 1));
        }
    }

    [Test]
    public async Task A_list_total_counts_every_match_beyond_the_cap_under_the_same_filters()
    {
        for (var index = 0; index < ListedNotes; index++)
        {
            await SeedNoteAsync(_mailId, $"Note {index}", receivedUtc: Start.AddMinutes(index));
        }

        await SeedNoteAsync(_mailId, "Excluded", reference => reference.ExcludedFromAi = true);
        await SeedNoteAsync(_mailId, "Done", configureNote: note => note.DoneUtc = Start);
        await SeedStateAsync(_mailId, ProcessingState.Failed, "Failed one");
        await SeedStateAsync(_mailId, ProcessingState.Failed, "Failed excluded", excludedFromAi: true);
        await SeedStateAsync(_mailId, ProcessingState.Bulk, "Bulk one");
        await SeedStateAsync(_slackNotifyOnlyId, ProcessingState.Bulk, "Bulk quiet");

        var repository = NewRepository(out var context);
        await using (context)
        {
            (await repository.CountNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).ShouldBe(ListedNotes);
            (await repository.CountNotesAsync(new AssistantNoteQuery { State = NoteStateFilter.All }, CancellationToken.None))
                .ShouldBe(ListedNotes + 1);
            (await repository.CountSearchMatchesAsync("Note", new AssistantNoteQuery(), CancellationToken.None)).ShouldBe(ListedNotes);
            (await repository.CountSearchMatchesAsync("Excluded", new AssistantNoteQuery(), CancellationToken.None)).ShouldBe(0);
            (await repository.CountSearchMatchesAsync(" ", new AssistantNoteQuery(), CancellationToken.None)).ShouldBe(0);
            (await repository.CountFailedAsync(CancellationToken.None)).ShouldBe(1);
            (await repository.CountBulkAsync(CancellationToken.None)).ShouldBe(1);
        }
    }

    [Test]
    public async Task Every_state_tab_holds_exactly_the_notes_the_domain_rule_assigns_to_it()
    {
        var expected = new Dictionary<Guid, NoteState>();
        var minute = 0;
        foreach (var done in new[] { false, true })
        foreach (var keptOpen in new[] { false, true })
        foreach (var stepBack in new[] { false, true })
        foreach (var readState in Enum.GetValues<SourceReadState>())
        foreach (var action in new[] { false, true })
        foreach (var deadline in new[] { false, true })
        foreach (var answered in new[] { false, true })
        foreach (var stepBackAnswered in new[] { true, false })
        {
            var accountId = stepBack && stepBackAnswered ? _mailId : await SeedMailAccountWithSwitchesAsync(stepBack, stepBackAnswered);
            var id = await SeedNoteAsync(
                accountId, "Combination", receivedUtc: Start.AddMinutes(minute++), configureNote: note =>
                {
                    note.DoneUtc = done ? Start : null;
                    note.KeptOpenUtc = keptOpen ? Start : null;
                    note.SourceReadState = readState;
                    note.SourceReadUtc = readState is SourceReadState.Read or SourceReadState.Gone or SourceReadState.Deleted ? Start : null;
                    note.ExpectedAction = action ? "Reply" : null;
                    note.Deadline = deadline ? new DateOnly(2026, 12, 1) : null;
                    note.SourceAnswered = answered;
                });
            expected[id] = NoteStateRule.Evaluate(new NoteStateFacts(
                done ? Start : null, keptOpen ? Start : null, readState, stepBack, action ? "Reply" : null,
                deadline ? new DateOnly(2026, 12, 1) : null, answered, stepBackAnswered)).State;
        }

        var repository = NewRepository(out var context);
        await using (context)
        {
            foreach (var (filter, state) in new[]
                     {
                         (NoteStateFilter.Open, new[] { NoteState.Open }), (NoteStateFilter.SteppedBack, new[] { NoteState.SteppedBack }),
                         (NoteStateFilter.Done, new[] { NoteState.Done, NoteState.SteppedBack }),
                     })
            {
                var listed = new List<AssistantNoteItem>();
                for (var from = 0; from < minute; from += WindowMinutes)
                {
                    listed.AddRange(await repository.ListNotesAsync(
                        new AssistantNoteQuery
                        {
                            State = filter, ReceivedSinceUtc = Start.AddMinutes(from), ReceivedBeforeUtc = Start.AddMinutes(from + WindowMinutes),
                        },
                        CancellationToken.None));
                }

                listed.Select(item => item.Id).OrderBy(id => id)
                    .ShouldBe(expected.Where(entry => state.Contains(entry.Value)).Select(entry => entry.Key).OrderBy(id => id));
                listed.ShouldAllBe(item => state.Contains(item.State));
            }

            var counts = await repository.CountNotesByStateAsync(CancellationToken.None);
            counts.Open.ShouldBe(expected.Count(entry => entry.Value == NoteState.Open));
            counts.SteppedBack.ShouldBe(expected.Count(entry => entry.Value == NoteState.SteppedBack));
            counts.Done.ShouldBe(expected.Count(entry => entry.Value is NoteState.Done or NoteState.SteppedBack));
        }
    }

    [Test]
    public async Task The_dictionary_includes_names_of_excluded_references_and_of_notify_only_accounts()
    {
        await SeedNoteAsync(_mailId, "Eligible", reference => reference.SenderName = "Eligible Sender");
        await SeedNoteAsync(
            _mailId, "Excluded", reference =>
            {
                reference.SenderName = "Excluded Sender";
                reference.SenderAddress = "excluded@example.org";
                reference.ExcludedFromAi = true;
            });
        await SeedNoteAsync(_slackNotifyOnlyId, "Quiet", reference => reference.SenderName = "Quiet Sender");
        await SeedNoteAsync(_mailId, "Nameless", reference => reference.SenderName = string.Empty);

        var repository = NewDictionarySource(out var context);
        await using (context)
        {
            var values = await repository.ListDictionaryValuesAsync(AssistantDefaults.MaxDictionaryNames, CancellationToken.None);

            values.SenderNames.ShouldBe(["Eligible Sender", "Excluded Sender", "Quiet Sender"], ignoreOrder: true);
            values.SenderAddresses.ShouldContain("excluded@example.org");
            values.AccountUserNames.ShouldContain(AccountUserMarker);
            values.AccountUserNames.ShouldContain("anna");
            values.AccountHosts.ShouldContain(AccountHostMarker);
        }
    }

    [Test]
    public async Task The_dictionary_leaves_out_a_reference_whose_note_expired_while_the_purge_is_on()
    {
        await SeedNoteAsync(_mailId, "Recent", reference => reference.SenderName = "Recent Sender", receivedUtc: Start);
        await SeedNoteAsync(
            _mailId, "Ancient", reference =>
            {
                reference.SenderName = "Ancient Sender";
                reference.SenderAddress = "ancient@example.org";
            },
            receivedUtc: Start.AddDays(-(NoteLifetimeDays + 1)));

        var repository = NewDictionarySource(out var context);
        await using (context)
        {
            var values = await repository.ListDictionaryValuesAsync(AssistantDefaults.MaxDictionaryNames, CancellationToken.None);

            values.SenderNames.ShouldBe(["Recent Sender"]);
            values.SenderAddresses.ShouldNotContain("ancient@example.org");
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task The_dictionary_holds_every_sender_the_read_side_can_return(bool purgeEnabled)
    {
        var now = Start.AddDays(1);
        await SeedNoteAsync(_mailId, "Recent", reference => reference.SenderName = "Recent Sender", receivedUtc: now.AddDays(-1));
        await SeedNoteAsync(
            _mailId, "Late", reference => reference.SenderName = "Late Sender", receivedUtc: now.AddDays(-(NoteLifetimeDays + 1)),
            configureNote: note => note.ExpiresUtc = now.AddDays(5));
        await SeedNoteAsync(
            _mailId, "Expired", reference => reference.SenderName = "Expired Sender", receivedUtc: now.AddDays(-(2 * NoteLifetimeDays)),
            configureNote: note => note.ExpiresUtc = now.AddDays(-NoteLifetimeDays));
        await SeedStateAsync(_mailId, ProcessingState.Failed, "Failed", receivedUtc: now.AddDays(-(2 * NoteLifetimeDays)), senderName: "Failed Sender");
        await SeedStateAsync(_mailId, ProcessingState.Bulk, "Bulk", receivedUtc: now.AddDays(-(2 * NoteLifetimeDays)), senderName: "Bulk Sender");

        var reader = NewRepository(out var readContext, purgeEnabled, now);
        var source = NewDictionarySource(out var dictionaryContext, now, purgeEnabled);
        await using (readContext)
        await using (dictionaryContext)
        {
            var shown = (await reader.ListNotesAsync(new AssistantNoteQuery { State = NoteStateFilter.All }, CancellationToken.None)).Select(item => item.SenderName)
                .Concat((await reader.ListFailedAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).Select(item => item.SenderName))
                .Concat((await reader.ListBulkAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).Select(item => item.SenderName))
                .ToList();
            var values = await source.ListDictionaryValuesAsync(AssistantDefaults.MaxDictionaryNames, CancellationToken.None);

            shown.ShouldContain("Late Sender");
            shown.ShouldContain("Failed Sender");
            shown.ShouldContain("Bulk Sender");
            shown.Contains("Expired Sender").ShouldBe(!purgeEnabled);
            shown.ShouldAllBe(name => values.SenderNames.Contains(name));
            values.SenderNames.Contains("Expired Sender").ShouldBe(!purgeEnabled);
        }
    }

    [Test]
    public async Task The_dictionary_keeps_the_newest_names_up_to_its_limit()
    {
        await SeedNoteAsync(_mailId, "Old", reference => reference.SenderName = "Old Sender", receivedUtc: Start);
        await SeedNoteAsync(_mailId, "Middle", reference => reference.SenderName = "Middle Sender", receivedUtc: Start.AddHours(1));
        await SeedNoteAsync(_mailId, "New", reference => reference.SenderName = "New Sender", receivedUtc: Start.AddHours(2));
        await SeedNoteAsync(_mailId, "Newest again", reference => reference.SenderName = "New Sender", receivedUtc: Start.AddHours(3));

        var repository = NewDictionarySource(out var context);
        await using (context)
        {
            var values = await repository.ListDictionaryValuesAsync(2, CancellationToken.None);

            values.SenderNames.ShouldBe(["New Sender", "Middle Sender"], ignoreOrder: true);
        }
    }

    [Test]
    public async Task The_dictionary_holds_every_account_display_name_user_name_and_host_beyond_the_sender_cap()
    {
        await SeedNoteAsync(_mailId, "Old", reference => reference.SenderName = "Old Sender", receivedUtc: Start);
        await SeedNoteAsync(_mailId, "Middle", reference => reference.SenderName = "Middle Sender", receivedUtc: Start.AddHours(1));
        await SeedNoteAsync(_mailId, "New", reference => reference.SenderName = "New Sender", receivedUtc: Start.AddHours(2));

        var repository = NewDictionarySource(out var context);
        await using (context)
        {
            var values = await repository.ListDictionaryValuesAsync(1, CancellationToken.None);

            values.SenderNames.Count.ShouldBe(1);
            values.AccountDisplayNames.ShouldBe(["Mailbox", "Slack", "Slack quiet"], ignoreOrder: true);
            values.AccountUserNames.ShouldContain(AccountUserMarker);
            values.AccountUserNames.ShouldContain("anna");
            values.AccountUserNames.ShouldContain("berta");
            values.AccountHosts.ShouldContain(AccountHostMarker);
        }
    }

    [Test]
    public async Task The_dictionary_string_form_shows_counts_only()
    {
        await SeedNoteAsync(_mailId, "One", reference => reference.SenderName = "Printed Name Marker");

        var repository = NewDictionarySource(out var context);
        await using (context)
        {
            var values = await repository.ListDictionaryValuesAsync(AssistantDefaults.MaxDictionaryNames, CancellationToken.None);

            values.ToString().ShouldNotContain("Printed Name Marker");
            values.ToString().ShouldNotContain("Mailbox");
            values.ToString().ShouldNotContain(AccountUserMarker);
            values.ToString().ShouldNotContain(AccountHostMarker);
        }
    }

    [Test]
    public async Task A_note_whose_ninety_days_are_over_is_hidden_while_the_purge_is_on_and_shown_when_it_is_off()
    {
        var live = await SeedNoteAsync(_mailId, "Live", receivedUtc: Start);
        var expired = await SeedNoteAsync(
            _mailId, "Expired", receivedUtc: Start, configureNote: note => note.ExpiresUtc = Start.AddDays(1).AddMinutes(-1));
        var now = Start.AddDays(1);

        var hiding = NewRepository(out var hidingContext, purgeEnabled: true, now: now);
        await using (hidingContext)
        {
            (await hiding.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Id).ShouldBe([live]);
            (await hiding.SearchNotesAsync("Expired", new AssistantNoteQuery(), CancellationToken.None)).ShouldBeEmpty();
            (await hiding.FindNoteAsync(expired, CancellationToken.None)).ShouldBeNull();
            (await hiding.CountNotesByStateAsync(CancellationToken.None)).Open.ShouldBe(1);
        }

        var keeping = NewRepository(out var keepingContext, purgeEnabled: false, now: now);
        await using (keepingContext)
        {
            (await keeping.ListNotesAsync(new AssistantNoteQuery(), CancellationToken.None)).Select(item => item.Id)
                .ShouldBe([live, expired], ignoreOrder: true);
            (await keeping.FindNoteAsync(expired, CancellationToken.None)).ShouldNotBeNull();
            (await keeping.CountNotesByStateAsync(CancellationToken.None)).Open.ShouldBe(2);
        }
    }

    [Test]
    public async Task A_long_subject_is_cut_in_notes_and_in_the_failed_and_bulk_lists()
    {
        var longSubject = new string('s', AssistantDefaults.MaxSubjectChars + 50);
        await SeedNoteAsync(_mailId, longSubject);
        await SeedStateAsync(_mailId, ProcessingState.Failed, longSubject);
        await SeedStateAsync(_mailId, ProcessingState.Bulk, longSubject);
        await SeedNoteAsync(_mailId, "short");

        var repository = NewRepository(out var context);
        await using (context)
        {
            var notes = await repository.ListNotesAsync(new AssistantNoteQuery { Sort = NoteSort.Received }, CancellationToken.None);

            notes.Select(item => item.Subject.Length).ShouldBe([AssistantDefaults.MaxSubjectChars, "short".Length], ignoreOrder: true);
            (await repository.ListFailedAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).Single().Subject.Length
                .ShouldBe(AssistantDefaults.MaxSubjectChars);
            (await repository.ListBulkAsync(AssistantDefaults.MaxListItems, CancellationToken.None)).Single().Subject.Length
                .ShouldBe(AssistantDefaults.MaxSubjectChars);
        }
    }

    [Test]
    public async Task The_deadline_filters_count_open_visible_notes_by_day_and_leave_out_notes_without_a_deadline()
    {
        var today = new DateOnly(2026, 12, 3);
        await SeedNoteAsync(_mailId, "Overdue", configureNote: note => note.Deadline = today.AddDays(-2));
        await SeedNoteAsync(_mailId, "Yesterday", configureNote: note => note.Deadline = today.AddDays(-1));
        await SeedNoteAsync(_mailId, "Today", configureNote: note => note.Deadline = today);
        await SeedNoteAsync(_mailId, "Today too", configureNote: note => note.Deadline = today);
        await SeedNoteAsync(_mailId, "Tomorrow", configureNote: note => note.Deadline = today.AddDays(1));
        await SeedNoteAsync(_mailId, "Later", configureNote: note => note.Deadline = today.AddDays(2));
        await SeedNoteAsync(_mailId, "No deadline");
        await SeedNoteAsync(_mailId, "Done today", configureNote: note => { note.Deadline = today; note.DoneUtc = Start; });
        await SeedNoteAsync(_mailId, "Excluded today", reference => reference.ExcludedFromAi = true, configureNote: note => note.Deadline = today);
        await SeedNoteAsync(_slackNotifyOnlyId, "Quiet today", configureNote: note => note.Deadline = today);

        var repository = NewRepository(out var context);
        await using (context)
        {
            var open = new AssistantNoteQuery { State = NoteStateFilter.Open };

            (await repository.CountNotesAsync(open with { DeadlineBefore = today }, CancellationToken.None)).ShouldBe(2);
            (await repository.CountNotesAsync(open with { DeadlineFrom = today, DeadlineBefore = today.AddDays(1) }, CancellationToken.None)).ShouldBe(2);
            (await repository.CountNotesAsync(open with { DeadlineFrom = today.AddDays(1), DeadlineBefore = today.AddDays(2) }, CancellationToken.None)).ShouldBe(1);
            (await repository.CountNotesAsync(open with { DeadlineFrom = today.AddDays(2) }, CancellationToken.None)).ShouldBe(1);
            (await repository.CountNotesAsync(open, CancellationToken.None)).ShouldBe(7);
        }
    }

    [Test]
    public async Task The_greeting_facts_count_only_what_the_assistant_may_see()
    {
        var today = DateOnly.FromDateTime(Start);
        var received = Start.AddHours(-2);
        await SeedNoteAsync(_mailId, "Old and urgent", receivedUtc: Start.AddDays(-3), configureNote: note => note.Importance = HighImportance);
        await SeedNoteAsync(_mailId, "New and urgent", receivedUtc: received, configureNote: note => note.Importance = HighImportance);
        await SeedNoteAsync(_mailId, "New today", receivedUtc: received, configureNote: note => note.Deadline = today);
        await SeedNoteAsync(_mailId, "New tomorrow", receivedUtc: received, configureNote: note => note.Deadline = today.AddDays(1));
        await SeedNoteAsync(_mailId, "Overdue", receivedUtc: Start.AddDays(-5), configureNote: note => note.Deadline = today.AddDays(-1));
        await SeedNoteAsync(_mailId, "New and done", receivedUtc: received, configureNote: note => note.DoneUtc = Start);
        await SeedNoteAsync(_mailId, "New and excluded", reference => reference.ExcludedFromAi = true, receivedUtc: received, configureNote: note => note.Importance = HighImportance);
        await SeedNoteAsync(_slackNotifyOnlyId, "New and quiet", receivedUtc: received, configureNote: note => note.Importance = HighImportance);
        var events = new Klacks.Distill.Tests.Application.InMemoryOwnerNotificationDispatchStore("protected-token", 1);
        events.Rows.AddRange(
        [
            new OwnerNotificationEvent { Id = Guid.NewGuid(), Kind = OwnerNotificationKind.FetchFailing, SubjectKey = "a", DueUtc = Start.AddHours(-1) },
            new OwnerNotificationEvent { Id = Guid.NewGuid(), Kind = OwnerNotificationKind.FetchFailing, SubjectKey = "b", DueUtc = Start.AddHours(1) },
            new OwnerNotificationEvent { Id = Guid.NewGuid(), Kind = OwnerNotificationKind.SignInLost, SubjectKey = "c", DueUtc = Start },
        ]);

        var repository = NewRepository(out var context);
        await using (context)
        {
            var facts = await new Klacks.Distill.Api.Application.Assistant.Greeting.StartGreetingFactsReader(
                    repository, new Klacks.Distill.Api.Application.Handlers.ListOpenOwnerNotificationsQueryHandler(events, events, new FixedClock(Start), Options.Create(new DeploymentOptions())), new FixedClock(Start))
                .ReadAsync(Start.AddHours(-12), CancellationToken.None);

            facts.NewNotes.ShouldBe(3);
            facts.OpenNotes.ShouldBe(5);
            facts.DueToday.ShouldBe(1);
            facts.DueTomorrow.ShouldBe(1);
            facts.Overdue.ShouldBe(1);
            facts.Urgent.ShouldBe(2);
            facts.FailingAccounts.ShouldBe(1);
            facts.SignInLost.ShouldBeTrue();
        }
    }

    private static AssistantDictionarySource NewDictionarySource(
        out Klacks.Distill.Api.Infrastructure.Persistence.DistillDbContext context, DateTime? now = null, bool purgeEnabled = true)
    {
        context = TestDatabase.CreateContext();
        return new AssistantDictionarySource(
            context, Options.Create(new DistillOptions { NotePurgeEnabled = purgeEnabled }),
            new ManualTimeProvider(new DateTimeOffset(now ?? Start.AddDays(1), TimeSpan.Zero)));
    }

    private static AssistantReadRepository NewRepository(
        out Klacks.Distill.Api.Infrastructure.Persistence.DistillDbContext context, bool purgeEnabled = true, DateTime? now = null)
    {
        context = TestDatabase.CreateContext();
        return new AssistantReadRepository(
            context, Options.Create(new DistillOptions { NotePurgeEnabled = purgeEnabled }),
            new ManualTimeProvider(new DateTimeOffset(now ?? Start.AddDays(1), TimeSpan.Zero)));
    }

    private static async Task<Guid> SeedNoteAsync(
        Guid accountId, string subject, Action<MessageRef>? configureRef = null, DateTime? receivedUtc = null,
        Action<MessageNote>? configureNote = null)
    {
        var received = receivedUtc ?? Start;
        var reference = NewRef(accountId, subject, ProcessingState.Distilled, received);
        configureRef?.Invoke(reference);
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = 3, Kind = NoteKind.Notification,
            Reason = "Reason", Language = "en", CreatedUtc = received, ExpiresUtc = received.AddDays(NoteLifetimeDays),
        };
        configureNote?.Invoke(note);
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
        return reference.Id;
    }

    private static async Task SeedStateAsync(
        Guid accountId, ProcessingState state, string subject, bool excludedFromAi = false, DateTime? receivedUtc = null,
        string? externalId = null, string? senderName = null)
    {
        var reference = NewRef(accountId, subject, state, receivedUtc ?? Start);
        reference.ExcludedFromAi = excludedFromAi;
        reference.Attempts = Attempts;
        if (senderName is not null)
        {
            reference.SenderName = senderName;
        }

        if (externalId is not null)
        {
            reference.ExternalId = externalId;
        }

        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
    }

    private static async Task<Guid> SeedMailAccountWithSwitchesAsync(bool stepBackWhenRead, bool stepBackWhenAnswered)
    {
        var account = MailAccount(Guid.NewGuid(), "Switches");
        account.StepBackWhenRead = stepBackWhenRead;
        account.StepBackWhenAnswered = stepBackWhenAnswered;
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private static MessageRef NewRef(Guid accountId, string subject, ProcessingState state, DateTime received) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = subject, ReceivedUtc = received, State = state,
        CreatedUtc = received,
    };

    private static SourceAccount MailAccount(Guid id, string name) => new()
    {
        Id = id, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = name, Host = AccountHostMarker, Port = ImapPort,
        UseSsl = true, UserName = AccountUserMarker, ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Start,
    };

    private static SourceAccount SlackAccount(
        Guid id, string name, SourceProcessingMode mode, string teamId, string userId, string userName) => new()
    {
        Id = id, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = name, Host = "example.slack.com",
        Port = HttpsPort, UseSsl = true, UserName = userName, ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Start,
        ExternalTeamId = teamId, ExternalUserId = userId, ProcessingMode = mode,
    };
}
