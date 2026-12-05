// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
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
/// The owner-notification settings row and the event ledger against the test database: the defaults of a fresh row, what the database
/// itself refuses (a second settings row, a language outside the four, a malformed subject key, a second open row of one event), the
/// bot and pairing writes with their state, and the dispatch columns with their one-transaction reserve and revert.
/// </summary>
[TestFixture]
public class OwnerNotificationRepositoryTests
{
    private const string CheckViolation = "23514";
    private const string ProtectedToken = "protected-token-marker-7f3a";
    private const string BotName = "distill_owner_bot";
    private const long ChatId = 987654321012L;
    private const int SecondRowId = 2;
    private const int SubjectKeyTooLong = 65;
    private const int RaceRounds = 10;
    private const int RetentionDays = 30;
    private const int MinHours = OwnerNotificationRules.MinHoursBetweenMessages;

    private static readonly DateTime Now = new(2026, 12, 2, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Earlier = new(2026, 12, 2, 7, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    private static ManualTimeProvider ClockAt(DateTime utc) => new(new DateTimeOffset(utc, TimeSpan.Zero));

    private static OwnerNotificationSettingsRepository Settings(DistillDbContext context) =>
        new(context, ClockAt(Now));

    private static OwnerNotificationEventRepository Events(DistillDbContext context) =>
        new(context, ClockAt(Now));

    private static OwnerNotificationEvent Row(string key, OwnerNotificationKind kind, DateTime dueUtc) => new()
    {
        Id = Guid.NewGuid(),
        Kind = kind,
        SubjectKey = key,
        ConditionSinceUtc = Earlier,
        DueUtc = dueUtc,
    };

    [Test]
    public async Task Defaults_are_off_de_not_configured_and_no_token()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO owner_notification_setting (id, updated_utc) VALUES ({SingleRowIds.OwnerNotificationSetting}, {Now})");
        }

        await using var check = TestDatabase.CreateContext();
        var found = await Settings(check).GetAsync(CancellationToken.None);

        found.TelegramEnabled.ShouldBeFalse();
        found.Language.ShouldBe("de");
        found.ChannelState.ShouldBe(OwnerNotificationChannelState.NotConfigured);
        found.ProtectedBotToken.ShouldBeNull();
        found.BotUserName.ShouldBeNull();
        found.ChatId.ShouldBeNull();
        found.PairedUtc.ShouldBeNull();
        found.LinkBaseUrl.ShouldBeNull();
        found.LastSentUtc.ShouldBeNull();
        found.NextAttemptUtc.ShouldBeNull();
    }

    [Test]
    public async Task Reading_without_a_stored_row_gives_the_defaults_and_stores_nothing()
    {
        await using var context = TestDatabase.CreateContext();

        var found = await Settings(context).GetAsync(CancellationToken.None);

        found.TelegramEnabled.ShouldBeFalse();
        found.Language.ShouldBe("de");
        found.ChannelState.ShouldBe(OwnerNotificationChannelState.NotConfigured);
        (await context.OwnerNotificationSettings.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_second_settings_row_is_refused()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_notification_setting (id, updated_utc) VALUES ({SecondRowId}, {Now})"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_language_outside_the_four_is_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_notification_setting (id, updated_utc, language) VALUES ({SingleRowIds.OwnerNotificationSetting}, {Now}, 'xx')"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task A_pairing_without_a_time_or_a_time_without_a_chat_is_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_notification_setting (id, updated_utc, chat_id) VALUES ({SingleRowIds.OwnerNotificationSetting}, {Now}, {ChatId})"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task The_language_alone_is_saved_and_the_other_choices_stay()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveOwnerChoicesAsync(true, "de", "https://distill.example.org", CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveLanguageAsync("en", CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationSettings.CountAsync()).ShouldBe(1);
        var found = await Settings(check).GetAsync(CancellationToken.None);
        found.Language.ShouldBe("en");
        found.TelegramEnabled.ShouldBeTrue();
        found.LinkBaseUrl.ShouldBe("https://distill.example.org");
    }

    [Test]
    public async Task The_owner_choices_round_trip_and_leave_one_row()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveOwnerChoicesAsync(true, "fr", "https://distill.example.org", CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveOwnerChoicesAsync(false, "it", null, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationSettings.CountAsync()).ShouldBe(1);
        var found = await Settings(check).GetAsync(CancellationToken.None);
        found.TelegramEnabled.ShouldBeFalse();
        found.Language.ShouldBe("it");
        found.LinkBaseUrl.ShouldBeNull();
        found.UpdatedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Two_simultaneous_first_saves_both_finish_and_leave_one_row()
    {
        for (var round = 0; round < RaceRounds; round++)
        {
            await TestDatabase.ResetAsync();
            await using var firstContext = TestDatabase.CreateContext();
            await using var secondContext = TestDatabase.CreateContext();

            await Task.WhenAll(
                Settings(firstContext).SaveOwnerChoicesAsync(true, "en", null, CancellationToken.None),
                Settings(secondContext).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None));

            await using var check = TestDatabase.CreateContext();
            (await check.OwnerNotificationSettings.CountAsync()).ShouldBe(1);
        }
    }

    [Test]
    public async Task Saving_a_bot_clears_the_pairing_and_the_state()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Now, CancellationToken.None);
            await Events(context).SaveNextAttemptAsync(Now.AddHours(1), CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync("another-protected-token", "other_bot", CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await Settings(check).GetAsync(CancellationToken.None);
        found.ProtectedBotToken.ShouldBe("another-protected-token");
        found.BotUserName.ShouldBe("other_bot");
        found.ChatId.ShouldBeNull();
        found.PairedUtc.ShouldBeNull();
        found.NextAttemptUtc.ShouldBe(Now.AddHours(1));
        found.ChannelState.ShouldBe(OwnerNotificationChannelState.NotConfigured);
    }

    [Test]
    public async Task Pairing_sets_ready()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Earlier, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await Settings(check).GetAsync(CancellationToken.None);
        found.ChatId.ShouldBe(ChatId);
        found.PairedUtc.ShouldBe(Earlier);
        found.ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
        found.ProtectedBotToken.ShouldBe(ProtectedToken);
    }

    [Test]
    public async Task Removing_the_recipient_keeps_the_token_and_removing_the_bot_removes_both()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Earlier, CancellationToken.None);
            await Settings(context).RemovePairedChatAsync(CancellationToken.None);
        }

        await using (var check = TestDatabase.CreateContext())
        {
            var found = await Settings(check).GetAsync(CancellationToken.None);
            found.ProtectedBotToken.ShouldBe(ProtectedToken);
            found.ChatId.ShouldBeNull();
            found.PairedUtc.ShouldBeNull();
            found.ChannelState.ShouldBe(OwnerNotificationChannelState.NotConfigured);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).RemoveBotAsync(CancellationToken.None);
        }

        await using var again = TestDatabase.CreateContext();
        var removed = await Settings(again).GetAsync(CancellationToken.None);
        removed.ProtectedBotToken.ShouldBeNull();
        removed.BotUserName.ShouldBeNull();
        removed.ChatId.ShouldBeNull();
    }

    [Test]
    public async Task The_channel_state_is_saved_and_leaves_the_rest_alone()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Earlier, CancellationToken.None);
            await Settings(context).SaveChannelStateAsync(OwnerNotificationChannelState.TokenRejected, ProtectedToken, ChatId, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var found = await Settings(check).GetAsync(CancellationToken.None);
        found.ChannelState.ShouldBe(OwnerNotificationChannelState.TokenRejected);
        found.ChatId.ShouldBe(ChatId);
        found.ProtectedBotToken.ShouldBe(ProtectedToken);
    }

    [Test]
    public async Task The_channel_state_lands_only_when_the_token_is_still_the_one_used()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Earlier, CancellationToken.None);
            (await Settings(context).SaveChannelStateAsync(OwnerNotificationChannelState.TokenRejected, "another-token", ChatId, CancellationToken.None))
                .ShouldBeFalse();
        }

        await using (var check = TestDatabase.CreateContext())
        {
            (await Settings(check).GetAsync(CancellationToken.None)).ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
            await Settings(check).RemoveBotAsync(CancellationToken.None);
            (await Settings(check).SaveChannelStateAsync(OwnerNotificationChannelState.TokenRejected, ProtectedToken, ChatId, CancellationToken.None))
                .ShouldBeFalse();
        }

        await using var again = TestDatabase.CreateContext();
        (await Settings(again).GetAsync(CancellationToken.None)).ChannelState.ShouldBe(OwnerNotificationChannelState.NotConfigured);
    }

    [Test]
    public async Task The_channel_state_lands_only_when_the_chat_is_still_the_one_used()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Earlier, CancellationToken.None);
            (await Settings(context).SaveChannelStateAsync(OwnerNotificationChannelState.RecipientUnreachable, ProtectedToken, ChatId + 1, CancellationToken.None))
                .ShouldBeFalse();
        }

        await using (var check = TestDatabase.CreateContext())
        {
            (await Settings(check).GetAsync(CancellationToken.None)).ChannelState.ShouldBe(OwnerNotificationChannelState.Ready);
            await Settings(check).RemovePairedChatAsync(CancellationToken.None);
            (await Settings(check).SaveChannelStateAsync(OwnerNotificationChannelState.RecipientUnreachable, ProtectedToken, ChatId, CancellationToken.None))
                .ShouldBeFalse();
        }

        await using var again = TestDatabase.CreateContext();
        (await Settings(again).GetAsync(CancellationToken.None)).ChannelState.ShouldBe(OwnerNotificationChannelState.NotConfigured);
    }

    [TestCase("deadline:ABC")]
    [TestCase("deadline abc")]
    [TestCase("")]
    public async Task The_subject_key_shape_is_enforced(string key)
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<DbUpdateException>(() => Events(context).AddAsync([Row(key, OwnerNotificationKind.DeadlineSoon, Now)], CancellationToken.None));

        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task A_subject_key_of_65_characters_is_refused_and_one_of_64_is_stored()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([Row(new string('a', SubjectKeyTooLong - 1), OwnerNotificationKind.SignInLost, Now)], CancellationToken.None);
        }

        await using var tooLong = TestDatabase.CreateContext();
        var exception = await Should.ThrowAsync<DbUpdateException>(
            () => Events(tooLong).AddAsync([Row(new string('a', SubjectKeyTooLong), OwnerNotificationKind.SignInLost, Now)], CancellationToken.None));
        exception.InnerException.ShouldBeOfType<PostgresException>();
    }

    [Test]
    public async Task A_kind_the_enum_does_not_know_is_refused_by_the_database()
    {
        await using var context = TestDatabase.CreateContext();

        var exception = await Should.ThrowAsync<PostgresException>(() => context.Database.ExecuteSqlAsync(
            $"INSERT INTO owner_notification_event (id, kind, subject_key, condition_since_utc, due_utc) VALUES ({Guid.NewGuid()}, 99, 'budget:20261202', {Earlier}, {Now})"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Only_one_open_row_per_kind_and_key()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([Row("budget:20261202", OwnerNotificationKind.BudgetUsedUp, Now)], CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var sibling = Row("budget:20261203", OwnerNotificationKind.BudgetUsedUp, Now);
            await Events(context).AddAsync([Row("budget:20261202", OwnerNotificationKind.BudgetUsedUp, Now), sibling], CancellationToken.None);
            (await Events(context).ListOpenAsync(CancellationToken.None)).Count.ShouldBe(2);
            (await context.OwnerNotificationEvents.CountAsync()).ShouldBe(2);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([Row("budget:20261202", OwnerNotificationKind.SignInLost, Now)], CancellationToken.None);
            var open = await Events(context).ListOpenAsync(CancellationToken.None);
            await Events(context).ResolveAsync([open.First(row => row.Kind == OwnerNotificationKind.BudgetUsedUp && row.SubjectKey == "budget:20261202").Id], Now, CancellationToken.None);
        }

        await using var again = TestDatabase.CreateContext();
        await Events(again).AddAsync([Row("budget:20261202", OwnerNotificationKind.BudgetUsedUp, Now)], CancellationToken.None);
        (await Events(again).ListOpenAsync(CancellationToken.None)).Count.ShouldBe(3);
        (await again.OwnerNotificationEvents.CountAsync()).ShouldBe(4);
    }

    [Test]
    public async Task Resolving_marks_only_the_named_open_rows_and_keeps_an_earlier_resolution_time()
    {
        var first = Row("signin:aaa", OwnerNotificationKind.SignInLost, Now);
        var second = Row("signin:bbb", OwnerNotificationKind.SignInLost, Now);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([first, second], CancellationToken.None);
            await Events(context).ResolveAsync([first.Id], Earlier, CancellationToken.None);
            await Events(context).ResolveAsync([first.Id], Now, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var rows = await check.OwnerNotificationEvents.AsNoTracking().ToListAsync();
        rows.Single(row => row.Id == first.Id).ResolvedUtc.ShouldBe(Earlier);
        rows.Single(row => row.Id == second.Id).ResolvedUtc.ShouldBeNull();
        (await Events(check).ListOpenAsync(CancellationToken.None)).Select(row => row.Id).ShouldBe([second.Id]);
    }

    [Test]
    public async Task Reserve_marks_only_due_unreported_rows_sets_last_sent_and_returns_the_previous()
    {
        var due = Row("signin:due", OwnerNotificationKind.SignInLost, Now);
        var dueEarlier = Row("deadline:due:20261203", OwnerNotificationKind.DeadlineSoon, Earlier);
        var notYetDue = Row("fetch:later", OwnerNotificationKind.FetchFailing, Now.AddHours(1));
        var resolved = Row("signin:resolved", OwnerNotificationKind.SignInLost, Earlier);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([due, dueEarlier, notYetDue, resolved], CancellationToken.None);
            await Events(context).ResolveAsync([resolved.Id], Earlier, CancellationToken.None);
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await context.Database.ExecuteSqlAsync($"UPDATE owner_notification_setting SET last_sent_utc = {Earlier}");
        }

        OwnerNotificationReservation reservation;
        await using (var context = TestDatabase.CreateContext())
        {
            reservation = await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None);
        }

        reservation.Rows.Select(row => row.Id).ShouldBe([dueEarlier.Id, due.Id], ignoreOrder: true);
        reservation.PreviousLastSentUtc.ShouldBe(Earlier);
        await using var check = TestDatabase.CreateContext();
        var rows = await check.OwnerNotificationEvents.AsNoTracking().ToListAsync();
        rows.Single(row => row.Id == due.Id).ReportedUtc.ShouldBe(Now);
        rows.Single(row => row.Id == dueEarlier.Id).ReportedUtc.ShouldBe(Now);
        rows.Single(row => row.Id == notYetDue.Id).ReportedUtc.ShouldBeNull();
        rows.Single(row => row.Id == resolved.Id).ReportedUtc.ShouldBeNull();
        (await Settings(check).GetAsync(CancellationToken.None)).LastSentUtc.ShouldBe(Now);

        await using var again = TestDatabase.CreateContext();
        (await Events(again).ReserveDueAsync(Now, MinHours, CancellationToken.None)).Rows.ShouldBeEmpty();
    }

    [Test]
    public async Task Reserve_returns_nothing_while_the_last_message_is_within_the_cap()
    {
        var due = Row("signin:due", OwnerNotificationKind.SignInLost, Now);
        var lastSent = Now.AddHours(-1);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([due], CancellationToken.None);
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await context.Database.ExecuteSqlAsync($"UPDATE owner_notification_setting SET last_sent_utc = {lastSent}");
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None)).Rows.ShouldBeEmpty();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationEvents.AsNoTracking().SingleAsync()).ReportedUtc.ShouldBeNull();
        (await Settings(check).GetAsync(CancellationToken.None)).LastSentUtc.ShouldBe(lastSent);
    }

    [Test]
    public async Task A_second_dispatch_after_the_first_reserved_gets_nothing_even_for_a_row_that_became_due_meanwhile()
    {
        var first = Row("signin:first", OwnerNotificationKind.SignInLost, Now);
        var second = Row("signin:second", OwnerNotificationKind.SignInLost, Now);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([first], CancellationToken.None);
        }

        OwnerNotificationReservation firstReservation;
        await using (var one = TestDatabase.CreateContext())
        {
            firstReservation = await Events(one).ReserveDueAsync(Now, MinHours, CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([second], CancellationToken.None);
        }

        await using (var two = TestDatabase.CreateContext())
        {
            (await Events(two).ReserveDueAsync(Now, MinHours, CancellationToken.None)).Rows.ShouldBeEmpty();
        }

        firstReservation.Rows.Select(row => row.Id).ShouldBe([first.Id]);
        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationEvents.AsNoTracking().SingleAsync(row => row.Id == second.Id)).ReportedUtc.ShouldBeNull();
        (await Settings(check).GetAsync(CancellationToken.None)).LastSentUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Two_simultaneous_dispatches_reserve_once()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync(
                [Row("signin:a", OwnerNotificationKind.SignInLost, Now), Row("signin:b", OwnerNotificationKind.SignInLost, Now)],
                CancellationToken.None);
        }

        for (var round = 0; round < RaceRounds; round++)
        {
            await using (var reset = TestDatabase.CreateContext())
            {
                await reset.Database.ExecuteSqlAsync($"UPDATE owner_notification_event SET reported_utc = NULL");
                await reset.Database.ExecuteSqlAsync($"UPDATE owner_notification_setting SET last_sent_utc = NULL");
            }

            var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(async _ =>
            {
                await using var context = TestDatabase.CreateContext();
                return await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None);
            }));

            results.Count(result => result.Rows.Count > 0).ShouldBe(1);
            results.Sum(result => result.Rows.Count).ShouldBe(2);
        }
    }

    [Test]
    public async Task A_late_revert_does_not_restore_the_last_sent_time_of_a_newer_reservation()
    {
        var first = Row("signin:first", OwnerNotificationKind.SignInLost, Now);
        var second = Row("signin:second", OwnerNotificationKind.SignInLost, Now.AddHours(MinHours + 1));
        var later = Now.AddHours(MinHours + 1);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([first, second], CancellationToken.None);
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await context.Database.ExecuteSqlAsync($"UPDATE owner_notification_setting SET last_sent_utc = {Earlier}");
        }

        OwnerNotificationReservation firstReservation;
        await using (var one = TestDatabase.CreateContext())
        {
            firstReservation = await Events(one).ReserveDueAsync(Now, MinHours, CancellationToken.None);
        }

        await using (var two = TestDatabase.CreateContext())
        {
            (await Events(two).ReserveDueAsync(later, MinHours, CancellationToken.None)).Rows.Select(row => row.Id).ShouldBe([second.Id]);
        }

        await using (var revert = TestDatabase.CreateContext())
        {
            await Events(revert).RevertReservationAsync(firstReservation, later.AddMinutes(10), CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var rows = await check.OwnerNotificationEvents.AsNoTracking().ToListAsync();
        rows.Single(row => row.Id == first.Id).ReportedUtc.ShouldBeNull();
        rows.Single(row => row.Id == second.Id).ReportedUtc.ShouldBe(later);
        var settings = await Settings(check).GetAsync(CancellationToken.None);
        settings.LastSentUtc.ShouldBe(later);
        settings.NextAttemptUtc.ShouldBe(later.AddMinutes(10));
    }

    [Test]
    public async Task An_empty_reservation_changes_nothing()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([Row("fetch:later", OwnerNotificationKind.FetchFailing, Now.AddHours(1))], CancellationToken.None);
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await context.Database.ExecuteSqlAsync($"UPDATE owner_notification_setting SET last_sent_utc = {Earlier}");
        }

        OwnerNotificationReservation reservation;
        await using (var context = TestDatabase.CreateContext())
        {
            reservation = await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None);
        }

        reservation.Rows.ShouldBeEmpty();
        reservation.PreviousLastSentUtc.ShouldBeNull();
        await using var check = TestDatabase.CreateContext();
        (await Settings(check).GetAsync(CancellationToken.None)).LastSentUtc.ShouldBe(Earlier);
        (await check.OwnerNotificationEvents.AsNoTracking().SingleAsync()).ReportedUtc.ShouldBeNull();
    }

    [Test]
    public async Task An_empty_reservation_creates_no_settings_row()
    {
        await using var context = TestDatabase.CreateContext();

        (await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None)).Rows.ShouldBeEmpty();

        (await context.OwnerNotificationSettings.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Reserving_without_a_stored_settings_row_creates_it_with_the_last_sent_time()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([Row("signin:due", OwnerNotificationKind.SignInLost, Now)], CancellationToken.None);
            var reservation = await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None);
            reservation.Rows.Count.ShouldBe(1);
            reservation.PreviousLastSentUtc.ShouldBeNull();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationSettings.CountAsync()).ShouldBe(1);
        (await Settings(check).GetAsync(CancellationToken.None)).LastSentUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Revert_makes_them_due_again_and_restores_last_sent_in_one_transaction()
    {
        var due = Row("signin:due", OwnerNotificationKind.SignInLost, Now);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([due], CancellationToken.None);
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await context.Database.ExecuteSqlAsync($"UPDATE owner_notification_setting SET last_sent_utc = {Earlier}");
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var reservation = await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None);
            await Events(context).RevertReservationAsync(reservation, Now.AddMinutes(10), CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationEvents.AsNoTracking().SingleAsync()).ReportedUtc.ShouldBeNull();
        var settings = await Settings(check).GetAsync(CancellationToken.None);
        settings.LastSentUtc.ShouldBe(Earlier);
        settings.NextAttemptUtc.ShouldBe(Now.AddMinutes(10));

        await using var again = TestDatabase.CreateContext();
        (await Events(again).ReserveDueAsync(Now, MinHours, CancellationToken.None)).Rows.Count.ShouldBe(1);
    }

    [Test]
    public async Task Revert_of_a_first_ever_reservation_restores_no_last_sent_and_a_row_resolved_meanwhile_stays_resolved()
    {
        var first = Row("signin:first", OwnerNotificationKind.SignInLost, Now);
        var second = Row("signin:second", OwnerNotificationKind.SignInLost, Now);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([first, second], CancellationToken.None);
            var reservation = await Events(context).ReserveDueAsync(Now, MinHours, CancellationToken.None);
            await Events(context).ResolveAsync([second.Id], Now, CancellationToken.None);
            await Events(context).RevertReservationAsync(reservation, null, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var rows = await check.OwnerNotificationEvents.AsNoTracking().ToListAsync();
        rows.Single(row => row.Id == first.Id).ReportedUtc.ShouldBeNull();
        rows.Single(row => row.Id == second.Id).ResolvedUtc.ShouldBe(Now);
        var settings = await Settings(check).GetAsync(CancellationToken.None);
        settings.LastSentUtc.ShouldBeNull();
        settings.NextAttemptUtc.ShouldBeNull();
    }

    [Test]
    public async Task The_next_attempt_is_saved_and_cleared()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).SaveNextAttemptAsync(Now.AddHours(1), CancellationToken.None);
        }

        await using (var check = TestDatabase.CreateContext())
        {
            (await Settings(check).GetAsync(CancellationToken.None)).NextAttemptUtc.ShouldBe(Now.AddHours(1));
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).SaveNextAttemptAsync(null, CancellationToken.None);
        }

        await using var again = TestDatabase.CreateContext();
        (await Settings(again).GetAsync(CancellationToken.None)).NextAttemptUtc.ShouldBeNull();
    }

    [Test]
    public async Task Resolved_rows_older_than_the_cutoff_are_deleted_and_open_ones_stay()
    {
        var oldResolved = Row("signin:old", OwnerNotificationKind.SignInLost, Earlier);
        var freshResolved = Row("signin:fresh", OwnerNotificationKind.SignInLost, Earlier);
        var open = Row("signin:open", OwnerNotificationKind.SignInLost, Earlier);
        var cutoff = Now.AddDays(-RetentionDays);
        await using (var context = TestDatabase.CreateContext())
        {
            await Events(context).AddAsync([oldResolved, freshResolved, open], CancellationToken.None);
            await Events(context).ResolveAsync([oldResolved.Id], cutoff.AddSeconds(-1), CancellationToken.None);
            await Events(context).ResolveAsync([freshResolved.Id], cutoff.AddSeconds(1), CancellationToken.None);
        }

        await using (var context = TestDatabase.CreateContext())
        {
            (await Events(context).DeleteResolvedBeforeAsync(cutoff, CancellationToken.None)).ShouldBe(1);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.OwnerNotificationEvents.AsNoTracking().Select(row => row.Id).ToListAsync())
            .ShouldBe([freshResolved.Id, open.Id], ignoreOrder: true);
    }

    [Test]
    public async Task ToString_has_no_token_and_no_chat_id()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await Settings(context).SaveBotAsync(ProtectedToken, BotName, CancellationToken.None);
            await Settings(context).SavePairedChatAsync(ChatId, Earlier, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var settings = await Settings(check).GetAsync(CancellationToken.None);
        var row = Row("signin:marker-key", OwnerNotificationKind.SignInLost, Now);

        var texts = new[] { settings.ToString()!, row.ToString()!, new OwnerNotificationReservation([row], Earlier, Now).ToString() };

        foreach (var text in texts)
        {
            text.ShouldNotContain(ProtectedToken);
            text.ShouldNotContain(BotName);
            text.ShouldNotContain(ChatId.ToString());
            text.ShouldNotContain("marker-key");
        }

        settings.ToString().ShouldContain(nameof(OwnerNotificationSetting));
        row.ToString().ShouldContain(nameof(OwnerNotificationKind.SignInLost));
    }
}
