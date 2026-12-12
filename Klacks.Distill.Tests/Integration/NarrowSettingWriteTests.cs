// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The single-column writes of the assistant's setting actions: each changes its column and the time only, keeps every other column,
/// and without a stored row inserts one that holds only its own value (the speech row with the defaults the handler passes).
/// </summary>
[TestFixture]
public class NarrowSettingWriteTests
{
    private const string Language = "de";
    private const string OtherLanguage = "fr";
    private const int Budget = 40_000;
    private const string Voice = "supertonic:M3";

    private static readonly DateTime First = new(2026, 12, 3, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Second = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_budget_write_keeps_the_language()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveAsync(Language, Budget, First, CancellationToken.None);
            await new DistillSettingsRepository(context).SaveDailyTokenBudgetAsync(0, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.DistillSettings.AsNoTracking().SingleAsync();
        row.NoteLanguage.ShouldBe(Language);
        row.DailyTokenBudget.ShouldBe(0);
        row.UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task The_polling_writes_keep_language_budget_and_each_other()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new DistillSettingsRepository(context);
            await repository.SaveAsync(Language, Budget, First, CancellationToken.None);
            await repository.SavePollIntervalAsync(60, First, CancellationToken.None);
            await repository.SaveAutoPollingAsync(false, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.DistillSettings.AsNoTracking().SingleAsync();
        row.NoteLanguage.ShouldBe(Language);
        row.DailyTokenBudget.ShouldBe(Budget);
        row.PollIntervalMinutes.ShouldBe(60);
        row.AutoPollingEnabled.ShouldBeFalse();
        row.UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task Without_a_row_the_interval_write_stores_the_interval_only()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SavePollIntervalAsync(30, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.DistillSettings.AsNoTracking().SingleAsync();
        row.PollIntervalMinutes.ShouldBe(30);
        row.AutoPollingEnabled.ShouldBeTrue();
        row.NoteLanguage.ShouldBeNull();
        row.DailyTokenBudget.ShouldBeNull();
    }

    [Test]
    public async Task Without_a_row_the_language_write_stores_the_language_only()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await new DistillSettingsRepository(context).SaveNoteLanguageAsync(OtherLanguage, Second, CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.DistillSettings.AsNoTracking().SingleAsync();
        row.NoteLanguage.ShouldBe(OtherLanguage);
        row.DailyTokenBudget.ShouldBeNull();
    }

    [Test]
    public async Task The_speech_writes_keep_engine_and_the_other_value()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SpeechSettingsRepository(context);
            await repository.SaveAsync(SpeechEngine.None, true, Voice, null, null, First, CancellationToken.None);
            (await repository.UpdateSpokenRepliesAsync(false, Second, CancellationToken.None)).ShouldBeTrue();
            (await repository.UpdateReplyVoiceAsync("supertonic:F2", Second, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        var row = await check.SpeechSettings.AsNoTracking().SingleAsync();
        row.Engine.ShouldBe(SpeechEngine.None);
        row.SpokenReplies.ShouldBe(false);
        row.ReplyVoice.ShouldBe("supertonic:F2");
        row.UpdatedUtc.ShouldBe(Second);
    }

    [Test]
    public async Task The_speech_writes_without_a_row_write_nothing()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SpeechSettingsRepository(context);
            (await repository.UpdateSpokenRepliesAsync(false, Second, CancellationToken.None)).ShouldBeFalse();
            (await repository.UpdateReplyVoiceAsync(Voice, Second, CancellationToken.None)).ShouldBeFalse();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.SpeechSettings.AsNoTracking().CountAsync()).ShouldBe(0);
    }
}
