// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.ChannelSetup;
using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public sealed class ChannelSetupCommandHandlerTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    private IChannelSetupRepository _guides = null!;
    private ISourceAccountRepository _sources = null!;
    private IChannelSetupOverviewReader _overview = null!;
    private IChannelAvailabilityReader _availability = null!;
    private ILlmSettingsRepository _llmSettings = null!;
    private IDistillClock _clock = null!;

    private readonly ChannelSetupOverview _overviewAnswer = new(ChannelSetupState.Choosing, true, true, [], [], []);

    [SetUp]
    public void SetUp()
    {
        _guides = Substitute.For<IChannelSetupRepository>();
        _sources = Substitute.For<ISourceAccountRepository>();
        _overview = Substitute.For<IChannelSetupOverviewReader>();
        _availability = Substitute.For<IChannelAvailabilityReader>();
        _llmSettings = Substitute.For<ILlmSettingsRepository>();
        _clock = Substitute.For<IDistillClock>();
        _clock.UtcNow.Returns(Now);
        _overview.ReadAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(_overviewAnswer));
        Stats();
        DefaultModel(true);
        Availability(new Dictionary<SourceKind, ChannelAvailability>());
    }

    [Test]
    public async Task The_auto_open_is_not_claimed_without_a_default_model()
    {
        DefaultModel(false);

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: false), CancellationToken.None);

        answer.Claimed.ShouldBeFalse();
        answer.Overview.ShouldBeNull();
        await _guides.DidNotReceive().TryClaimAutoOpenAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_auto_open_is_not_claimed_while_an_account_exists()
    {
        Stats(new SourceKindStat(SourceKind.Imap, 1, Now));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: false), CancellationToken.None);

        answer.Claimed.ShouldBeFalse();
        await _guides.DidNotReceive().TryClaimAutoOpenAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_auto_open_is_claimed_once_and_answers_the_overview()
    {
        _guides.TryClaimAutoOpenAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: false), CancellationToken.None);

        answer.Claimed.ShouldBeTrue();
        answer.Overview.ShouldBeSameAs(_overviewAnswer);
        await _guides.Received(1).TryClaimAutoOpenAsync(Now, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_lost_claim_answers_not_claimed()
    {
        _guides.TryClaimAutoOpenAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: false), CancellationToken.None);

        answer.Claimed.ShouldBeFalse();
        answer.Overview.ShouldBeNull();
        await _overview.DidNotReceive().ReadAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task At_start_a_guide_that_already_opened_itself_comes_back_once_through_the_comeback_claim()
    {
        _guides.TryClaimAutoOpenAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        _guides.TryClaimComebackAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: true), CancellationToken.None);

        answer.Claimed.ShouldBeTrue();
        answer.Overview.ShouldBeSameAs(_overviewAnswer);
        await _guides.Received(1).TryClaimComebackAsync(Now, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Leaving_the_settings_never_claims_the_comeback()
    {
        _guides.TryClaimAutoOpenAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        _guides.TryClaimComebackAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: false), CancellationToken.None);

        answer.Claimed.ShouldBeFalse();
        await _guides.DidNotReceive().TryClaimComebackAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_comeback_is_not_claimed_while_an_account_exists()
    {
        Stats(new SourceKindStat(SourceKind.Telegram, 1, Now));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: true), CancellationToken.None);

        answer.Claimed.ShouldBeFalse();
        await _guides.DidNotReceive().TryClaimComebackAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_first_self_opening_is_tried_before_the_comeback()
    {
        _guides.TryClaimAutoOpenAsync(Now, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));

        var answer = await ClaimHandler().Handle(new ClaimChannelSetupAutoOpenCommand(AtStart: true), CancellationToken.None);

        answer.Claimed.ShouldBeTrue();
        await _guides.DidNotReceive().TryClaimComebackAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Choosing_available_kinds_stores_them_with_the_time()
    {
        var result = await ChooseHandler().Handle(
            new ChooseChannelsCommand([SourceKind.Telegram, SourceKind.Mastodon]), CancellationToken.None);

        result.ShouldBe(ChannelSetupWriteResult.Done);
        await _guides.Received(1).ChooseAsync(
            Arg.Is<IReadOnlyList<SourceKind>>(kinds => kinds.SequenceEqual(new[] { SourceKind.Telegram, SourceKind.Mastodon })),
            Now,
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Choosing_an_unavailable_kind_is_refused_and_stores_nothing()
    {
        Availability(new Dictionary<SourceKind, ChannelAvailability>
        {
            [SourceKind.WhatsApp] = new(false, ChannelUnavailableReason.HelperMissing, null),
        });

        var result = await ChooseHandler().Handle(
            new ChooseChannelsCommand([SourceKind.Telegram, SourceKind.WhatsApp]), CancellationToken.None);

        result.ShouldBe(ChannelSetupWriteResult.Refused);
        await _guides.DidNotReceive().ChooseAsync(
            Arg.Any<IReadOnlyList<SourceKind>>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [TestCase(new SourceKind[0])]
    [TestCase(new[] { SourceKind.Telegram, SourceKind.Telegram })]
    public async Task An_empty_or_repeated_choice_is_refused_and_stores_nothing(SourceKind[] kinds)
    {
        var result = await ChooseHandler().Handle(new ChooseChannelsCommand(kinds), CancellationToken.None);

        result.ShouldBe(ChannelSetupWriteResult.Refused);
        await _guides.DidNotReceive().ChooseAsync(
            Arg.Any<IReadOnlyList<SourceKind>>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_unknown_kind_is_refused_before_the_availability_is_read_even_if_it_were_reported_available()
    {
        var unknown = (SourceKind)99;
        var answers = ChannelCatalogue.Entries.ToDictionary(entry => entry.Kind, _ => new ChannelAvailability(true, null, null));
        answers[unknown] = new ChannelAvailability(true, null, null);
        _availability.ReadAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyDictionary<SourceKind, ChannelAvailability>>(answers));

        var result = await ChooseHandler().Handle(new ChooseChannelsCommand([unknown]), CancellationToken.None);

        result.ShouldBe(ChannelSetupWriteResult.Refused);
        await _availability.DidNotReceive().ReadAsync(Arg.Any<CancellationToken>());
        await _guides.DidNotReceive().ChooseAsync(
            Arg.Any<IReadOnlyList<SourceKind>>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Skipping_a_chosen_kind_is_done_and_a_kind_not_chosen_is_not_chosen()
    {
        _guides.SkipAsync(SourceKind.Signal, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        _guides.SkipAsync(SourceKind.Slack, Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        var handler = new SkipChannelCommandHandler(_guides);

        (await handler.Handle(new SkipChannelCommand(SourceKind.Signal), CancellationToken.None)).ShouldBe(ChannelSetupWriteResult.Done);
        (await handler.Handle(new SkipChannelCommand(SourceKind.Slack), CancellationToken.None)).ShouldBe(ChannelSetupWriteResult.NotChosen);
    }

    [Test]
    public async Task Postpone_and_finish_set_their_state()
    {
        var postponed = await new PostponeChannelSetupCommandHandler(_guides, _clock)
            .Handle(new PostponeChannelSetupCommand(), CancellationToken.None);
        var finished = await new FinishChannelSetupCommandHandler(_guides, _clock)
            .Handle(new FinishChannelSetupCommand(), CancellationToken.None);

        postponed.ShouldBe(ChannelSetupWriteResult.Done);
        finished.ShouldBe(ChannelSetupWriteResult.Done);
        await _guides.Received(1).SetStateAsync(ChannelSetupState.Postponed, Now, Arg.Any<CancellationToken>());
        await _guides.Received(1).SetStateAsync(ChannelSetupState.Finished, Now, Arg.Any<CancellationToken>());
    }

    private ClaimChannelSetupAutoOpenCommandHandler ClaimHandler() => new(_guides, _sources, _llmSettings, _overview, _clock);

    private ChooseChannelsCommandHandler ChooseHandler() => new(_guides, _availability, _clock);

    private void Stats(params SourceKindStat[] stats) =>
        _sources.ListKindStatsAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<SourceKindStat>>(stats));

    private void DefaultModel(bool exists) =>
        _llmSettings.FindDefaultModelAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<LlmModelSetting?>(exists
            ? new LlmModelSetting { Id = Guid.NewGuid(), ModelId = "guide-model", ProviderId = "guide-provider", IsEnabled = true, IsDefault = true }
            : null));

    private void Availability(Dictionary<SourceKind, ChannelAvailability> overrides)
    {
        var answers = ChannelCatalogue.Entries.ToDictionary(
            entry => entry.Kind,
            entry => overrides.TryGetValue(entry.Kind, out var answer) ? answer : new ChannelAvailability(true, null, null));
        _availability.ReadAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyDictionary<SourceKind, ChannelAvailability>>(answers));
    }
}
