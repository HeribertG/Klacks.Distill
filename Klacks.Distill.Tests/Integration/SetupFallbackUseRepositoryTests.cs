// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.SetupPlaybooks;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The counter of the fallback uses against the test database: one row per kind of channel, playbook, error and reason, counted up
/// in one statement that saves nothing else the context tracks. The row has no field that could carry content, and every playbook
/// key and every error of the server fits its column.
/// </summary>
[TestFixture]
public class SetupFallbackUseRepositoryTests
{
    private const string Gmail = "mail-gmail";
    private const string Unreachable = "SourceConnectionTestKind.ServerUnreachable";
    private const string OneError = "A.B";
    private const string OtherError = "A.C";
    private const int FiveMinutes = 5;

    private static readonly DateTime Now = new(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_first_use_creates_the_row_and_the_next_one_counts_up()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SetupFallbackUseRepository(context);

        await repository.CountAsync(SourceKind.Imap, Gmail, Unreachable, SetupFallbackReason.Loop, Now, CancellationToken.None);
        await repository.CountAsync(
            SourceKind.Imap, Gmail, Unreachable, SetupFallbackReason.Loop, Now.AddMinutes(FiveMinutes), CancellationToken.None);

        var row = (await repository.ListAsync(CancellationToken.None)).ShouldHaveSingleItem();
        row.Kind.ShouldBe(SourceKind.Imap);
        row.PlaybookKey.ShouldBe(Gmail);
        row.Error.ShouldBe(Unreachable);
        row.Reason.ShouldBe(SetupFallbackReason.Loop);
        row.Uses.ShouldBe(2);
        row.LastUsedUtc.ShouldBe(Now.AddMinutes(FiveMinutes));
    }

    [Test]
    public async Task Another_reason_playbook_error_or_kind_is_another_row()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SetupFallbackUseRepository(context);

        await repository.CountAsync(SourceKind.Imap, Gmail, OneError, SetupFallbackReason.Loop, Now, CancellationToken.None);
        await repository.CountAsync(SourceKind.Imap, Gmail, OneError, SetupFallbackReason.Question, Now, CancellationToken.None);
        await repository.CountAsync(SourceKind.Imap, SetupPlaybookKeys.MailGeneric, OneError, SetupFallbackReason.Loop, Now, CancellationToken.None);
        await repository.CountAsync(SourceKind.Imap, Gmail, OtherError, SetupFallbackReason.Loop, Now, CancellationToken.None);
        await repository.CountAsync(SourceKind.Slack, Gmail, OneError, SetupFallbackReason.Loop, Now, CancellationToken.None);

        (await repository.ListAsync(CancellationToken.None)).Select(row => row.Uses).ShouldBe([1, 1, 1, 1, 1]);
    }

    [Test]
    public async Task The_most_used_row_is_listed_first()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SetupFallbackUseRepository(context);
        await repository.CountAsync(SourceKind.Imap, Gmail, OneError, SetupFallbackReason.Loop, Now, CancellationToken.None);
        await repository.CountAsync(SourceKind.Imap, Gmail, OtherError, SetupFallbackReason.Loop, Now, CancellationToken.None);
        await repository.CountAsync(SourceKind.Imap, Gmail, OtherError, SetupFallbackReason.Loop, Now, CancellationToken.None);

        (await repository.ListAsync(CancellationToken.None)).Select(row => row.Error).ShouldBe([OtherError, OneError]);
    }

    [Test]
    public async Task Counting_saves_nothing_else_the_context_tracks()
    {
        await using var context = TestDatabase.CreateContext();
        var pending = context.SetupFallbackUses.Add(new SetupFallbackUse
        {
            Kind = SourceKind.Slack, PlaybookKey = Gmail, Error = OtherError, Reason = SetupFallbackReason.Loop, Uses = 1, LastUsedUtc = Now,
        });

        await new SetupFallbackUseRepository(context).CountAsync(
            SourceKind.Imap, Gmail, OneError, SetupFallbackReason.Loop, Now, CancellationToken.None);

        pending.State.ShouldBe(EntityState.Added);
        await using var other = TestDatabase.CreateContext();
        (await other.SetupFallbackUses.AsNoTracking().Select(row => row.Error).ToListAsync()).ShouldBe([OneError]);
    }

    [Test]
    public void The_row_holds_no_field_that_could_carry_content()
    {
        typeof(SetupFallbackUse).GetProperties().Select(property => property.Name)
            .ShouldBe(["Id", "Kind", "PlaybookKey", "Error", "Reason", "Uses", "LastUsedUtc"], ignoreOrder: true);
    }

    [Test]
    public void Every_playbook_key_and_every_error_of_the_server_fits_its_column()
    {
        foreach (var playbook in new SetupPlaybookCatalogue().All)
        {
            playbook.Key.Length.ShouldBeLessThanOrEqualTo(FieldLimits.SetupPlaybookKeyLength, playbook.Key);
        }

        foreach (var error in SetupErrorUniverse.All)
        {
            error.Length.ShouldBeLessThanOrEqualTo(FieldLimits.SetupErrorLength, error);
        }
    }
}
