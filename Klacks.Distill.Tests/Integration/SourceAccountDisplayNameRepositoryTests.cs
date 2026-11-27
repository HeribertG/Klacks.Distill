// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class SourceAccountDisplayNameRepositoryTests
{
    private const string OldName = "Old";
    private const string NewName = "New";
    private const string Secret = "protected-secret";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_name_written_after_another_column_changed_does_not_undo_that_change()
    {
        var id = Guid.NewGuid();
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SourceAccounts.Add(new SourceAccount
            {
                Id = id, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = OldName, Host = "h", UserName = "u",
                ProtectedSecret = Secret, Folder = "INBOX", IsEnabled = true, CreatedUtc = DateTime.UtcNow,
            });
            await seed.SaveChangesAsync();
        }

        await using var reader = TestDatabase.CreateContext();
        (await reader.SourceAccounts.SingleAsync()).IsEnabled.ShouldBeTrue();
        await using (var other = TestDatabase.CreateContext())
        {
            await other.SourceAccounts.ExecuteUpdateAsync(setters => setters
                .SetProperty(account => account.IsEnabled, false)
                .SetProperty(account => account.NotifyPreviewEnabled, false)
                .SetProperty(account => account.ProtectedSecret, "rotated-secret"));
        }

        (await new SourceAccountRepository(reader).SaveDisplayNameAsync(id, NewName, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        stored.DisplayName.ShouldBe(NewName);
        stored.IsEnabled.ShouldBeFalse();
        stored.NotifyPreviewEnabled.ShouldBeFalse();
        stored.ProtectedSecret.ShouldBe("rotated-secret");
    }

    [Test]
    public async Task An_unknown_account_is_reported_and_nothing_is_written()
    {
        await using var context = TestDatabase.CreateContext();

        (await new SourceAccountRepository(context).SaveDisplayNameAsync(Guid.NewGuid(), NewName, CancellationToken.None)).ShouldBeFalse();

        (await context.SourceAccounts.CountAsync()).ShouldBe(0);
    }
}
