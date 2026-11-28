// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Data.Common;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The classifier of Amendment U, I-2, against the exception chains the real database and the real repository produce: a value the
/// database refuses (PostgreSQL class 22) counts against the mail; a value the client library refuses before it reaches the database
/// (a received time that is not UTC: no PostgreSQL error inside) does not.
/// </summary>
[TestFixture]
public class StorageFailureClassificationTests
{
    private const char Filler = 'x';
    private const int OverLimitMargin = 1;
    private const string ValueTooLongState = "22001";

    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private DistillDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = "secret", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await _context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [Test]
    public async Task A_value_the_database_refuses_counts_against_the_mail()
    {
        var reference = Reference(Now);
        reference.ExternalId = new string(Filler, FieldLimits.ExternalIdLength + OverLimitMargin);

        var refused = await Should.ThrowAsync<MessageStorageException>(
            () => new MessageRepository(_context).AddRefAsync(reference, CancellationToken.None));

        FirstDatabaseError(refused).ShouldNotBeNull().SqlState.ShouldBe(ValueTooLongState);
        MailFailureClassifier.CountsAgainstMail(refused).ShouldBeTrue();
    }

    [Test]
    public async Task A_value_the_client_library_refuses_has_no_database_error_inside_and_does_not_count()
    {
        var reference = Reference(DateTime.SpecifyKind(Now, DateTimeKind.Unspecified));

        var refused = await Should.ThrowAsync<MessageStorageException>(
            () => new MessageRepository(_context).AddRefAsync(reference, CancellationToken.None));

        FirstDatabaseError(refused).ShouldBeNull();
        MailFailureClassifier.CountsAgainstMail(refused).ShouldBeFalse();
    }

    private static DbException? FirstDatabaseError(Exception failure)
    {
        for (Exception? current = failure; current is not null; current = current.InnerException)
        {
            if (current is DbException database)
            {
                return database;
            }
        }

        return null;
    }

    private static MessageRef Reference(DateTime receivedUtc) => new()
    {
        Id = Guid.NewGuid(),
        SourceAccountId = MailAccount,
        ExternalId = "7:11",
        Platform = MessagePlatform.Mail,
        ReceivedUtc = receivedUtc,
        State = ProcessingState.Pending,
        CreatedUtc = Now,
    };
}
