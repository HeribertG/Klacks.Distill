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
/// One sentence goes to the voice only when the local engine and an address are stored (the switch for spoken replies does not
/// matter) and the address passes the endpoint rule again at call time; the key is decrypted just for the call; the text is prepared
/// before it is sent (markdown and tokens out), nothing is sent when nothing speakable is left; the stored voice is used; a failure
/// of the service passes through as its kind.
/// </summary>
[TestFixture]
public class SynthesizeSpeechCommandHandlerTests
{
    private const string Address = "https://stt.example.org/";
    private const string LanAddress = "http://192.168.1.10:5095/";
    private const string LoopbackAddress = "http://127.0.0.1:5095/";
    private const string ApiKey = "tts-handler-test-key";
    private const string Language = "de";
    private const string Voice = "supertonic:M4";
    private const int RetryAfterSeconds = 5;
    private const int ArabicLigatureCharacter = 0xFDFA;

    private static readonly byte[] Audio = TestWav.Pcm16Mono();

    private FakeSpeechSettingsRepository _repository = null!;
    private DataProtectionSecretProtector _protector = null!;
    private ILocalTtsClient _client = null!;
    private SynthesizeSpeechCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _client = Substitute.For<ILocalTtsClient>();
        _client.SynthesizeAsync(default!, default, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Synthesized(Audio));
        _handler = new SynthesizeSpeechCommandHandler(_repository, _protector, _client);
    }

    [Test]
    public async Task Without_any_stored_settings_nothing_is_configured_and_nothing_is_sent()
    {
        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default!, default!, default!, default);
    }

    [TestCase(SpeechEngine.None, Address)]
    [TestCase(SpeechEngine.LocalStt, null)]
    [TestCase(SpeechEngine.LocalStt, "")]
    public async Task Without_the_local_engine_or_an_address_nothing_is_configured_and_nothing_is_sent(SpeechEngine engine, string? address)
    {
        Store(engine, address, null);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default!, default!, default!, default);
    }

    [TestCase(LanAddress)]
    [TestCase("ftp://stt.example.org/")]
    [TestCase("https://user:pw@stt.example.org/")]
    [TestCase("not an address")]
    public async Task A_stored_address_that_the_rule_refuses_is_not_configured_and_nothing_is_sent(string address)
    {
        Store(SpeechEngine.LocalStt, address, ApiKey);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default!, default!, default!, default);
    }

    [Test]
    public async Task A_text_that_grows_far_beyond_the_limit_once_it_is_prepared_is_refused_as_too_long_and_nothing_is_sent()
    {
        Store(SpeechEngine.LocalStt, Address, _protector.Protect(ApiKey));

        var result = await SynthesizeAsync(new string((char)ArabicLigatureCharacter, SpeechSynthesisRules.MaxTextChars));

        result.TextTooLong.ShouldBeTrue();
        result.Failure.ShouldBeNull();
        result.Wav.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default!, default!, default!, default);
    }

    [TestCase(Address)]
    [TestCase(LoopbackAddress)]
    public async Task An_allowed_address_is_used_with_the_stored_voice_and_the_language(string address)
    {
        Store(SpeechEngine.LocalStt, address, null);

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
        await _client.Received(1).SynthesizeAsync(address, null, "Hallo Welt.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_switch_for_spoken_replies_does_not_matter()
    {
        Store(SpeechEngine.LocalStt, Address, null);
        _repository.Stored!.SpokenReplies = false;

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Wav.ShouldBe(Audio);
    }

    [Test]
    public async Task The_key_is_decrypted_just_for_the_call()
    {
        Store(SpeechEngine.LocalStt, Address, _protector.Protect(ApiKey));

        await SynthesizeAsync("Hallo Welt.");

        await _client.Received(1).SynthesizeAsync(Address, ApiKey, "Hallo Welt.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_key_that_cannot_be_decrypted_is_not_configured_and_nothing_is_sent()
    {
        Store(SpeechEngine.LocalStt, Address, "not-a-protected-value");

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.NotConfigured);
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default!, default!, default!, default);
    }

    [Test]
    public async Task The_text_is_prepared_before_it_is_sent()
    {
        Store(SpeechEngine.LocalStt, Address, null);

        await SynthesizeAsync("**Wichtig:** NAME-0003 schrieb [hier](/x).");

        await _client.Received(1).SynthesizeAsync(
            Address, null, "Wichtig: unbekannt schrieb hier.", Voice, Language, Arg.Any<CancellationToken>());
    }

    [TestCase("---")]
    [TestCase("```")]
    [TestCase("|---|---|")]
    public async Task Only_markup_is_nothing_to_speak_and_nothing_is_sent(string text)
    {
        Store(SpeechEngine.LocalStt, Address, null);

        var result = await SynthesizeAsync(text);

        result.Wav.ShouldBeNull();
        result.Failure.ShouldBeNull();
        await _client.DidNotReceiveWithAnyArgs().SynthesizeAsync(default!, default, default!, default!, default!, default);
    }

    [Test]
    public async Task A_failure_of_the_service_passes_through_with_its_retry_after()
    {
        Store(SpeechEngine.LocalStt, Address, null);
        _client.SynthesizeAsync(default!, default, default!, default!, default!, default)
            .ReturnsForAnyArgs(SpeechSynthesisResult.Failed(SpeechFailureKind.Busy, RetryAfterSeconds));

        var result = await SynthesizeAsync("Hallo Welt.");

        result.Failure.ShouldBe(SpeechFailureKind.Busy);
        result.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [Test]
    public void The_command_and_the_result_never_print_the_text_or_the_audio()
    {
        new SynthesizeSpeechCommand("secret-sentence-marker", Language).ToString().ShouldNotContain("secret-sentence-marker");
        SpeechSynthesisResult.Synthesized(Audio).ToString().ShouldNotContain("RIFF");
    }

    private Task<SpeechSynthesisResult> SynthesizeAsync(string text) =>
        _handler.Handle(new SynthesizeSpeechCommand(text, Language), CancellationToken.None);

    private void Store(SpeechEngine engine, string? address, string? protectedKey) =>
        _repository.Stored = new SpeechSetting
        {
            Id = 1, Engine = engine, LocalSttUrl = address, ProtectedApiKey = protectedKey, ReplyVoice = Voice,
        };
}
