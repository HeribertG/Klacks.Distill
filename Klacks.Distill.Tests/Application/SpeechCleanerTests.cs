// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Assistant.SpeechCorrection;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services.Speech;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The local cleanup of a dictated German text: it runs only with a configured local address and German speech, sends the request as
/// measured (model card instruction, language line, dictionary of the name list, transcript tags), charges every call against the daily
/// budget and is skipped when the budget does not fit, takes an answer only when the guard accepts it, keeps the text on every failure
/// and on the time limit (which goes to the slowness tally), and logs no text.
/// </summary>
[TestFixture]
public class SpeechCleanerTests
{
    private const string German = "de";
    private const string Address = "http://127.0.0.1:8090/";
    private const string Heard = "ähm setz das intervall auf fünfzehn nee auf dreißig minuten";
    private const string Cleaned = "Setz das Intervall auf 30 Minuten.";
    private const string TextMarker = "intervall";

    private static readonly DateTime Now = new(2026, 12, 12, 9, 0, 0, DateTimeKind.Utc);

    private ILocalCleanupClient _client = null!;
    private IDistillSettingsProvider _settings = null!;
    private RecordingUsageRepository _usage = null!;
    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private SpeechCleanupSlownessTally _tally = null!;
    private string? _url;
    private int _budget;

    [SetUp]
    public void SetUp()
    {
        _client = Substitute.For<ILocalCleanupClient>();
        _client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs(new SpeechCleanupCompletion(Cleaned, 150, 12));
        _settings = Substitute.For<IDistillSettingsProvider>();
        _usage = new RecordingUsageRepository();
        _time = new ManualTimeProvider(new DateTimeOffset(Now, TimeSpan.Zero));
        _logs = new LogCapture();
        _tally = new SpeechCleanupSlownessTally();
        _url = Address;
        _budget = 1_000_000;
        _settings.GetAsync(Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(new EffectiveDistillSettings("de", _budget, StartGreetingMode.Model)));
    }

    [Test]
    public async Task An_accepted_cleanup_comes_back_charged_with_the_reported_tokens_and_the_request_is_as_measured()
    {
        var cleaned = await Create().CleanAsync(Heard, German, ["Distill", "Dodi"], CancellationToken.None);

        cleaned.ShouldBe(Cleaned);
        await _client.Received(1).CompleteAsync(
            Address,
            Arg.Is<SpeechCleanupRequest>(request =>
                request.Model == SpeechServiceOptions.DefaultCleanupModel
                && request.SystemText == SpeechCleanupPrompt.Instruction + "\n\n" + SpeechCleanupPrompt.GermanLanguageLine + "\n\n"
                    + SpeechCleanupPrompt.DictionaryPrefix + "Distill, Dodi"
                && request.UserText == "<transcript>\n" + Heard + "\n</transcript>"
                && request.Temperature == 0
                && request.MaxTokens == SpeechCleanupServiceLimits.MaxOutputTokens),
            Arg.Any<CancellationToken>());
        _usage.Added.ShouldHaveSingleItem().ShouldBe((DateOnly.FromDateTime(Now), 150, 12, CancellationToken.None));
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(TextMarker, Case.Insensitive);
    }

    [Test]
    public async Task Without_a_configured_address_nothing_is_asked_or_charged()
    {
        _url = null;

        (await Create().CleanAsync(Heard, German, [], CancellationToken.None)).ShouldBeNull();

        await _client.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, default);
        _usage.Added.ShouldBeEmpty();
    }

    [TestCase("https://cleanup.example.com/")]
    [TestCase("http://cleanup.example.com:8090/")]
    public async Task An_address_that_is_not_local_is_never_called(string address)
    {
        _url = address;

        (await Create().CleanAsync(Heard, German, [], CancellationToken.None)).ShouldBeNull();

        await _client.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, default);
    }

    [TestCase("en")]
    [TestCase("fr")]
    [TestCase("it")]
    public async Task Another_language_than_german_is_never_cleaned(string language)
    {
        (await Create().CleanAsync(Heard, language, [], CancellationToken.None)).ShouldBeNull();

        await _client.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, default);
    }

    [Test]
    public async Task A_budget_that_does_not_fit_skips_the_call()
    {
        _budget = 0;

        (await Create().CleanAsync(Heard, German, [], CancellationToken.None)).ShouldBeNull();

        await _client.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, default);
        _usage.Added.ShouldBeEmpty();
    }

    [Test]
    public async Task An_answer_the_guard_refuses_keeps_the_text_and_is_charged_with_an_estimate()
    {
        _client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs(new SpeechCleanupCompletion("Setz das Intervall auf 50 Minuten.", 0, 0));

        (await Create().CleanAsync(Heard, German, [], CancellationToken.None)).ShouldBeNull();

        var charged = _usage.Added.ShouldHaveSingleItem();
        charged.Input.ShouldBeGreaterThan(0);
        charged.Output.ShouldBeGreaterThan(0);
        var expected = SpeechCleanupGuard.Judge(Heard, "Setz das Intervall auf 50 Minuten.", []);
        expected.Accepted.ShouldBeFalse();
        _logs.Messages.ShouldContain(message => message.Contains("rule " + expected.Rule, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_failed_call_keeps_the_text_is_not_charged_and_does_not_count_as_slow()
    {
        _client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs(SpeechCleanupCompletion.Failed);

        (await Create().CleanAsync(Heard, German, [], CancellationToken.None)).ShouldBeNull();

        _usage.Added.ShouldBeEmpty();
        for (var index = 0; index < SpeechCleanupServiceLimits.SlowWindow; index++)
        {
            await Create().CleanAsync(Heard, German, [], CancellationToken.None);
        }

        _tally.OftenSlow.ShouldBeFalse();
    }

    [Test]
    public async Task An_unchanged_answer_is_charged_but_gives_null_so_the_ai_correction_still_runs()
    {
        _client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs(new SpeechCleanupCompletion(Heard, 150, 12));

        (await Create().CleanAsync(Heard, German, [], CancellationToken.None)).ShouldBeNull();

        _usage.Added.ShouldHaveSingleItem();
    }

    [Test]
    public async Task The_time_limit_keeps_the_text_is_charged_and_counts_as_slow()
    {
        var called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs(async call =>
        {
            called.TrySetResult();
            await Task.Delay(Timeout.Infinite, call.ArgAt<CancellationToken>(2));
            return SpeechCleanupCompletion.Failed;
        });

        for (var index = 0; index < SpeechCleanupServiceLimits.SlowThreshold; index++)
        {
            called = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var running = Create().CleanAsync(Heard, German, [], CancellationToken.None);
            await called.Task;
            _time.Advance(TimeSpan.FromSeconds(SpeechCleanupServiceLimits.TimeLimitSeconds));
            (await running).ShouldBeNull();
        }

        _usage.Added.Count.ShouldBe(SpeechCleanupServiceLimits.SlowThreshold);
        _tally.OftenSlow.ShouldBeTrue();
    }

    [Test]
    public async Task A_cancellation_of_the_caller_is_passed_on()
    {
        using var cancelled = new CancellationTokenSource();
        _client.CompleteAsync(default!, default!, default).ReturnsForAnyArgs<Task<SpeechCleanupCompletion>>(call =>
        {
            cancelled.Cancel();
            throw new OperationCanceledException(call.ArgAt<CancellationToken>(2));
        });

        await Should.ThrowAsync<OperationCanceledException>(() => Create().CleanAsync(Heard, German, [], cancelled.Token));

        _usage.Added.ShouldBeEmpty();
        for (var index = 0; index < SpeechCleanupServiceLimits.SlowWindow; index++)
        {
            _tally.Record(false);
        }

        _tally.OftenSlow.ShouldBeFalse();
    }

    [Test]
    public async Task A_text_too_long_for_the_guard_is_never_sent_or_charged()
    {
        var longText = string.Join(' ', Enumerable.Repeat("Notiz", SpeechCleanupLimits.MaxTokens + 1));

        (await Create().CleanAsync(longText, German, [], CancellationToken.None)).ShouldBeNull();

        await _client.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, default);
        _usage.Added.ShouldBeEmpty();
    }

    private SpeechCleaner Create() => new(
        Options.Create(new SpeechServiceOptions { CleanupUrl = _url }),
        _client,
        _tally,
        _usage,
        _settings,
        new UsageRecordingBreaker(),
        new MovableClock(Now),
        _time,
        new CapturingLogger<SpeechCleaner>(_logs));
}
