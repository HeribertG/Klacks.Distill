// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public sealed class ChannelSetupRepositoryTests
{
    private static readonly DateTime First = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = new(2026, 12, 7, 11, 0, 0, DateTimeKind.Utc);
    private const int RaceRounds = 10;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task Without_a_row_the_guide_reads_as_not_started_and_never_auto_opened()
    {
        await using var context = TestDatabase.CreateContext();

        var guide = await new ChannelSetupRepository(context).FindAsync(CancellationToken.None);

        guide.State.ShouldBe(ChannelSetupState.NotStarted);
        guide.AutoOpenedUtc.ShouldBeNull();
        guide.Choices.ShouldBeEmpty();
    }

    [Test]
    public async Task The_auto_open_is_claimed_once_also_by_two_contexts()
    {
        await using var first = TestDatabase.CreateContext();
        await using var second = TestDatabase.CreateContext();

        var claims = await Task.WhenAll(
            new ChannelSetupRepository(first).TryClaimAutoOpenAsync(First, CancellationToken.None),
            new ChannelSetupRepository(second).TryClaimAutoOpenAsync(First, CancellationToken.None));

        claims.Count(claimed => claimed).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var guide = await new ChannelSetupRepository(check).FindAsync(CancellationToken.None);
        guide.State.ShouldBe(ChannelSetupState.Choosing);
        guide.AutoOpenedUtc.ShouldBe(First);
    }

    [Test]
    public async Task A_guide_that_opened_itself_and_was_postponed_comes_back_exactly_once_also_for_two_contexts()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new ChannelSetupRepository(context);
            await repository.TryClaimAutoOpenAsync(First, CancellationToken.None);
            await repository.SetStateAsync(ChannelSetupState.Postponed, First, CancellationToken.None);
        }

        await using var first = TestDatabase.CreateContext();
        await using var second = TestDatabase.CreateContext();
        var claims = await Task.WhenAll(
            new ChannelSetupRepository(first).TryClaimComebackAsync(Later, CancellationToken.None),
            new ChannelSetupRepository(second).TryClaimComebackAsync(Later, CancellationToken.None));

        claims.Count(claimed => claimed).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        var checkRepository = new ChannelSetupRepository(check);
        var guide = await checkRepository.FindAsync(CancellationToken.None);
        guide.State.ShouldBe(ChannelSetupState.Choosing);
        guide.AutoReopenedUtc.ShouldBe(Later);
        await checkRepository.SetStateAsync(ChannelSetupState.Postponed, Later, CancellationToken.None);
        (await checkRepository.TryClaimComebackAsync(Later, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task A_self_opened_guide_left_open_without_an_answer_comes_back_and_one_with_choices_resumes_guiding()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelSetupRepository(context);
        await repository.TryClaimAutoOpenAsync(First, CancellationToken.None);
        await repository.ChooseAsync([SourceKind.Telegram], First, CancellationToken.None);
        await repository.SetStateAsync(ChannelSetupState.Postponed, First, CancellationToken.None);

        (await repository.TryClaimComebackAsync(Later, CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await new ChannelSetupRepository(check).FindAsync(CancellationToken.None)).State.ShouldBe(ChannelSetupState.Guiding);
    }

    [Test]
    public async Task A_guide_left_in_the_selection_after_opening_itself_comes_back()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelSetupRepository(context);
        await repository.TryClaimAutoOpenAsync(First, CancellationToken.None);

        (await repository.TryClaimComebackAsync(Later, CancellationToken.None)).ShouldBeTrue();
    }

    [TestCase(ChannelSetupState.Postponed)]
    [TestCase(ChannelSetupState.Finished)]
    public async Task A_guide_that_never_opened_itself_or_is_finished_never_comes_back(ChannelSetupState state)
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelSetupRepository(context);
        if (state == ChannelSetupState.Finished)
        {
            await repository.TryClaimAutoOpenAsync(First, CancellationToken.None);
        }

        await repository.SetStateAsync(state, First, CancellationToken.None);

        (await repository.TryClaimComebackAsync(Later, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task Choosing_replaces_the_choices_restarts_the_time_of_a_kind_chosen_again_and_clears_its_skip()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelSetupRepository(context);
        await repository.ChooseAsync([SourceKind.Telegram, SourceKind.Signal], First, CancellationToken.None);
        await repository.SkipAsync(SourceKind.Signal, CancellationToken.None);

        await repository.ChooseAsync([SourceKind.Signal, SourceKind.Mastodon], Later, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var guide = await new ChannelSetupRepository(check).FindAsync(CancellationToken.None);
        guide.State.ShouldBe(ChannelSetupState.Guiding);
        guide.Choices.Select(choice => choice.Kind).ShouldBe([SourceKind.Signal, SourceKind.Mastodon], ignoreOrder: true);
        guide.Choices.Single(choice => choice.Kind == SourceKind.Signal).Skipped.ShouldBeFalse();
        guide.Choices.Single(choice => choice.Kind == SourceKind.Signal).ChosenUtc.ShouldBe(Later);
    }

    [Test]
    public async Task Skip_marks_only_a_chosen_kind_and_reports_whether_it_did()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelSetupRepository(context);
        await repository.ChooseAsync([SourceKind.Telegram], First, CancellationToken.None);

        (await repository.SkipAsync(SourceKind.Telegram, CancellationToken.None)).ShouldBeTrue();
        (await repository.SkipAsync(SourceKind.Slack, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task The_state_is_set_and_read_back()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new ChannelSetupRepository(context);

        await repository.SetStateAsync(ChannelSetupState.Postponed, Later, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await new ChannelSetupRepository(check).FindAsync(CancellationToken.None)).State.ShouldBe(ChannelSetupState.Postponed);
    }

    [Test]
    public async Task A_second_row_and_an_unknown_state_or_kind_are_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();
        await new ChannelSetupRepository(context).SetStateAsync(ChannelSetupState.Guiding, First, CancellationToken.None);

        await ShouldViolateAsync(context, "INSERT INTO channel_setup_guide (id, state, updated_utc) VALUES (2, 0, now())",
            ChannelSetupCheckConstraints.GuideSingleRowName);
        await ShouldViolateAsync(context, "UPDATE channel_setup_guide SET state = 99", ChannelSetupCheckConstraints.GuideStateName);
        await ShouldViolateAsync(context, "INSERT INTO channel_setup_choice (kind, skipped, chosen_utc) VALUES (99, false, now())",
            ChannelSetupCheckConstraints.ChoiceKindName);
    }

    [Test]
    public async Task Two_choices_at_once_on_an_empty_table_both_succeed_and_one_of_them_is_stored()
    {
        IReadOnlyList<SourceKind> firstKinds = [SourceKind.Telegram, SourceKind.Mastodon];
        IReadOnlyList<SourceKind> secondKinds = [SourceKind.Telegram, SourceKind.Slack];
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using var first = TestDatabase.CreateContext();
            await using var second = TestDatabase.CreateContext();

            await Task.WhenAll(
                new ChannelSetupRepository(first).ChooseAsync(firstKinds, First, CancellationToken.None),
                new ChannelSetupRepository(second).ChooseAsync(secondKinds, Later, CancellationToken.None));

            await using var check = TestDatabase.CreateContext();
            var guide = await new ChannelSetupRepository(check).FindAsync(CancellationToken.None);
            guide.State.ShouldBe(ChannelSetupState.Guiding);
            var stored = guide.Choices.Select(choice => choice.Kind).ToHashSet();
            (stored.SetEquals(firstKinds) || stored.SetEquals(secondKinds)).ShouldBeTrue();
        }
    }

    [Test]
    public async Task The_model_has_no_pending_changes()
    {
        await using var context = TestDatabase.CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    private static async Task ShouldViolateAsync(DistillDbContext context, string sql, string constraintName)
    {
        var failure = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlRawAsync(sql));

        failure.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        failure.ConstraintName.ShouldBe(constraintName);
    }
}
