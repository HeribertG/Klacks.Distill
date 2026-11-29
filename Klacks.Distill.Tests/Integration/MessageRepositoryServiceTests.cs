// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The stored service verdict in the lists (design D13): every note, bulk and failed item carries the key and the authenticity (null
/// for an ordinary mail); the filter <c>service</c> keeps only verified notes of that service, in the list and in the counts' rows.
/// </summary>
[TestFixture]
public class MessageRepositoryServiceTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = Account, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "u", ProtectedSecret = "x",
            Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        AddRef(context, "7:1", "Verified", ProcessingState.Distilled, ServiceAuthenticity.Verified, withNote: true);
        AddRef(context, "7:2", "Failed", ProcessingState.Distilled, ServiceAuthenticity.Failed, withNote: true);
        AddRef(context, "7:3", "Ordinary", ProcessingState.Distilled, ServiceAuthenticity.None, withNote: true);
        AddRef(context, "7:4", "Bulk verified", ProcessingState.Bulk, ServiceAuthenticity.Verified, withNote: false);
        AddRef(context, "7:5", "Failed forged", ProcessingState.Failed, ServiceAuthenticity.Failed, withNote: false);
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Every_note_carries_its_stored_key_and_authenticity()
    {
        await using var context = TestDatabase.CreateContext();
        var items = (await new MessageRepository(context).ListNotesAsync(
            new NoteListFilter { State = NoteStateFilter.All }, CancellationToken.None)).Items;

        items.Single(item => item.Subject == "Verified").ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Verified);
        items.Single(item => item.Subject == "Verified").ServiceKey.ShouldBe(KnownServices.GitHubKey);
        items.Single(item => item.Subject == "Failed").ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Failed);
        items.Single(item => item.Subject == "Failed").ServiceKey.ShouldBe(KnownServices.GitHubKey);
        items.Single(item => item.Subject == "Ordinary").ServiceAuthenticity.ShouldBeNull();
        items.Single(item => item.Subject == "Ordinary").ServiceKey.ShouldBeNull();
        items.ShouldAllBe(item => item.ServiceName == null);
    }

    [Test]
    public async Task The_service_filter_keeps_only_verified_notes_of_that_service()
    {
        await using var context = TestDatabase.CreateContext();
        var page = await new MessageRepository(context).ListNotesAsync(
            new NoteListFilter { State = NoteStateFilter.All, Service = KnownServices.GitHubKey }, CancellationToken.None);

        page.Items.Select(item => item.Subject).ShouldBe(["Verified"]);
        page.TotalCount.ShouldBe(1);
    }

    [Test]
    public async Task Bulk_and_failed_items_carry_the_verdict_too()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new MessageRepository(context);
        var bulk = (await repository.ListBulkAsync(new BulkListFilter(), CancellationToken.None)).Items.Single();
        var failed = (await repository.ListFailedAsync(new FailedListFilter(), CancellationToken.None)).Items.Single();

        bulk.ServiceKey.ShouldBe(KnownServices.GitHubKey);
        bulk.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Verified);
        failed.ServiceKey.ShouldBe(KnownServices.GitHubKey);
        failed.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.Failed);
    }

    private static void AddRef(
        DistillDbContext context, string externalId, string subject, ProcessingState state, ServiceAuthenticity authenticity, bool withNote)
    {
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = Account, ExternalId = externalId, Platform = MessagePlatform.Mail, Subject = subject,
            SenderAddress = "notifications@github.com", ReceivedUtc = Now, State = state, CreatedUtc = Now,
            ServiceKey = authenticity == ServiceAuthenticity.None ? null : KnownServices.GitHubKey, ServiceAuthenticity = authenticity,
        };
        context.MessageRefs.Add(reference);
        if (withNote)
        {
            context.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = subject, Gist = "G", Importance = 3, Reason = "R", Language = "en",
                CreatedUtc = Now, ExpiresUtc = Now.AddDays(PipelineDefaults.NoteRetentionDays),
            });
        }
    }
}
