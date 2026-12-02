// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Infrastructure;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The speech settings change: engine, switch and voice. Choosing the local engine never needs an address (it is configured); the
/// switch and the voice are kept when left out, and without a stored row the defaults are kept (spoken replies on for a service on
/// this machine, off for one on another machine); an unknown voice is refused and nothing is stored then.
/// </summary>
[TestFixture]
public class UpdateSpeechSettingsCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

    private FakeSpeechSettingsRepository _repository = null!;
    private UpdateSpeechSettingsCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _handler = Handler(TestSpeechTarget.LocalAddress);
    }

    [Test]
    public async Task Switching_the_engine_off_stores_none_and_the_time()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored.ShouldNotBeNull();
        _repository.Stored.Engine.ShouldBe(SpeechEngine.None);
        _repository.Stored.UpdatedUtc.ShouldBe(Now.UtcDateTime);
    }

    [Test]
    public async Task Choosing_the_local_engine_is_stored_without_any_address()
    {
        Store(SpeechEngine.None);

        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.Engine.ShouldBe(SpeechEngine.LocalStt);
    }

    [Test]
    public async Task A_save_never_writes_the_old_address_or_key_columns()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.LocalSttUrl.ShouldBeNull();
        _repository.Stored.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task Without_a_stored_row_spoken_replies_are_on_and_the_voice_is_the_default_when_the_input_names_neither()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        _repository.Stored!.SpokenReplies.ShouldBeTrue();
        _repository.Stored.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task Without_a_stored_row_and_a_service_on_another_machine_spoken_replies_stay_off()
    {
        await Handler(TestSpeechTarget.RemoteAddress).Handle(
            new UpdateSpeechSettingsCommand(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt }), CancellationToken.None);

        _repository.Stored!.SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public async Task The_switch_and_a_known_voice_are_stored()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M3" });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.SpokenReplies.ShouldBeFalse();
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:M3");
    }

    [Test]
    public async Task A_null_switch_or_voice_keeps_the_stored_value()
    {
        Store(SpeechEngine.LocalStt);
        _repository.Stored!.SpokenReplies = false;
        _repository.Stored.ReplyVoice = "supertonic:F4";

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.SpokenReplies.ShouldBeFalse();
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:F4");
    }

    [TestCase("")]
    [TestCase("supertonic:Z9")]
    [TestCase("SUPERTONIC:F1")]
    [TestCase("supertonic:F1 ")]
    public async Task An_unknown_voice_is_refused_and_nothing_is_stored(string voice)
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, ReplyVoice = voice });

        result.ShouldBe(UpdateSpeechSettingsResult.ReplyVoiceNotAllowed);
        _repository.SaveCount.ShouldBe(0);
    }

    private UpdateSpeechSettingsCommandHandler Handler(string address) =>
        new(_repository, TestSpeechTarget.Create(address), new ManualTimeProvider(Now));

    private Task<UpdateSpeechSettingsResult> UpdateAsync(SpeechSettingsInput input) =>
        _handler.Handle(new UpdateSpeechSettingsCommand(input), CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = SingleRowIds.SpeechSetting, Engine = engine, ReplyVoice = SpeechVoiceIds.Default };
}
