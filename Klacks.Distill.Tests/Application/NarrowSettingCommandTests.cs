// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The narrow commands the assistant's actions send: each changes exactly its own field, returns the effective value before the
/// change, refuses a value outside its domain without writing, and never touches engine, address or key.
/// </summary>
[TestFixture]
public class NarrowSettingCommandTests
{
    private static readonly DateTime Now = new(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc);

    private IDistillSettingsRepository _settings = null!;
    private FakeSpeechSettingsRepository _speech = null!;

    [SetUp]
    public void SetUp()
    {
        _settings = Substitute.For<IDistillSettingsRepository>();
        _speech = new FakeSpeechSettingsRepository();
    }

    [Test]
    public async Task Set_budget_changes_the_budget_only_and_returns_the_stored_one()
    {
        _settings.FindAsync(Arg.Any<CancellationToken>())
            .Returns(new DistillSetting { NoteLanguage = "de", DailyTokenBudget = 40_000 });

        var before = await BudgetHandler().Handle(new SetDailyTokenBudgetCommand(0), CancellationToken.None);

        before.ShouldBe(40_000);
        await _settings.Received(1).SaveDailyTokenBudgetAsync(0, Now, Arg.Any<CancellationToken>());
        await _settings.DidNotReceiveWithAnyArgs().SaveAsync(default!, default, default, default);
        await _settings.DidNotReceiveWithAnyArgs().SaveNoteLanguageAsync(default!, default, default);
    }

    [Test]
    public async Task Set_budget_without_a_stored_row_returns_the_configured_one()
    {
        var before = await BudgetHandler().Handle(new SetDailyTokenBudgetCommand(5000), CancellationToken.None);

        before.ShouldBe(Options().Value.DailyTokenBudget);
    }

    [TestCase(-1)]
    [TestCase(100_000_001)]
    public async Task Set_budget_outside_the_range_writes_nothing(int budget)
    {
        await Should.ThrowAsync<ArgumentOutOfRangeException>(
            () => BudgetHandler().Handle(new SetDailyTokenBudgetCommand(budget), CancellationToken.None));

        await _settings.DidNotReceiveWithAnyArgs().SaveDailyTokenBudgetAsync(default, default, default);
    }

    [Test]
    public async Task Set_language_changes_the_language_only_and_returns_the_effective_one()
    {
        _settings.FindAsync(Arg.Any<CancellationToken>()).Returns(new DistillSetting { DailyTokenBudget = 10 });

        var before = await LanguageHandler().Handle(new SetNoteLanguageCommand("fr"), CancellationToken.None);

        before.ShouldBe(Options().Value.NoteLanguage);
        await _settings.Received(1).SaveNoteLanguageAsync("fr", Now, Arg.Any<CancellationToken>());
        await _settings.DidNotReceiveWithAnyArgs().SaveDailyTokenBudgetAsync(default, default, default);
    }

    [TestCase("deutsch bitte")]
    [TestCase("abc-defghij")]
    public async Task Set_language_refuses_a_value_that_is_no_short_code(string language)
    {
        await Should.ThrowAsync<ArgumentException>(
            () => LanguageHandler().Handle(new SetNoteLanguageCommand(language), CancellationToken.None));

        await _settings.DidNotReceiveWithAnyArgs().SaveNoteLanguageAsync(default!, default, default);
    }

    [Test]
    public async Task Set_spoken_replies_never_changes_engine_address_or_key()
    {
        _speech.Stored = StoredSpeech();

        var before = await SpokenHandler().Handle(new SetSpokenRepliesCommand(false), CancellationToken.None);

        before.ShouldBeTrue();
        _speech.Stored.SpokenReplies.ShouldBeFalse();
        _speech.Stored.Engine.ShouldBe(SpeechEngine.None);
        _speech.Stored.LocalSttUrl.ShouldBe("https://stt.example.test/");
        _speech.Stored.ProtectedApiKey.ShouldBe("protected-key");
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:M2");
        _speech.Stored.UpdatedUtc.ShouldBe(Now);
    }

    [Test]
    public async Task Set_voice_never_changes_engine_address_key_or_switch()
    {
        _speech.Stored = StoredSpeech();

        var before = await VoiceHandler().Handle(new SetReplyVoiceCommand("supertonic:F3"), CancellationToken.None);

        before.ShouldBe("supertonic:M2");
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:F3");
        _speech.Stored.Engine.ShouldBe(SpeechEngine.None);
        _speech.Stored.SpokenReplies.ShouldBeTrue();
        _speech.Stored.LocalSttUrl.ShouldBe("https://stt.example.test/");
        _speech.Stored.ProtectedApiKey.ShouldBe("protected-key");
    }

    [Test]
    public async Task Without_a_stored_row_the_defaults_are_stored_with_the_new_value()
    {
        var before = await VoiceHandler().Handle(new SetReplyVoiceCommand("supertonic:F3"), CancellationToken.None);

        before.ShouldBe(SpeechVoiceIds.Default);
        _speech.Stored.ShouldNotBeNull();
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:F3");
        _speech.Stored.Engine.ShouldBe(SpeechEngine.LocalStt);
    }

    [Test]
    public async Task Set_voice_refuses_a_voice_outside_the_list()
    {
        _speech.Stored = StoredSpeech();

        await Should.ThrowAsync<ArgumentException>(
            () => VoiceHandler().Handle(new SetReplyVoiceCommand("supertonic:F9"), CancellationToken.None));

        _speech.SaveCount.ShouldBe(0);
        _speech.Stored.ReplyVoice.ShouldBe("supertonic:M2");
    }

    private static SpeechSetting StoredSpeech() => new()
    {
        Id = SingleRowIds.SpeechSetting,
        Engine = SpeechEngine.None,
        LocalSttUrl = "https://stt.example.test/",
        ProtectedApiKey = "protected-key",
        SpokenReplies = true,
        ReplyVoice = "supertonic:M2",
        UpdatedUtc = Now.AddDays(-1),
    };

    private static IOptions<DistillOptions> Options() =>
        Microsoft.Extensions.Options.Options.Create(new DistillOptions { NoteLanguage = "it", DailyTokenBudget = 250_000 });

    private SetDailyTokenBudgetCommandHandler BudgetHandler() => new(_settings, Options(), new FixedClock(Now));

    private SetNoteLanguageCommandHandler LanguageHandler() => new(_settings, Options(), new FixedClock(Now));

    private SetSpokenRepliesCommandHandler SpokenHandler() =>
        new(_speech, TestSpeechTarget.Create(), new ManualTimeProvider(new DateTimeOffset(Now)));

    private SetReplyVoiceCommandHandler VoiceHandler() =>
        new(_speech, TestSpeechTarget.Create(), new ManualTimeProvider(new DateTimeOffset(Now)));
}
