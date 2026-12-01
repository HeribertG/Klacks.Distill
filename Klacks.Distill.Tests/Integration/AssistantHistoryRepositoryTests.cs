// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The assistant history against the guarded test database (<c>distill_test</c>): thirty days of retention on an injected clock, the
/// read side that never returns an older row even before the sweep, the delete of everything, and the length limit the database holds.
/// </summary>
[TestFixture]
public class AssistantHistoryRepositoryTests
{
    private const string CheckViolation = "23514";
    private const string ContentMarker = "history-content-marker-3e7a";
    private const int ReadTake = 10;
    private const int Seeded = 12;

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Rows_older_than_thirty_days_are_deleted_and_younger_stay()
    {
        var retention = TimeSpan.FromDays(AssistantDefaults.HistoryRetentionDays);
        await AddAsync(Message(AssistantRole.User, "thirty-one days", Now.UtcDateTime - retention - TimeSpan.FromDays(1)));
        await AddAsync(Message(AssistantRole.User, "exactly thirty days", Now.UtcDateTime - retention));
        await AddAsync(Message(AssistantRole.Assistant, "twenty-nine days", Now.UtcDateTime - retention + TimeSpan.FromDays(1)));
        await AddAsync(Message(AssistantRole.User, "today", Now.UtcDateTime));

        int deleted;
        await using (var context = TestDatabase.CreateContext())
        {
            deleted = await NewRepository(context).DeleteExpiredAsync(CancellationToken.None);
        }

        deleted.ShouldBe(2);
        await using var check = TestDatabase.CreateContext();
        (await check.AssistantMessages.AsNoTracking().Select(message => message.Content).ToListAsync())
            .ShouldBe(["twenty-nine days", "today"], ignoreOrder: true);
    }

    [Test]
    public async Task Reads_never_return_rows_older_than_thirty_days_even_before_the_sweep()
    {
        var retention = TimeSpan.FromDays(AssistantDefaults.HistoryRetentionDays);
        await AddAsync(Message(AssistantRole.User, "old", Now.UtcDateTime - retention - TimeSpan.FromMinutes(1)));
        await AddAsync(Message(AssistantRole.User, "boundary", Now.UtcDateTime - retention));
        await AddAsync(Message(AssistantRole.Assistant, "young", Now.UtcDateTime - retention + TimeSpan.FromMinutes(1)));

        await using var context = TestDatabase.CreateContext();
        var listed = await NewRepository(context).ListAsync(ReadTake, CancellationToken.None);

        listed.Select(message => message.Content).ShouldBe(["young"]);
        (await context.AssistantMessages.CountAsync()).ShouldBe(3);
    }

    [Test]
    public async Task A_read_returns_the_newest_rows_oldest_first_and_cuts_to_the_take()
    {
        for (var index = 0; index < Seeded; index++)
        {
            await AddAsync(Message(index % 2 == 0 ? AssistantRole.User : AssistantRole.Assistant, $"row {index}", Now.UtcDateTime.AddMinutes(-Seeded + index)));
        }

        await using var context = TestDatabase.CreateContext();
        var listed = await NewRepository(context).ListAsync(ReadTake, CancellationToken.None);

        listed.Select(message => message.Content).ShouldBe(Enumerable.Range(Seeded - ReadTake, ReadTake).Select(index => $"row {index}"));
        listed.Select(message => message.Role).ShouldBe(Enumerable.Range(Seeded - ReadTake, ReadTake)
            .Select(index => index % 2 == 0 ? AssistantRole.User : AssistantRole.Assistant));
    }

    [Test]
    public async Task Several_messages_are_stored_together_and_keep_their_role_and_time()
    {
        var first = Message(AssistantRole.User, "question", Now.UtcDateTime.AddMinutes(-1));
        var second = Message(AssistantRole.Assistant, "answer", Now.UtcDateTime);
        await using (var context = TestDatabase.CreateContext())
        {
            await NewRepository(context).AddAsync([first, second], CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var stored = await check.AssistantMessages.AsNoTracking().OrderBy(message => message.CreatedUtc).ToListAsync();
        stored.Select(message => (message.Id, message.Role, message.Content, message.CreatedUtc)).ShouldBe(
            [(first.Id, AssistantRole.User, "question", first.CreatedUtc), (second.Id, AssistantRole.Assistant, "answer", second.CreatedUtc)]);
    }

    [Test]
    public async Task Clear_deletes_every_row()
    {
        await AddAsync(Message(AssistantRole.User, "one", Now.UtcDateTime));
        await AddAsync(Message(AssistantRole.Assistant, "two", Now.UtcDateTime));
        await AddAsync(Message(AssistantRole.User, "ancient", Now.UtcDateTime.AddDays(-400)));

        int deleted;
        await using (var context = TestDatabase.CreateContext())
        {
            deleted = await NewRepository(context).DeleteAllAsync(CancellationToken.None);
        }

        deleted.ShouldBe(3);
        await using var check = TestDatabase.CreateContext();
        (await check.AssistantMessages.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Content_longer_than_the_limit_is_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();
        context.AssistantMessages.Add(Message(AssistantRole.User, new string('x', AssistantDefaults.MaxStoredChars + 1), Now.UtcDateTime));

        var failure = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());

        failure.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(CheckViolation);
        failure.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe(AssistantMessageCheckConstraints.ContentLengthName);
    }

    [Test]
    public async Task Content_of_exactly_the_limit_is_stored()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.AssistantMessages.Add(Message(AssistantRole.User, new string('x', AssistantDefaults.MaxStoredChars), Now.UtcDateTime));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.AssistantMessages.CountAsync()).ShouldBe(1);
    }

    [Test]
    public void The_string_form_of_a_stored_message_has_no_content()
    {
        var message = Message(AssistantRole.User, ContentMarker, Now.UtcDateTime);

        message.ToString().ShouldNotContain(ContentMarker);
    }

    private static AssistantHistoryRepository NewRepository(DistillDbContext context) =>
        new(context, new ManualTimeProvider(Now));

    private static AssistantMessage Message(AssistantRole role, string content, DateTime createdUtc) =>
        new() { Id = Guid.NewGuid(), Role = role, Content = content, CreatedUtc = createdUtc };

    private static async Task AddAsync(AssistantMessage message)
    {
        await using var context = TestDatabase.CreateContext();
        context.AssistantMessages.Add(message);
        await context.SaveChangesAsync();
    }
}
