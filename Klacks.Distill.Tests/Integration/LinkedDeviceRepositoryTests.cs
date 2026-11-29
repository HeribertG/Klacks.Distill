// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The narrow writes of linked-device accounts and the one-transaction write of a reference with its note.
/// </summary>
[TestFixture]
public class LinkedDeviceRepositoryTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_second_account_for_the_same_own_key_is_not_added()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddLinkedDeviceAsync(Account(SourceKind.WhatsApp), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddLinkedDeviceAsync(Account(SourceKind.WhatsApp), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddLinkedDeviceAsync(Account(SourceKind.Signal), CancellationToken.None)).ShouldBeTrue();
    }

    [Test]
    public async Task Eight_parallel_adds_of_one_own_key_store_exactly_one_account()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var context = TestDatabase.CreateContext();
            return await new SourceAccountRepository(context).AddLinkedDeviceAsync(Account(SourceKind.WhatsApp), CancellationToken.None);
        }));

        results.Count(added => added).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Adding_refuses_an_account_that_is_not_a_linked_device_or_has_a_raw_id()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        var telegram = Account(SourceKind.WhatsApp);
        telegram.AuthKind = SourceAuthKind.TelegramSession;
        var raw = Account(SourceKind.WhatsApp);
        raw.ExternalUserId = "4915112345678";

        await Should.ThrowAsync<ArgumentException>(() => repository.AddLinkedDeviceAsync(telegram, CancellationToken.None));
        await Should.ThrowAsync<ArgumentException>(() => repository.AddLinkedDeviceAsync(raw, CancellationToken.None));
    }

    [Test]
    public async Task A_relink_replaces_the_secret_only_while_it_is_the_one_read_and_only_for_the_same_own_key()
    {
        var account = Account(SourceKind.WhatsApp);
        account.NeedsSignIn = true;
        account.LastError = SourceAccountErrors.SignInRequired;
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        await repository.AddLinkedDeviceAsync(account, CancellationToken.None);

        (await repository.SaveRelinkedDeviceAsync(account.Id, LinkedDeviceTestData.AnnaKey, "old", "new", "Owner (…42)", CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveRelinkedDeviceAsync(account.Id, LinkedDeviceTestData.SelfKey, "stale", "new", "Owner (…42)", CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveRelinkedDeviceAsync(account.Id, LinkedDeviceTestData.SelfKey, "old", "new", "Owner (…42)", CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        (stored.ProtectedSecret, stored.NeedsSignIn, stored.LastError).ShouldBe(("new", false, null));
    }

    [Test]
    public async Task The_error_and_sync_writes_touch_linked_device_accounts_only_and_nothing_else()
    {
        var account = Account(SourceKind.Signal);
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        await repository.AddLinkedDeviceAsync(account, CancellationToken.None);
        var mail = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "M", Host = "imap.example.org",
            Port = 993, UseSsl = true, UserName = "m@example.org", ProtectedSecret = "p", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        };
        await repository.AddAsync(mail, CancellationToken.None);

        (await repository.SaveLinkedDeviceErrorAsync(account.Id, SourceAccountErrors.HelperMissing, CancellationToken.None)).ShouldBeTrue();
        (await repository.SaveLinkedDeviceSyncAsync(account.Id, Now, CancellationToken.None)).ShouldBeTrue();
        (await repository.SaveLinkedDeviceErrorAsync(mail.Id, SourceAccountErrors.HelperMissing, CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveLinkedDeviceSyncAsync(mail.Id, Now, CancellationToken.None)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync(row => row.Id == account.Id);
        (stored.LastError, stored.LastSyncUtc, stored.ProtectedSecret, stored.NeedsSignIn)
            .ShouldBe((SourceAccountErrors.HelperMissing, Now, "old", false));
        (await check.SourceAccounts.AsNoTracking().SingleAsync(row => row.Id == mail.Id)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task The_linked_device_list_holds_whatsapp_and_signal_accounts_only_also_disabled_ones()
    {
        var whatsApp = Account(SourceKind.WhatsApp);
        var signal = Account(SourceKind.Signal);
        signal.IsEnabled = false;
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);
        await repository.AddLinkedDeviceAsync(whatsApp, CancellationToken.None);
        await repository.AddLinkedDeviceAsync(signal, CancellationToken.None);
        await repository.AddAsync(new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "M", Host = "imap.example.org",
            Port = 993, UseSsl = true, UserName = "m@example.org", ProtectedSecret = "mail-secret", Folder = "INBOX", IsEnabled = true,
            CreatedUtc = Now,
        }, CancellationToken.None);

        var listed = await repository.ListLinkedDevicesAsync(CancellationToken.None);

        listed.Select(account => account.Id).ShouldBe([whatsApp.Id, signal.Id], ignoreOrder: true);
        listed.ShouldNotContain(account => account.ProtectedSecret == "mail-secret");
    }

    [Test]
    public async Task A_reference_and_its_note_are_added_together()
    {
        var account = await SeedAsync();
        await using var context = TestDatabase.CreateContext();
        var messages = new MessageRepository(context);

        (await messages.AddNotifiedRefAsync(Ref(account, "A1"), Note(), CancellationToken.None)).ShouldBe(NotifiedRefWrite.Added);

        (await messages.HasNoteAsync(account, $"{LinkedDeviceTestData.AnnaKey}:A1", CancellationToken.None)).ShouldBeTrue();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync(), await check.MessageNotes.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_duplicate_external_id_writes_nothing_and_says_duplicate()
    {
        var account = await SeedAsync();
        await using (var first = TestDatabase.CreateContext())
        {
            await new MessageRepository(first).AddNotifiedRefAsync(Ref(account, "A1"), Note(), CancellationToken.None);
        }

        await using var context = TestDatabase.CreateContext();
        (await new MessageRepository(context).AddNotifiedRefAsync(Ref(account, "A1"), Note(), CancellationToken.None))
            .ShouldBe(NotifiedRefWrite.Duplicate);
        context.ChangeTracker.Entries().ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync(), await check.MessageNotes.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_reference_of_a_removed_account_says_account_gone()
    {
        await using var context = TestDatabase.CreateContext();

        (await new MessageRepository(context).AddNotifiedRefAsync(Ref(Guid.NewGuid(), "A1"), Note(), CancellationToken.None))
            .ShouldBe(NotifiedRefWrite.AccountGone);
        context.ChangeTracker.Entries().ShouldBeEmpty();
    }

    [Test]
    public async Task A_note_the_database_refuses_leaves_no_reference_behind()
    {
        var account = await SeedAsync();
        var refused = Note();
        refused.WithoutAi = false;
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<MessageStorageException>(
            () => new MessageRepository(context).AddNotifiedRefAsync(Ref(account, "A1"), refused, CancellationToken.None));

        context.ChangeTracker.Entries().ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync(), await check.MessageNotes.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_note_deleted_by_the_sender_loses_its_preview_and_gets_the_notice()
    {
        var account = await SeedAsync();
        await using (var first = TestDatabase.CreateContext())
        {
            await new MessageRepository(first).AddNotifiedRefAsync(Ref(account, "A1"), Note(), CancellationToken.None);
        }

        await using var context = TestDatabase.CreateContext();
        var messages = new MessageRepository(context);
        (await messages.MarkNoteDeletedBySenderAsync(account, $"{LinkedDeviceTestData.AnnaKey}:A1", "Anna hat dir direkt geschrieben.", CancellationToken.None))
            .ShouldBeTrue();
        (await messages.MarkNoteDeletedBySenderAsync(account, $"{LinkedDeviceTestData.AnnaKey}:B2", "x", CancellationToken.None)).ShouldBeFalse();

        await using var check = TestDatabase.CreateContext();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        (note.Gist, note.GistKind, note.Notice).ShouldBe(("Anna hat dir direkt geschrieben.", NoteGistKind.Template, NoteNotice.DeletedBySender));
    }

    [Test]
    public async Task The_note_list_returns_the_stored_notice()
    {
        var account = await SeedAsync();
        var restricted = Note();
        restricted.Notice = NoteNotice.PreviewRestrictedBySender;
        await using (var first = TestDatabase.CreateContext())
        {
            await new MessageRepository(first).AddNotifiedRefAsync(Ref(account, "A1"), restricted, CancellationToken.None);
        }

        await using var context = TestDatabase.CreateContext();
        var listed = (await new MessageRepository(context).ListNotesAsync(
            new NoteListFilter { State = NoteStateFilter.All }, CancellationToken.None)).Items.Single();

        listed.Notice.ShouldBe(NoteNotice.PreviewRestrictedBySender);
        listed.ToString().ShouldContain($"{nameof(NoteListItem.Notice)} = {NoteNotice.PreviewRestrictedBySender}");
    }

    private static SourceAccount Account(SourceKind kind) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = kind.ToString(), UserName = "Owner (…42)",
        ProtectedSecret = "old", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly,
        ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = Now,
    };

    private static async Task<Guid> SeedAsync()
    {
        var account = Account(SourceKind.WhatsApp);
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddLinkedDeviceAsync(account, CancellationToken.None);
        return account.Id;
    }

    private static MessageRef Ref(Guid account, string messageId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = account, ExternalId = $"{LinkedDeviceTestData.AnnaKey}:{messageId}",
        Platform = MessagePlatform.WhatsApp, SenderName = "Anna", SenderAddress = LinkedDeviceTestData.AnnaKey, Subject = "Anna",
        ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now, ChatContext = ChatContext.DirectMessage, ExcludedFromAi = true,
    };

    private static MessageNote Note() => new()
    {
        Id = Guid.NewGuid(), Topic = "T", Gist = "Kommst du morgen?", Importance = 4, Kind = NoteKind.Notification, Reason = "R",
        Language = "und", CreatedUtc = Now, ExpiresUtc = Now.AddDays(90), WithoutAi = true, GistKind = NoteGistKind.Preview,
    };
}
