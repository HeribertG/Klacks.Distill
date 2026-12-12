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
/// The speech settings change: engine, switch and voice. Choosing the local engine never needs an address (it is configured); it is a
/// partial update, so the switch and the voice are written only when the request names them and stay unset (the default applies)
/// otherwise; an unknown voice is refused and nothing is stored then.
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
        _handler = new UpdateSpeechSettingsCommandHandler(_repository, new ManualTimeProvider(Now));
    }

    [Test]
    public async Task The_cleanup_switch_is_stored_only_when_named_and_is_off_by_default()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.Cleanup.ShouldBeNull();
        TestSpeechTarget.Create().Resolve(_repository.Stored).Cleanup.ShouldBeFalse();

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, Cleanup = true });
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt, AiCorrection = false });

        _repository.Stored.Cleanup.ShouldBe(true);
        TestSpeechTarget.Create().Resolve(_repository.Stored).Cleanup.ShouldBeTrue();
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
    public async Task An_engine_only_request_without_a_stored_row_leaves_the_switch_and_the_voice_unset_so_the_default_applies()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None });

        _repository.Stored!.SpokenReplies.ShouldBeNull();
        _repository.Stored.ReplyVoice.ShouldBeNull();
    }

    [Test]
    public async Task An_engine_only_request_never_freezes_the_default_of_the_switch_for_a_service_on_another_machine()
    {
        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        var effective = TestSpeechTarget.Create(TestSpeechTarget.RemoteAddress).Resolve(_repository.Stored);

        effective.SpokenReplies.ShouldBe(false);
        effective.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task The_switch_and_a_known_voice_are_stored()
    {
        var result = await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M3" });

        result.ShouldBe(UpdateSpeechSettingsResult.Updated);
        _repository.Stored!.SpokenReplies.ShouldBe(false);
        _repository.Stored.ReplyVoice.ShouldBe("supertonic:M3");
    }

    [Test]
    public async Task A_null_switch_or_voice_keeps_the_stored_value()
    {
        Store(SpeechEngine.LocalStt);
        _repository.Stored!.SpokenReplies = false;
        _repository.Stored.ReplyVoice = "supertonic:F4";

        await UpdateAsync(new SpeechSettingsInput { Engine = SpeechEngine.LocalStt });

        _repository.Stored!.SpokenReplies.ShouldBe(false);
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

    private Task<UpdateSpeechSettingsResult> UpdateAsync(SpeechSettingsInput input) =>
        _handler.Handle(new UpdateSpeechSettingsCommand(input), CancellationToken.None);

    private void Store(SpeechEngine engine) =>
        _repository.Stored = new SpeechSetting { Id = SingleRowIds.SpeechSetting, Engine = engine, SpokenReplies = true, ReplyVoice = SpeechVoiceIds.Default };
}
