// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The speech settings as read: the engine is <c>None</c> without a stored row; a stored row shows engine, address and whether a key
/// exists, never the key.
/// </summary>
[TestFixture]
public class GetSpeechSettingsQueryHandlerTests
{
    private const string Address = "https://stt.example.org/";
    private const string ProtectedKey = "protected-key-marker";

    private FakeSpeechSettingsRepository _repository = null!;
    private GetSpeechSettingsQueryHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _handler = new GetSpeechSettingsQueryHandler(_repository);
    }

    [Test]
    public async Task Without_a_stored_row_the_engine_is_none_with_no_address_and_no_key()
    {
        var summary = await _handler.Handle(new GetSpeechSettingsQuery(), CancellationToken.None);

        summary.Engine.ShouldBe(SpeechEngine.None);
        summary.LocalSttUrl.ShouldBeNull();
        summary.SpokenReplies.ShouldBeTrue();
        summary.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task A_stored_row_carries_the_switch_and_the_voice()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M2" };

        var summary = await _handler.Handle(new GetSpeechSettingsQuery(), CancellationToken.None);

        summary.SpokenReplies.ShouldBeFalse();
        summary.ReplyVoice.ShouldBe("supertonic:M2");
    }

    [Test]
    public async Task A_stored_row_shows_engine_address_and_the_presence_of_a_key()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, LocalSttUrl = Address, ProtectedApiKey = ProtectedKey };

        var summary = await _handler.Handle(new GetSpeechSettingsQuery(), CancellationToken.None);

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.LocalSttUrl.ShouldBe(Address);
        summary.HasApiKey.ShouldBeTrue();
        summary.ToString().ShouldNotContain(ProtectedKey);
    }

    [Test]
    public async Task A_stored_row_without_a_key_shows_no_key()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, LocalSttUrl = Address };

        var summary = await _handler.Handle(new GetSpeechSettingsQuery(), CancellationToken.None);

        summary.HasApiKey.ShouldBeFalse();
        summary.LocalSttUrl.ShouldBe(Address);
    }
}
