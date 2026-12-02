// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A transcription goes to the local service only when the engine is the local one and an address is stored; the key is decrypted
/// just for the call (a key that cannot be decrypted counts as not configured); the text that comes back is cleaned of control
/// and bidirectional characters, on one line, and cut to the limit; every failure of the service passes through as its kind.
/// </summary>
[TestFixture]
public class TranscribeSpeechCommandHandlerTests
{
    private const string Address = "https://stt.example.org/";
    private const string ApiKey = "stt-handler-test-key";
    private const string Language = "de";
    private const string Heard = "Guten Morgen";
    private const int RetryAfterSeconds = 5;

    private FakeSpeechSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private ILocalSttClient _client = null!;
    private TranscribeSpeechCommandHandler _handler = null!;
    private byte[] _wav = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _client = Substitute.For<ILocalSttClient>();
        _client.TranscribeAsync(default!, default, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(Heard));
        _handler = new TranscribeSpeechCommandHandler(_repository, _protector, _client);
        _wav = TestWav.Pcm16Mono();
    }

    [Test]
    public async Task Without_any_stored_settings_nothing_is_configured_and_the_service_is_never_called()
    {
        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        result.Text.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default, default!, default!, default);
    }

    [Test]
    public async Task With_the_engine_off_nothing_is_configured_even_when_an_address_is_stored()
    {
        Store(SpeechEngine.None, Address, null);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default, default!, default!, default);
    }

    [TestCase(null)]
    [TestCase("")]
    public async Task The_local_engine_without_an_address_is_not_configured(string? address)
    {
        Store(SpeechEngine.LocalStt, address, null);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default, default!, default!, default);
    }

    [Test]
    public async Task The_local_engine_with_an_address_calls_the_service_with_the_audio_and_the_language_and_no_key()
    {
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await TranscribeAsync();

        result.Text.ShouldBe(Heard);
        result.Failure.ShouldBeNull();
        await _client.Received(1).TranscribeAsync(Address, null, _wav, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_stored_key_is_decrypted_for_the_call()
    {
        Store(SpeechEngine.LocalStt, Address, _protector.Protect(ApiKey));

        await TranscribeAsync();

        await _client.Received(1).TranscribeAsync(Address, ApiKey, _wav, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_key_that_cannot_be_decrypted_counts_as_not_configured_and_the_service_is_never_called()
    {
        var foreign = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        Store(SpeechEngine.LocalStt, Address, foreign.Protect(ApiKey));

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default, default!, default!, default);
    }

    [Test]
    public async Task The_text_is_cleaned_of_control_and_bidirectional_characters_and_kept_on_one_line()
    {
        _client.TranscribeAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(
            SpeechTranscriptionResult.Transcribed("  Guten\u0000 Morgen\r\nzusammen‮ ​gut\u0007  "));
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await TranscribeAsync();

        result.Text.ShouldBe("Guten Morgen zusammen gut");
    }

    [Test]
    public async Task An_empty_text_is_a_success()
    {
        _client.TranscribeAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(string.Empty));
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await TranscribeAsync();

        result.Failure.ShouldBeNull();
        result.Text.ShouldBe(string.Empty);
    }

    [Test]
    public async Task A_text_over_the_limit_is_cut_without_splitting_a_surrogate_pair()
    {
        var text = new string('a', SpeechRules.MaxTextLength - 1) + "\U0001F600" + new string('b', SpeechRules.MaxTextLength);
        _client.TranscribeAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(text));
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await TranscribeAsync();

        result.Text!.Length.ShouldBeLessThanOrEqualTo(SpeechRules.MaxTextLength);
        result.Text.ShouldBe(new string('a', SpeechRules.MaxTextLength - 1));
    }

    [Test]
    public async Task A_text_of_exactly_the_limit_is_kept_whole()
    {
        var text = new string('x', SpeechRules.MaxTextLength);
        _client.TranscribeAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Transcribed(text));
        Store(SpeechEngine.LocalStt, Address, null);

        (await TranscribeAsync()).Text.ShouldBe(text);
    }

    [TestCase(SpeechFailureKind.Unreachable)]
    [TestCase(SpeechFailureKind.Refused)]
    [TestCase(SpeechFailureKind.BadAnswer)]
    public async Task A_failure_of_the_service_passes_through_as_its_kind(SpeechFailureKind kind)
    {
        _client.TranscribeAsync(default!, default, default!, default!, default).ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(kind));
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(kind);
        result.Text.ShouldBeNull();
    }

    [Test]
    public async Task A_busy_service_passes_through_with_its_retry_after()
    {
        _client.TranscribeAsync(default!, default, default!, default!, default)
            .ReturnsForAnyArgs(SpeechTranscriptionResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [TestCase("http://192.168.1.10:5095/")]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("https://user:pw@stt.example.org/")]
    public async Task A_stored_address_that_the_rule_refuses_is_refused_at_call_time_for_transcription_too(string address)
    {
        Store(SpeechEngine.LocalStt, address, null);

        var result = await TranscribeAsync();

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().TranscribeAsync(default!, default, default!, default!, default);
    }

    private Task<SpeechTranscriptionResult> TranscribeAsync() =>
        _handler.Handle(new TranscribeSpeechCommand(_wav, Language), CancellationToken.None);

    private void Store(SpeechEngine engine, string? address, string? protectedKey) =>
        _repository.Stored = new SpeechSetting { Id = 1, Engine = engine, LocalSttUrl = address, ProtectedApiKey = protectedKey };
}
