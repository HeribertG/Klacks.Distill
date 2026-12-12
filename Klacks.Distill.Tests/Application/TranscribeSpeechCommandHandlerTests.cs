// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A transcription goes to the configured address whenever the local engine applies (stored, or by default without a row); with
/// speech switched off the service is never called; the text that comes back is cleaned of control and bidirectional characters,
/// on one line, and cut to the limit; every failure of the service passes through as its kind.
/// </summary>
[TestFixture]
public class TranscribeSpeechCommandHandlerTests
{
    private const string Address = TestSpeechTarget.LocalAddress;
    private const string Language = "de";
    private const string Heard = "Guten Morgen";
    private const int RetryAfterSeconds = 5;

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSttClient _client = null!;
    private ISpeechTranscriptRefiner _refiner = null!;
    private TranscribeSpeechCommandHandler _handler = null!;
    private SpeechModelInstallStatus _models = null!;
    private byte[] _wav = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSttClient>();
        _client.TranscribeAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(Heard));
        _models = ReadyModels.Create();
        _refiner = Substitute.For<ISpeechTranscriptRefiner>();
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(call => Task.FromResult(new RefinedTranscript(call.ArgAt<string>(0), null)));
        _handler = new TranscribeSpeechCommandHandler(_repository, TestSpeechTarget.Create(), _client, _models, _refiner);
        _wav = TestWav.Pcm16Mono();
    }

    [Test]
    public async Task Without_a_stored_row_the_configured_service_is_called_with_the_audio_and_the_language()
    {
        var result = await TranscribeAsync();

        result.Text.ShouldBe(Heard);
        result.Failure.ShouldBeNull();
        await _client.Received(1).TranscribeAsync(Address, _wav, Language, Arg.Any<CancellationToken>());
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_cleaned_text_goes_through_the_refiner_with_the_wish_of_the_caller_and_its_answer_is_cleaned_again(bool correct)
    {
        _refiner.RefineAsync(Heard, Language, correct, false, Arg.Any<CancellationToken>()).Returns(new RefinedTranscript("Distill‮heard\nagain", null));

        var result = await _handler.Handle(new TranscribeSpeechCommand(_wav, Language, correct), CancellationToken.None);

        result.Text.ShouldBe("Distillheard again");
        await _refiner.Received(1).RefineAsync(Heard, Language, correct, false, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_the_ai_correction_switched_off_the_refiner_is_never_asked_to_correct()
    {
        _repository.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = false };

        await _handler.Handle(new TranscribeSpeechCommand(_wav, Language, true), CancellationToken.None);

        await _refiner.Received(1).RefineAsync(Heard, Language, false, false, Arg.Any<CancellationToken>());
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    public async Task The_cleanup_is_asked_only_by_the_assistant_bar_while_the_owner_switched_it_on(bool correct, bool asked)
    {
        _repository.Stored = new SpeechSetting { Id = 1, Engine = SpeechEngine.LocalStt, AiCorrection = false, Cleanup = true };

        await _handler.Handle(new TranscribeSpeechCommand(_wav, Language, correct), CancellationToken.None);

        await _refiner.Received(1).RefineAsync(Heard, Language, false, asked, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Without_a_stored_choice_the_cleanup_is_off()
    {
        await _handler.Handle(new TranscribeSpeechCommand(_wav, Language, true), CancellationToken.None);

        await _refiner.Received(1).RefineAsync(Heard, Language, true, false, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_text_before_the_cleanup_is_answered_cleaned_like_the_text()
    {
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(new RefinedTranscript("Guten Morgen.", "äh guten\u0007 morgen"));

        var result = await _handler.Handle(new TranscribeSpeechCommand(_wav, Language, true), CancellationToken.None);

        result.Text.ShouldBe("Guten Morgen.");
        result.BeforeCleanup.ShouldBe("äh guten morgen");
    }

    [Test]
    public async Task A_text_before_the_cleanup_that_is_equal_after_cleaning_is_not_answered()
    {
        _refiner.RefineAsync(default!, default!, default, default, default)
            .ReturnsForAnyArgs(new RefinedTranscript("Guten Morgen", "Guten\u0007 Morgen"));

        (await _handler.Handle(new TranscribeSpeechCommand(_wav, Language, true), CancellationToken.None)).BeforeCleanup.ShouldBeNull();
    }

    [Test]
    public async Task A_failure_of_the_service_never_reaches_the_refiner()
    {
        _client.TranscribeAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));

        await TranscribeAsync();

        await _refiner.DidNotReceiveWithAnyArgs().RefineAsync(default!, default!, default, default, default);
    }

    [Test]
    public async Task With_the_engine_off_nothing_is_configured_and_the_service_is_never_called()
    {
        Store(SpeechEngine.None);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        result.Text.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task The_text_is_cleaned_of_control_and_bidirectional_characters_and_kept_on_one_line()
    {
        _client.TranscribeAsync(default!, default!, default!, default).ReturnsForAnyArgs(
            SpeechTranscriptionResult.Transcribed("  Guten\u0000 Morgen\r\nzusammen‮ ​gut\u0007  "));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Text.ShouldBe("Guten Morgen zusammen gut");
    }

    [Test]
    public async Task An_empty_text_is_a_success()
    {
        _client.TranscribeAsync(default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(string.Empty));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Failure.ShouldBeNull();
        result.Text.ShouldBe(string.Empty);
    }

    [Test]
    public async Task A_text_over_the_limit_is_cut_without_splitting_a_surrogate_pair()
    {
        var text = new string('a', SpeechRules.MaxTextLength - 1) + "\U0001F600" + new string('b', SpeechRules.MaxTextLength);
        _client.TranscribeAsync(default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(text));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Text!.Length.ShouldBeLessThanOrEqualTo(SpeechRules.MaxTextLength);
        result.Text.ShouldBe(new string('a', SpeechRules.MaxTextLength - 1));
    }

    [Test]
    public async Task A_text_of_exactly_the_limit_is_kept_whole()
    {
        var text = new string('x', SpeechRules.MaxTextLength);
        _client.TranscribeAsync(default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(text));
        Store(SpeechEngine.LocalStt);

        (await TranscribeAsync()).Text.ShouldBe(text);
    }

    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.BadAnswer)]
    public async Task A_failure_of_the_service_passes_through_as_its_kind(SpeechFailureKind kind)
    {
        _client.TranscribeAsync(default!, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(kind));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(kind);
        result.Text.ShouldBeNull();
    }

    [Test]
    public async Task A_busy_service_passes_through_with_its_retry_after()
    {
        _client.TranscribeAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));
        Store(SpeechEngine.LocalStt);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [TestCase(SpeechModelInstallState.Installing, SpeechFailureKind.ModelsInstalling)]
    [TestCase(SpeechModelInstallState.FailedWillRetry, SpeechFailureKind.ModelsInstallRetrying)]
    public async Task A_refusal_while_the_models_are_installed_says_so(SpeechModelInstallState state, SpeechFailureKind expected)
    {
        _models.Set(state);
        _client.TranscribeAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Refused));
        Store(SpeechEngine.LocalStt);

        (await TranscribeAsync()).Failure.ShouldBe(expected);
    }

    [Test]
    public async Task No_answer_stays_unreachable_while_the_models_are_installed()
    {
        _models.Set(SpeechModelInstallState.Installing);
        _client.TranscribeAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Unreachable));
        Store(SpeechEngine.LocalStt);

        (await TranscribeAsync()).Failure.ShouldBe(SpeechFailureKind.Unreachable);
    }

    private Task<SpeechTranscriptionResult> TranscribeAsync() =>
        _handler.Handle(new TranscribeSpeechCommand(_wav, Language), CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = 1, Engine = engine };
}
