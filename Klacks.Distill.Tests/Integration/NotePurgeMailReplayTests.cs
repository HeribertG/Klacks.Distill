// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// IMAP mail: after the purge removed the references, the next pass (the fake reader delivers by the stored mailbox position, like
/// the real one) notes nothing a second time; with the position behind the references the purge keeps them bare, the pass walks over
/// them without a second note, and a later purge removes them once the position has passed.
/// </summary>
[TestFixture]
public class NotePurgeMailReplayTests
{
    private const long FolderTop = 41;

    private static readonly DateTime First = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;
    private MovableClock _clock = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _clock = new MovableClock(First);
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = Account, DisplayName = "A", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = _protector.Protect("mailbox-secret-5d41"), Folder = "INBOX", IsEnabled = true, CreatedUtc = First,
        });
        await context.SaveChangesAsync();
        _reader.MessagesByAccount[Account] = [Message(10), Message(11)];
    }

    [Test]
    public async Task After_the_purge_removed_the_references_the_next_pass_notes_nothing_again()
    {
        (await RunPassAsync()).Distilled.ShouldBe(2);
        _clock.UtcNow = First.AddDays(PipelineDefaults.NoteRetentionDays + 1);

        (await PurgeAsync()).ShouldBe(new NotePurgeResult(2, 2, 0));
        var second = await RunPassAsync();

        second.Fetched.ShouldBe(0);
        _distiller.DistilledUids.ShouldBe([10, 11]);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_position_behind_the_references_bares_them_the_next_pass_notes_nothing_again_and_a_later_purge_removes_them()
    {
        await RunPassAsync();
        await PurgeSeed.SetLastSeenUidAsync(Account, 9);
        _clock.UtcNow = First.AddDays(PipelineDefaults.NoteRetentionDays + 1);

        (await PurgeAsync()).ShouldBe(new NotePurgeResult(2, 0, 2));
        var second = await RunPassAsync();

        second.Fetched.ShouldBe(2);
        second.Distilled.ShouldBe(0);
        _distiller.DistilledUids.ShouldBe([10, 11]);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        (await PurgeSeed.RefsAsync()).ShouldAllBe(message => message.State == ProcessingState.Expired && PurgeSeed.HoldsNoText(message));
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.SourceAccounts.AsNoTracking().SingleAsync()).LastSeenUid.ShouldBe(11);
        }

        (await PurgeAsync()).ShouldBe(new NotePurgeResult(0, 2, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_waiting_first_mail_that_left_the_first_read_window_is_removed_once_an_empty_pass_moved_the_position_to_the_top()
    {
        _reader.MessagesByAccount[Account] = [Message(10)];
        _reader.FolderTopUid = FolderTop;
        _distiller.UidsWithoutNote.Add(10);
        await RunPassAsync();
        _clock.UtcNow = First.AddDays(PipelineDefaults.NoteRetentionDays + 1);

        (await PurgeAsync()).ShouldBe(new NotePurgeResult(0, 0, 1));
        _reader.OutsideFirstReadWindowUids.Add(10);
        var second = await RunPassAsync();

        second.Fetched.ShouldBe(0);
        await using (var check = TestDatabase.CreateContext())
        {
            (await check.SourceAccounts.AsNoTracking().SingleAsync()).LastSeenUid.ShouldBe(FolderTop);
        }

        (await PurgeAsync()).ShouldBe(new NotePurgeResult(0, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
    }

    private async Task<PipelineRunResult> RunPassAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
    }

    private async Task<NotePurgeResult> PurgeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new NotePurgeService(
            new MessagePurgeRepository(context), _clock, Options.Create(new DistillOptions { NotePurgeEnabled = true }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context) => new(
        new SourceAccountRepository(context),
        new MessageRepository(context),
        new LlmUsageRepository(context),
        _reader,
        new FakeChatSourceReader(),
        new ChatCursorRepository(context),
        _distiller,
        new FakeBulkChecker(),
        new MailboxCredentialResolver(
            new SourceAccountRepository(context),
            _protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
            NullLogger<MailboxCredentialResolver>.Instance),
        _clock,
        new FakeLlmProviderFactory(),
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 1000, StartGreetingMode.Model)),
        NullLogger<DistillPipeline>.Instance);

    private static SourceMessage Message(long uid) => new(
        uid, ExternalMessageId.Build(FakeSourceReader.UidValidity, uid), "Anna", "anna@example.org", $"Subject {uid}", First, "Body", false,
        MessagePlatform.Mail);
}
