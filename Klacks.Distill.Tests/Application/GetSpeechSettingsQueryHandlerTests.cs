// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The speech settings as read: without a stored row the defaults apply (local engine on, spoken replies on for a service on this
/// machine, the default voice, the cleanup off); a stored row is shown as stored, the old address and key columns never. The cleanup
/// service is not configured without an address, is never asked then, and is ready or unreachable by its health check; a non-local
/// address counts as not configured; the hint about slowness follows the tally.
/// </summary>
[TestFixture]
public class GetSpeechSettingsQueryHandlerTests
{
    private const string CleanupAddress = "http://127.0.0.1:8090";

    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalCleanupClient _cleanupClient = null!;
    private SpeechCleanupSlownessTally _slowness = null!;
    private string? _cleanupUrl;

    [SetUp]
    public void SetUp()
    {
        _repository = new FakeSpeechSettingsRepository();
        _cleanupClient = Substitute.For<ILocalCleanupClient>();
        _slowness = new SpeechCleanupSlownessTally();
        _cleanupUrl = null;
    }

    [Test]
    public async Task Without_a_stored_row_the_local_engine_and_spoken_replies_are_on_with_the_default_voice()
    {
        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.SpokenReplies.ShouldBeTrue();
        summary.ReplyVoice.ShouldBe(SpeechVoiceIds.Default);
    }

    [Test]
    public async Task Without_a_stored_row_and_a_service_on_another_machine_spoken_replies_are_off()
    {
        var summary = await Handle(TestSpeechTarget.RemoteAddress);

        summary.Engine.ShouldBe(SpeechEngine.LocalStt);
        summary.SpokenReplies.ShouldBeFalse();
    }

    [Test]
    public async Task A_stored_row_carries_the_engine_the_switch_and_the_voice()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None, SpokenReplies = false, ReplyVoice = "supertonic:M2" };

        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.Engine.ShouldBe(SpeechEngine.None);
        summary.SpokenReplies.ShouldBeFalse();
        summary.ReplyVoice.ShouldBe("supertonic:M2");
    }

    [Test]
    public async Task Without_a_cleanup_address_the_cleanup_is_off_and_not_configured_and_nothing_is_asked()
    {
        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.Cleanup.ShouldBeFalse();
        summary.CleanupService.ShouldBe(SpeechCleanupServiceState.NotConfigured);
        summary.CleanupOftenSlow.ShouldBeFalse();
        await _cleanupClient.DidNotReceiveWithAnyArgs().IsReadyAsync(default!, default);
    }

    [TestCase(true, SpeechCleanupServiceState.Ready)]
    [TestCase(false, SpeechCleanupServiceState.Unreachable)]
    public async Task A_configured_cleanup_service_is_ready_or_unreachable_by_its_health_check(bool healthy, SpeechCleanupServiceState expected)
    {
        _cleanupUrl = CleanupAddress;
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt, Cleanup = true };
        _cleanupClient.IsReadyAsync(CleanupAddress + "/", Arg.Any<CancellationToken>()).Returns(healthy);

        var summary = await Handle(TestSpeechTarget.LocalAddress);

        summary.Cleanup.ShouldBeTrue();
        summary.CleanupService.ShouldBe(expected);
    }

    [TestCase("https://cleanup.example.com/")]
    [TestCase("http://user:pass@127.0.0.1:8090/")]
    [TestCase("ftp://127.0.0.1:8090/")]
    [TestCase("not an address")]
    public async Task A_cleanup_address_that_is_not_local_or_not_valid_counts_as_not_configured(string address)
    {
        _cleanupUrl = address;

        (await Handle(TestSpeechTarget.LocalAddress)).CleanupService.ShouldBe(SpeechCleanupServiceState.NotConfigured);

        await _cleanupClient.DidNotReceiveWithAnyArgs().IsReadyAsync(default!, default);
    }

    [Test]
    public async Task Half_of_the_last_ten_cleanups_over_the_time_limit_show_the_hint()
    {
        for (var index = 0; index < 10; index++)
        {
            _slowness.Record(index >= 6);
        }

        (await Handle(TestSpeechTarget.LocalAddress)).CleanupOftenSlow.ShouldBeFalse();

        _slowness.Record(true);

        (await Handle(TestSpeechTarget.LocalAddress)).CleanupOftenSlow.ShouldBeTrue();
    }

    private Task<SpeechSettingsSummary> Handle(string address) =>
        new GetSpeechSettingsQueryHandler(
                _repository,
                TestSpeechTarget.Create(address),
                Options.Create(new SpeechServiceOptions { CleanupUrl = _cleanupUrl }),
                _cleanupClient,
                _slowness)
            .Handle(new GetSpeechSettingsQuery(), CancellationToken.None);
}
