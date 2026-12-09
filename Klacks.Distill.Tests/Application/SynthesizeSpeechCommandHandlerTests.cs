// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// One sentence goes to the voice at the configured address whenever the local engine applies (stored, or by default without a row;
/// the switch for spoken replies does not matter); with speech switched off nothing is sent. The text is prepared before it is sent
/// (markdown and tokens out), nothing is sent when nothing speakable is left; the voice that applies is used; a failure of the service
/// passes through as its kind.
/// </summary>
[TestFixture]
public class SynthesizeSpeechCommandHandlerTests
{
    private const string Address = TestSpeechTarget.LocalAddress;
    private const string Language = "de";
    private const string Voice = "supertonic:M4";
    private const int RetryAfterSeconds = 5;
    private const int ArabicLigatureCharacter = 0xFDFA;

    private static readonly byte[] Audio = TestWav.Pcm16Mono();

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalTtsClient _client = null!;
    private SynthesizeSpeechCommandHandler _handler = null!;
    private SpeechModelInstallStatus _models = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalTtsClient>();
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Synthesized(Audio));
        _models = ReadyModels.Create();
        _handler = new SynthesizeSpeechCommandHandler(_repository, TestSpeechTarget.Create(), _client, _models);
    }

    [Test]
    public async Task Without_a_stored_row_the_sentence_goes_to_the_configured_service_with_the_default_voice()
    {
        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
        await _client.Received(1).SynthesizeAsync(Address, "Hallo Welt.", SpeechVoiceIds.Default, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_speech_off_nothing_is_configured_and_nothing_is_sent()
    {
        Store(SpeechEngine.None);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task A_text_that_grows_far_beyond_the_limit_once_it_is_prepared_is_refused_as_too_long_and_nothing_is_sent()
    {
        Store(SpeechEngine.LocalStt);

        var result = await SynthesizeAsync(new string((char)ArabicLigatureCharacter, SpeechSynthesisRules.MaxTextChars));

        result.TextTooLong.ShouldBeTrue();
        result.Failure.ShouldBeNull();
        result.Wav.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task The_stored_voice_and_the_language_are_used()
    {
        Store(SpeechEngine.LocalStt);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
        await _client.Received(1).SynthesizeAsync(Address, "Hallo Welt.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_switch_for_spoken_replies_does_not_matter()
    {
        Store(SpeechEngine.LocalStt);
        _repository.Stored!.SpokenReplies = false;

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
    }

    [Test]
    public async Task The_text_is_prepared_before_it_is_sent()
    {
        Store(SpeechEngine.LocalStt);

        await SynthesizeAsync("**Wichtig:** NAME-0003 schrieb [hier](/x).");

        await _client.Received(1).SynthesizeAsync(
            Address, "Wichtig: unbekannt schrieb hier.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [TestCase("---")]
    [TestCase("```")]
    [TestCase("|---|---|")]
    public async Task Only_markup_is_nothing_to_speak_and_nothing_is_sent(string text)
    {
        Store(SpeechEngine.LocalStt);

        var result = await SynthesizeAsync(text);

        result.Wav.ShouldBeNull();
        result.Failure.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default!, default!, default!, default);
    }

    [Test]
    public async Task A_failure_of_the_service_passes_through_with_its_retry_after()
    {
        Store(SpeechEngine.LocalStt);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [TestCase(SpeechModelInstallState.Installing, SpeechFailureKind.ModelsInstalling)]
    [TestCase(SpeechModelInstallState.FailedWillRetry, SpeechFailureKind.ModelsInstallRetrying)]
    public async Task A_missing_voice_while_the_models_are_installed_says_so(SpeechModelInstallState state, SpeechFailureKind expected)
    {
        Store(SpeechEngine.LocalStt);
        _models.Set(state);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.VoiceNotInstalled));

        (await SynthesizeAsync("Hallo Welt.")).Failure.ShouldBe(expected);
    }

    [Test]
    public async Task A_missing_voice_once_the_models_are_ready_stays_voice_not_installed()
    {
        Store(SpeechEngine.LocalStt);
        _client.SynthesizeAsync(default!, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.VoiceNotInstalled));

        (await SynthesizeAsync("Hallo Welt.")).Failure.ShouldBe(SpeechFailureKind.VoiceNotInstalled);
    }

    [Test]
    public void The_command_and_the_result_never_print_the_text_or_the_audio()
    {
        new SynthesizeSpeechCommand("secret-sentence-marker", Language).ToString().ShouldNotContain("secret-sentence-marker");
        SpeechSynthesisResult.Synthesized(Audio).ToString().ShouldNotContain("RIFF");
    }

    private Task<SpeechSynthesisResult> SynthesizeAsync(string text) =>
        _handler.Handle(new SynthesizeSpeechCommand(text, Language), CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = 1, Engine = engine, SpokenReplies = true, ReplyVoice = Voice };
}
