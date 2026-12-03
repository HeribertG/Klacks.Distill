// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The fixed value domain of each action kind and the class table: which directions run at once and which wait for the owner.
/// </summary>
[TestFixture]
public class AssistantActionValueRulesTests
{
    [TestCase("0")]
    [TestCase("1000")]
    [TestCase("100000000")]
    public void Budget_from_zero_to_the_maximum_is_valid(string value) =>
        AssistantActionValueRules.IsValid(AssistantActionKind.DailyTokenLimit, value).ShouldBeTrue();

    [TestCase("-1")]
    [TestCase("100000001")]
    [TestCase("1e3")]
    [TestCase(" 5")]
    [TestCase("١٢")]
    [TestCase("")]
    [TestCase(null)]
    public void Budget_outside_the_range_or_not_plain_digits_is_refused(string? value) =>
        AssistantActionValueRules.IsValid(AssistantActionKind.DailyTokenLimit, value).ShouldBeFalse();

    [Test]
    public void Voice_must_be_one_of_the_ten()
    {
        foreach (var voice in SpeechVoiceIds.All)
        {
            AssistantActionValueRules.IsValid(AssistantActionKind.ReplyVoice, voice).ShouldBeTrue();
        }

        AssistantActionValueRules.IsValid(AssistantActionKind.ReplyVoice, "supertonic:F6").ShouldBeFalse();
        AssistantActionValueRules.IsValid(AssistantActionKind.ReplyVoice, "SUPERTONIC:F1").ShouldBeFalse();
    }

    [TestCase("5", true)]
    [TestCase("1440", true)]
    [TestCase("4", false)]
    [TestCase("1441", false)]
    [TestCase("-5", false)]
    [TestCase("15.0", false)]
    [TestCase(null, false)]
    public void Reading_interval_stays_inside_the_polling_limits(string? value, bool valid) =>
        AssistantActionValueRules.IsValid(AssistantActionKind.ReadingInterval, value).ShouldBe(valid);

    [TestCase("de", true)]
    [TestCase("en-GB", true)]
    [TestCase("pt-BR", true)]
    [TestCase("deutsch bitte", false)]
    [TestCase("d", false)]
    [TestCase("zh-Hant-TW-x", false)]
    [TestCase("abc-defghij", false)]
    public void Language_must_fit_the_note_language_pattern_and_column(string value, bool valid) =>
        AssistantActionValueRules.IsValid(AssistantActionKind.NoteLanguage, value).ShouldBe(valid);

    [Test]
    public void A_value_longer_than_32_characters_is_refused() =>
        AssistantActionValueRules.IsValid(AssistantActionKind.DailyTokenLimit, new string('1', AssistantActionDefaults.MaxValueLength + 1))
            .ShouldBeFalse();

    [TestCase(AssistantActionKind.NotesDone)]
    [TestCase(AssistantActionKind.NotesKeptOpen)]
    [TestCase(AssistantActionKind.SpokenReplies)]
    public void Flags_are_true_or_false_only(AssistantActionKind kind)
    {
        AssistantActionValueRules.IsValid(kind, "true").ShouldBeTrue();
        AssistantActionValueRules.IsValid(kind, "false").ShouldBeTrue();
        AssistantActionValueRules.IsValid(kind, "True").ShouldBeFalse();
        AssistantActionValueRules.IsValid(kind, "1").ShouldBeFalse();
    }

    [Test]
    public void Fetch_takes_no_value()
    {
        AssistantActionValueRules.IsValid(AssistantActionKind.FetchNow, null).ShouldBeTrue();
        AssistantActionValueRules.IsValid(AssistantActionKind.FetchNow, "true").ShouldBeFalse();
    }

    [TestCase(AssistantActionKind.FetchNow, null, AssistantActionClass.Direct)]
    [TestCase(AssistantActionKind.NotesDone, "false", AssistantActionClass.Direct)]
    [TestCase(AssistantActionKind.NotesKeptOpen, "true", AssistantActionClass.Direct)]
    [TestCase(AssistantActionKind.NotesDone, "true", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.NotesKeptOpen, "false", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.NotesDone, "junk", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.DailyTokenLimit, "0", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.NoteLanguage, "de", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.SpokenReplies, "false", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.ReplyVoice, "supertonic:M1", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.AutomaticReading, "true", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.AutomaticReading, "false", AssistantActionClass.Confirm)]
    [TestCase(AssistantActionKind.ReadingInterval, "60", AssistantActionClass.Confirm)]
    public void Only_fetch_not_done_and_kept_open_run_at_once(AssistantActionKind kind, string? value, AssistantActionClass expected) =>
        AssistantActionClassTable.Of(kind, value).ShouldBe(expected);
}
