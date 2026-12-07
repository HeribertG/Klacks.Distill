// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public sealed class SourceKindStatsTests
{
    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_statistics_count_accounts_per_kind_and_name_the_newest_creation()
    {
        await using var context = TestDatabase.CreateContext();
        await InsertHackerNewsAsync(context, "alice", "2026-12-07 09:00:00+00");
        await InsertHackerNewsAsync(context, "bob", "2026-12-07 10:00:00+00");

        var stats = await new SourceAccountRepository(context).ListKindStatsAsync(CancellationToken.None);

        var hackerNews = stats.ShouldHaveSingleItem();
        hackerNews.Kind.ShouldBe(SourceKind.HackerNews);
        hackerNews.Count.ShouldBe(2);
        hackerNews.LatestCreatedUtc.ShouldBe(new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc));
    }

    private static Task<int> InsertHackerNewsAsync(DbContext context, string user, string created) =>
        context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc, external_user_id, processing_mode) "
            + $"VALUES (gen_random_uuid(), {(int)SourceKind.HackerNews}, {(int)SourceAuthKind.PublicProfile}, '{user}', '', 0, false, '{user}', '', '', true, '{created}', '{user}', {(int)SourceProcessingMode.Distill})");
}
